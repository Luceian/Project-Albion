// Visual and audio support for Project Albion. Native weapons and physics are untouched.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Configuration;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace ConquerorVisuals
{
    [BepInPlugin("local.conqueror.visuals", "Project Albion Visual Systems", "0.15.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static ConfigEntry<NavigationLightMode> NavigationLights;
        private Harmony patch;
        private static bool attachError;
        private void Awake()
        {
            Log = Logger;
            NavigationLights = Config.Bind("Navigation lights", "Mode", NavigationLightMode.Auto, "Auto follows sunset and sunrise. On and Off are manual overrides.");
            try
            {
                patch = new Harmony("local.conqueror.visuals");
                patch.Patch(AccessTools.Method(typeof(Vessel), "OnUpdateEveryFrame"),
                    postfix: new HarmonyMethod(typeof(Plugin), "AfterVesselUpdate"));
                
                AlbionSonar.Install(patch, Log);
                Log.LogInfo("Project Albion v26 visual/audio systems ready: gentle Cavall and Avalon sonar; previous visuals retained.");
            }
            catch (Exception ex) { Log.LogError("Visual systems could not start: " + ex.Message); }
        }
        private static void AfterVesselUpdate(Vessel __instance)
        {
            try
            {
                if (__instance == null || __instance.getObjectIniName() != "alb_cg_conqueror") return;
                if (__instance.VP == null || __instance.VP._objectResourcesRoot == null) return;
                GameObject root = __instance.VP._objectResourcesRoot;
                Motion controller = root.GetComponent<Motion>();
                if (controller == null)
                {
                    // Bind only the matching package; older versions remain independent.
                    if (Find(__instance, "CQ_Visuals_v08") == null) return;
                    controller = root.AddComponent<Motion>();
                    controller.Initialize(__instance);
                }
                // Run in the ship's native update, after its propulsion systems.
                // Do not depend on Unity invoking LateUpdate on a visual/LOD root.
                controller.TickFromGame();
            }
            catch (Exception ex)
            {
                if (!attachError) { attachError = true; Log.LogError("Conqueror visual binding failed: " + ex.Message); }
            }
        }
        internal static Transform Find(Vessel owner, string name)
        {
            // Native GameObjects are named after shared meshes, not INI sections.
            // Use the same section-name dictionary as the game's sensor/mount loader.
            GameObject part;
            return owner.VP._objectsDictionary.TryGetValue(name, out part) && part != null ? part.transform : null;
        }
        private void OnDestroy()
        {
            if (patch != null) patch.UnpatchSelf();
            foreach (Motion controller in UnityEngine.Object.FindObjectsByType<Motion>(FindObjectsSortMode.None))
                UnityEngine.Object.Destroy(controller);
        }
    }

    public sealed class Motion : MonoBehaviour
    {
        private const float S = 0.01488094f;
        private Vessel vessel;
        private bool ready;
        private bool effectsReady;
        private int lastUpdateFrame = -1;
        private float nextNavigationCheck;
        private float lastRudder = float.NaN;
        private float load, phase;
        private float flowDiagnosticTime;
        private bool flowDiagnosticWritten;
        private Material particlesMaterial;
        private int particleLayer = -1;
        private Texture2D particleTexture;
        private bool nativeCavitationReady;
        private bool flagWindFailed;
        private bool navKnown, navOn, navDisabled;
        private readonly List<NavLens> navLenses = new List<NavLens>();
        private class NavLens { public MeshRenderer renderer; public Material[] originals, night; public Material glow; }
        private readonly List<Jet> jets = new List<Jet>();
        private readonly List<Link> links = new List<Link>();
        private readonly List<Smoke> smoke = new List<Smoke>();
        private readonly List<Flag> flags = new List<Flag>();
        private readonly List<GameObject> owned = new List<GameObject>();
        private readonly List<ParticleSystem> particles = new List<ParticleSystem>();
        private readonly List<ParticleSystem> bubbleSystems = new List<ParticleSystem>();
        private readonly ParticleSystem.Particle[] bubbleBuffer = new ParticleSystem.Particle[4096];
        private readonly Dictionary<ParticleSystem, float> rates = new Dictionary<ParticleSystem, float>();
        private readonly Dictionary<ParticleSystem, float> emissionCarry = new Dictionary<ParticleSystem, float>();
        private class Jet { public Transform nozzle, wash; public ParticleSystem foam; public GameObject cavitation; public readonly List<NativeBubble> bubbles = new List<NativeBubble>(); }
        private class NativeBubble { public ParticleSystem system; public float rate; }
        private class Link { public Transform cylinder, piston, target; public float rest; public Vector3 scale; }
        private class Smoke { public ParticleSystem system; public bool large; }
        private class Flag { public Mesh mesh; public MeshFilter filter; public Mesh original; public Vector3[] rest, moved; public Vector2[] uv; public float height; public Vector3 apparent, direction = Vector3.back; public float phase; }

        public void Initialize(Vessel owner)
        {
            vessel = owner;
            try
            {
                foreach (string jet in new string[] { "Port", "Center", "Starboard" })
                {
                    Jet j = new Jet();
                    j.nozzle = Required("CQ_Rudder_" + jet);
                    j.wash = Required("CQ_Jet_" + jet + "_Wash");
                    jets.Add(j);
                    foreach (string side in new string[] { "Port", "Starboard" })
                    {
                        string stem = "CQ_Jet_" + jet + "_" + side + "_Steering";
                        Link l = new Link();
                        l.cylinder = Required(stem + "_Cylinder");
                        l.piston = Required(stem + "_Piston");
                        l.target = Required(stem + "_Target");
                        l.scale = l.piston.localScale;
                        l.rest = MotionGeometry.RestLengths[stem] * transform.lossyScale.z;
                        if (l.rest < 0.00001f) throw new InvalidOperationException("Zero length: " + stem);
                        links.Add(l);
                    }
                }
                BindFlag("CQ_Flag_Bow", 0.8f);
                BindFlag("CQ_Flag_Main", 2f);
                try { CreateEffects(); }
                catch (Exception ex) { Plugin.Log.LogWarning("Conqueror particles unavailable; motion/flags remain enabled: " + ex.Message); }
                try { CreateSubmarineCavitation(); }
                catch (Exception ex) { Plugin.Log.LogWarning("Albion submarine cavitation unavailable: " + ex.Message); }
                try { BindNavigationLights(); UpdateNavigationLights(); }
                catch (Exception ex) { navDisabled = true; Plugin.Log.LogWarning("Albion navigation lights unavailable: " + ex.Message); }
                UpdateLinks();
                ready = true;
                Plugin.Log.LogInfo("Conqueror bound: 3 jets, 6 steering actuator pairs, 2 flags; " + smoke.Count + " exhaust outlets.");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Conqueror visuals disabled for this vessel: " + ex.Message);
                enabled = false;
            }
        }
        private Transform Required(string name)
        {
            Transform t = Plugin.Find(vessel, name);
            if (t == null) throw new InvalidOperationException("Missing model node " + name);
            return t;
        }
        private void UpdateFlags(float dt)
        {
            if (flags.Count == 0) return;
            if (!flagWindFailed)
            {
                try
                {
                    CloudsManager weather = CloudsManager.Instance;
                    if (weather == null) throw new InvalidOperationException("Weather is not available");
                    Vector3 wind = weather.GetWindDirectionVector() * weather.GetWindSpeedInKnots() * 0.514444f;
                    Vector3 apparent = wind - vessel._velocityVecInUnity / S;
                    foreach (Flag f in flags)
                    {
                        Vector3 local = f.filter.transform.InverseTransformDirection(apparent); local.y = 0;
                        f.apparent = Vector3.Lerp(f.apparent, local, 1-Mathf.Exp(-Mathf.Min(dt,1f)*2));
                        float speed = f.apparent.magnitude;
                        if(speed > .05f) f.direction = f.apparent.normalized;
                        f.phase = (f.phase + dt * Mathf.Lerp(.4f,5f,Mathf.Clamp01(speed/15f))) % (Mathf.PI*200);
                        for(int i=0;i<f.rest.Length;i++)
                        {
                            double x,y,z;
                            FlagWindRules.Point(-f.rest[i].z/S,f.height,f.uv[i].x,1-f.uv[i].y,f.rest[i].y/S,
                                f.direction.x,f.direction.z,speed,f.phase,out x,out y,out z);
                            f.moved[i] = f.uv[i].x < .00001f ? f.rest[i] : new Vector3((float)x*S,(float)y*S,(float)z*S);
                        }
                        f.mesh.vertices=f.moved;f.mesh.RecalculateNormals();f.mesh.RecalculateBounds();
                    }
                    return;
                }
                catch(Exception e)
                {
                    flagWindFailed=true;
                    Plugin.Log.LogWarning("Wind-aware flags unavailable; existing flutter retained: "+e.Message);
                }
            }
                phase = (phase + dt * 3f) % (Mathf.PI * 200);
                foreach (Flag f in flags)
                {
                    for (int i = 0; i < f.rest.Length; i++)
                    {
                        float u = f.uv[i].x, v = 1 - f.uv[i].y;
                        Vector3 p = f.rest[i];
                        // Fly a little outboard of the centreline stay, with hoist fixed.
                        p.x = S * f.height * u * (0.15f + 0.1f * Mathf.Sin(7 * u - phase + v) + 0.025f * Mathf.Sin(15 * u - 1.6f * phase));
                        p.y -= S * f.height * 0.035f * u * u;
                        f.moved[i] = p;
                    }
                    f.mesh.vertices = f.moved; f.mesh.RecalculateNormals(); f.mesh.RecalculateBounds();
                }
        }

        private void BindFlag(string name, float height)
        {
            Transform nativeFlag = Required(name);
            MeshRenderer nativeRenderer = nativeFlag.GetComponent<MeshRenderer>();
            if (nativeRenderer != null && nativeRenderer.sharedMaterial != null &&
                nativeRenderer.sharedMaterial.shader != null &&
                nativeRenderer.sharedMaterial.shader.name == "MADFINGER/Environment/Lightmap + Wind")
            {
                Plugin.Log.LogInfo(name + ": using stock waving shader and pinned stock flag mesh; CPU deformation disabled.");
                return;
            }
            Transform node = Required(name);
            MeshFilter filter = node.GetComponentInChildren<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) throw new InvalidOperationException("Missing flag mesh " + name);
            Flag f = new Flag(); f.filter = filter; f.original = filter.sharedMesh;
            f.mesh = UnityEngine.Object.Instantiate(filter.sharedMesh); f.mesh.name = name + "_instance";
            f.mesh.MarkDynamic(); filter.sharedMesh = f.mesh;
            f.rest = f.mesh.vertices; f.moved = (Vector3[])f.rest.Clone(); f.uv = f.mesh.uv; f.height = height;
            if (f.uv.Length != f.rest.Length) throw new InvalidOperationException("Missing flag UVs " + name);
            flags.Add(f);
        }
        internal void TickFromGame()
        {
            if (!ready || !enabled || vessel == null || lastUpdateFrame == Time.frameCount) return;
            lastUpdateFrame = Time.frameCount;
            try
            {
                if (Time.unscaledTime >= nextNavigationCheck)
                {
                    nextNavigationCheck = Time.unscaledTime + 0.5f;
                    UpdateNavigationLights();
                }
                if (GameTime.IsPaused()) return;
                float dt = Mathf.Max(0, (float)GameTime.deltaTime);
                if (dt <= 0) return;
                float wanted = vessel.IsDestroyed ? 0 : (float)vessel.Compartments.WantedVelocityInKnots;
                float target = Mathf.Clamp01(Mathf.Abs(wanted) / (wanted < 0 ? 8f : 30f));
                load = Mathf.MoveTowards(load, target, dt * 0.35f);
                float rudder = Mathf.Clamp(-(float)vessel.getCurrentRudderAngle(), -30, 30);
                foreach (Jet j in jets)
                {
                    j.nozzle.localRotation = Quaternion.Euler(0, rudder, 0);
                    if (j.cavitation != null)
                    {
                        // Keep the native submarine emitter clear of its original
                        // submarine propeller position, following this jet instead.
                        j.cavitation.transform.position = j.wash.position;
                        j.cavitation.transform.rotation = j.nozzle.rotation;
                        foreach (NativeBubble bubble in j.bubbles)
                            rates[bubble.system] = load < 0.005f ? 0 : bubble.rate * load;
                    }
                    if (effectsReady && j.foam != null)
                    {
                        Vector3 direction = j.nozzle.TransformDirection(Vector3.back);
                        j.foam.transform.position = SurfacePoint(j.wash.position, direction);
                        j.foam.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, Vector3.up), Vector3.up);
                        SetFlow(j.foam, wanted < -0.05f ? 0 : load, 45, 7 * S);
                    }
                }
                if (float.IsNaN(lastRudder) || Mathf.Abs(rudder - lastRudder) > 0.001f)
                {
                    UpdateLinks(); lastRudder = rudder;
                }
                foreach (Smoke s in smoke) SetFlow(s.system, load, s.large ? 24 : 10, 3 * S);
                UpdateFlags(dt);
                // Manual simulation makes pause deterministic. Cap visual catch-up during
                // extreme time compression, avoiding huge particle simulation stalls.
                float visualDt = Mathf.Min(dt, 0.25f);
                foreach (ParticleSystem ps in particles)
                {
                    // Fully idle emitters have no simulation work; existing trails
                    // still age normally after thrust is reduced to zero.
                    if (rates[ps] <= 0 && ps.particleCount == 0) continue;
                    ps.Simulate(visualDt, false, false, false);
                    float count = emissionCarry[ps] + rates[ps] * visualDt;
                    int emit = Mathf.FloorToInt(count);
                    emissionCarry[ps] = count - emit;
                    if (emit > 0) ps.Emit(emit);
                }
                // Bubbles reach the water surface and dissipate there; they must
                // not continue rising through the air like exhaust smoke.
                float water = (float)vessel.Compartments.getSternWaveHeight() + 0.03f * S;
                foreach (ParticleSystem ps in bubbleSystems)
                {
                    int count = ps.GetParticles(bubbleBuffer); bool changed = false;
                    if (count == 0) continue;
                    // Simulation space is constant for the entire particle batch.
                    ParticleSystem.MainModule main = ps.main;
                    Transform space = main.simulationSpace == ParticleSystemSimulationSpace.Custom ? main.customSimulationSpace :
                        (main.simulationSpace == ParticleSystemSimulationSpace.Local ? ps.transform : null);
                    for (int i = 0; i < count; i++)
                    {
                        Vector3 p = space != null ? space.TransformPoint(bubbleBuffer[i].position) : bubbleBuffer[i].position;
                        if (p.y <= water) continue;
                        p.y = water;
                        bubbleBuffer[i].position = space != null ? space.InverseTransformPoint(p) : p;
                        Vector3 v = bubbleBuffer[i].velocity; v.y = 0; bubbleBuffer[i].velocity = v;
                        bubbleBuffer[i].remainingLifetime = Mathf.Min(bubbleBuffer[i].remainingLifetime, 0.7f);
                        changed = true;
                    }
                    if (changed) ps.SetParticles(bubbleBuffer, count);
                }
                if (!flowDiagnosticWritten && load > 0.1f && nativeCavitationReady)
                {
                    flowDiagnosticTime += visualDt;
                    if (flowDiagnosticTime >= 4)
                    {
                        flowDiagnosticWritten = true;
                        int bubbles = 0, foam = 0;
                        foreach (ParticleSystem p in bubbleSystems) bubbles += p.particleCount;
                        foreach (Jet j in jets)
                        {
                            if (j.foam != null) foam += j.foam.particleCount;
                        }
                        Plugin.Log.LogInfo("Project Albion v08 jet effects active: bubbles=" + bubbles + "; surface foam=" + foam + "; load=" + load.ToString("F2") + "; source=usn_ssn_los_angeles_cavitation; underwater layer=18");
                        if (bubbles + foam == 0) Plugin.Log.LogWarning("Project Albion v08 has no live jet particles after 4 seconds of thrust.");
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Conqueror visual update stopped safely: " + ex.Message);
                enabled = false; // No repeated exception flood; native gameplay continues.
            }
        }
        private void UpdateLinks()
        {
            foreach (Link l in links)
            {
                Vector3 delta = l.target.position - l.cylinder.position;
                if (delta.sqrMagnitude < 1e-10f) continue;
                Quaternion look = Quaternion.LookRotation(delta.normalized, transform.up);
                l.cylinder.rotation = look; l.piston.rotation = look;
                l.piston.localScale = new Vector3(l.scale.x, l.scale.y, l.scale.z * delta.magnitude / l.rest);
            }
        }
        private void CreateEffects()
        {
            // Empty model controls may have a different layer from effects that
            // the ship camera actually renders. Match an existing native effect.
            foreach (ParticleSystemRenderer r in vessel.VP._objectResourcesRoot.GetComponentsInChildren<ParticleSystemRenderer>(true))
                if (r.sharedMaterial != null) { particleLayer = r.gameObject.layer; break; }
            Shader shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (shader == null || !shader.isSupported) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null || !shader.isSupported)
            {
                foreach (ParticleSystemRenderer r in vessel.VP._objectResourcesRoot.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    if (r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.isSupported) { particlesMaterial = new Material(r.sharedMaterial); break; }
                if (particlesMaterial == null) throw new InvalidOperationException("No available particle shader");
            }
            else particlesMaterial = new Material(shader);
            if (particlesMaterial.HasProperty("_Mode")) particlesMaterial.SetFloat("_Mode", 2);
            if (particlesMaterial.HasProperty("_SrcBlend")) particlesMaterial.SetInt("_SrcBlend", 5);
            if (particlesMaterial.HasProperty("_DstBlend")) particlesMaterial.SetInt("_DstBlend", 10);
            if (particlesMaterial.HasProperty("_ZWrite")) particlesMaterial.SetInt("_ZWrite", 0);
            particlesMaterial.DisableKeyword("_ALPHATEST_ON"); particlesMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            particlesMaterial.DisableKeyword("SOFTPARTICLES_ON");
            particlesMaterial.EnableKeyword("_ALPHABLEND_ON"); particlesMaterial.renderQueue = 3100;
            particleTexture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            particleTexture.name = "Conqueror soft plume"; particleTexture.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[4096];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float r = new Vector2((x - 31.5f) / 32, (y - 31.5f) / 32).magnitude;
                pixels[y * 64 + x] = new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - r), 2));
            }
            particleTexture.SetPixels(pixels); particleTexture.Apply(); particlesMaterial.mainTexture = particleTexture;
            if (particlesMaterial.HasProperty("_Color")) particlesMaterial.SetColor("_Color", Color.white);
            if (particlesMaterial.HasProperty("_TintColor")) particlesMaterial.SetColor("_TintColor", Color.white);
            for (int i = 0; i < jets.Count; i++)
            {
                string label = new string[] { "Port", "Center", "Starboard" }[i];
                Jet j = jets[i];
                j.foam = CreateSurfaceFoam("CQ_SurfaceWash_" + label);
            }
            for (int i = 1; i <= 7; i++)
            {
                bool large = i <= 4;
                string name = "CQ_" + (large ? "Large" : "Small") + "_Exhaust_" + (large ? i : i - 4).ToString("00");
                Smoke s = new Smoke(); s.large = large;
                s.system = CreateParticle(Required(name), true, large ? 0.7f : 0.3f);
                s.system.transform.localRotation = Quaternion.Euler(-90, 0, 0); smoke.Add(s);
            }
            effectsReady = true;
        }
        private Vector3 SurfacePoint(Vector3 outlet, Vector3 direction)
        {
            Vector3 origin = transform.InverseTransformPoint(outlet);
            Vector3 heading = transform.InverseTransformDirection(direction).normalized;
            float distance = Mathf.Max(0, (-110f * S - origin.z) / Mathf.Min(-0.01f, heading.z));
            Vector3 point = transform.TransformPoint(origin + heading * distance);
            point.y = (float)vessel.Compartments.getSternWaveHeight() + 0.18f * S;
            return point;
        }
        private void CreateSubmarineCavitation()
        {
            const string resource = "ships/particles/usn_ssn_los_angeles_cavitation";
            GameObject prefab = ResourceLoader.Instance.getGameObjectResource(resource);
            if (prefab == null) throw new InvalidOperationException("Missing native effect " + resource);
            int activeEmitters = 0;
            foreach (Jet jet in jets)
            {
                GameObject go = UnityEngine.Object.Instantiate(prefab);
                go.SetActive(false); owned.Add(go); jet.cavitation = go;
                go.name = "CQ_SubmarineCavitation_" + jet.nozzle.name;
                go.transform.SetParent(vessel.VP._wakeObject.transform, false);
                go.transform.position = jet.wash.position;
                go.transform.rotation = jet.nozzle.rotation;
                // The native loader puts cavitation on underwater layer 18.
                foreach (Transform child in go.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 18;
                ParticleSystem[] systems = go.GetComponentsInChildren<ParticleSystem>(true);
                if (systems.Length == 0) throw new InvalidOperationException("Native cavitation prefab has no particles");
                foreach (ParticleSystem ps in systems)
                {
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ParticleSystem.MainModule main = ps.main;
                    main.playOnAwake = false; main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                    // Relocate each stock propeller emitter onto this outlet.
                    // Preserve its material, texture, size, lifetime and motion.
                    ps.transform.position = jet.wash.position;
                    ParticleSystem.ShapeModule shape = ps.shape;
                    shape.position = Vector3.zero;
                    if (shape.enabled && shape.shapeType == ParticleSystemShapeType.Mesh && shape.mesh != null)
                    {
                        // The stock mesh encodes the submarine propeller location
                        // in its vertices (~0.796 world units aft). Resetting the
                        // effect Transform alone does not remove that offset.
                        // Cancel the transformed mesh centre without editing the
                        // shared stock asset, its size or its particle behaviour.
                        Vector3 centre = shape.mesh.bounds.center;
                        shape.position = -(Quaternion.Euler(shape.rotation) * Vector3.Scale(centre, shape.scale));
                        Plugin.Log.LogInfo("Albion jet emission aligned to " + jet.wash.name +
                            "; corrected stock mesh centre=" + centre.ToString("F6"));
                    }
                    ParticleSystem.EmissionModule emission = ps.emission;
                    float nativeRate = 0;
                    if (emission.enabled)
                    {
                        for (int i = 0; i <= 4; i++) nativeRate = Mathf.Max(nativeRate, emission.rateOverTime.Evaluate(i * 0.25f));
                        if (nativeRate <= 0 && emission.burstCount > 0)
                            nativeRate = emission.GetBurst(0).count.constantMax / Mathf.Max(0.1f, main.duration);
                    }
                    emission.enabled = false;
                    if (nativeRate > 0) activeEmitters++;
                    jet.bubbles.Add(new NativeBubble { system = ps, rate = nativeRate });
                }
                // Native particles use a moving world origin. Reuse that exact
                // setup so trails remain aligned as the game recentres its map.
                ParticleUtils.SetAutoDestroyAndCustomWorldSpace(go, false, null);
                go.SetActive(true);
                foreach (NativeBubble bubble in jet.bubbles)
                {
                    ParticleSystem ps = bubble.system;
                    ps.Play(false); ps.Pause(false); ps.Simulate(0, false, true, false);
                    particles.Add(ps); bubbleSystems.Add(ps);
                    rates[ps] = 0; emissionCarry[ps] = 0;
                }
            }
            if (activeEmitters == 0) throw new InvalidOperationException("Native cavitation has no emitting systems");
            nativeCavitationReady = true;
            Plugin.Log.LogInfo("Albion v08: stock Los Angeles submarine cavitation bound to all 3 waterjet outlets; emitters=" + activeEmitters);
        }
        private void BindNavigationLights()
        {
            // These three material groups contain only the five existing lenses.
            string[] nodes = { "CQ_Static_040", "CQ_Static_039", "CQ_Static_041" };
            Color[] colors = { new Color(1f, 0.025f, 0.01f), new Color(0.02f, 1f, 0.08f), new Color(1f, 0.97f, 0.88f) };
            Shader shader = Shader.Find("Standard");
            if (shader == null || !shader.isSupported) shader = Shader.Find("Unlit/Color");
            if (shader == null || !shader.isSupported) throw new InvalidOperationException("No supported lamp shader");
            for (int i = 0; i < nodes.Length; i++)
            {
                foreach (MeshRenderer renderer in Required(nodes[i]).GetComponentsInChildren<MeshRenderer>(true))
                {
                    NavLens lamp = new NavLens(); lamp.renderer = renderer; lamp.originals = renderer.sharedMaterials;
                    lamp.glow = new Material(shader); lamp.glow.name = "Albion navigation lens " + nodes[i];
                    lamp.glow.SetColor("_Color", colors[i]);
                    if (lamp.glow.HasProperty("_EmissionColor"))
                    {
                        lamp.glow.EnableKeyword("_EMISSION"); lamp.glow.SetColor("_EmissionColor", colors[i] * 4f);
                    }
                    if (lamp.glow.HasProperty("_Glossiness")) lamp.glow.SetFloat("_Glossiness", 0.4f);
                    lamp.night = new Material[lamp.originals.Length];
                    for (int j = 0; j < lamp.night.Length; j++) lamp.night[j] = lamp.glow;
                    navLenses.Add(lamp);
                }
            }
            if (navLenses.Count != 3) throw new InvalidOperationException("Expected three navigation-lens groups");
        }
        private void UpdateNavigationLights()
        {
            if (navDisabled || navLenses.Count == 0) return;
            try
            {
                DynamicSky sky = DynamicSky.Instance;
                float altitude = sky != null ? sky.getSunAltitude() : float.NaN;
                bool on = NavLightRules.ShouldBeOn(Plugin.NavigationLights.Value, navOn, navKnown, altitude, vessel.IsDestroyed);
                if (navKnown && on == navOn) return;
                foreach (NavLens lamp in navLenses) if (lamp.renderer != null)
                    lamp.renderer.sharedMaterials = on ? lamp.night : lamp.originals;
                navOn = on; navKnown = true;
                Plugin.Log.LogInfo("Albion navigation lights " + (on ? "ON" : "OFF") + "; mode=" + Plugin.NavigationLights.Value + "; sun altitude=" + altitude.ToString("F2"));
            }
            catch (Exception ex) { navDisabled = true; Plugin.Log.LogWarning("Albion navigation lights stopped safely: " + ex.Message); }
        }
        private ParticleSystem CreateSurfaceFoam(string name)
        {
            ParticleSystem ps = CreateParticle(transform, false, 0.65f); ps.gameObject.name = name;
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = 4.5f; main.startSize = 1.6f * S;
            main.startColor = new Color(0.92f, 0.97f, 1, 0.82f);
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.angle = 0; shape.radius = 0.7f * S; shape.scale = new Vector3(1, 0.015f, 1);
            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime; velocity.enabled = false;
            ParticleSystem.NoiseModule noise = ps.noise; noise.enabled = false;
            ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            return ps;
        }
        private ParticleSystem CreateParticle(Transform guide, bool isSmoke, float radius)
        {
            GameObject go = new GameObject("CQ_" + (isSmoke ? "ExhaustSmoke" : "JetCavitation"));
            owned.Add(go); go.layer = particleLayer >= 0 ? particleLayer : guide.gameObject.layer; go.transform.SetParent(guide, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = isSmoke ? 180 : 700; main.startLifetime = isSmoke ? 4 : 4.5f;
            main.startSize = isSmoke ? new ParticleSystem.MinMaxCurve(1.2f * S) : new ParticleSystem.MinMaxCurve(0.16f * S, 0.45f * S);
            main.startSpeed = (isSmoke ? 3 : 16) * S;
            main.startColor = isSmoke ? new Color(0.38f, 0.40f, 0.42f, 0.32f) : new Color(0.86f, 0.96f, 1, 0.75f);
            main.gravityModifier = 0;
            // Explicit emission works with manual, paused simulation. Never rely
            // on rateOverTime to restart a system that was Stop()'d during setup.
            ParticleSystem.EmissionModule emission = ps.emission; emission.enabled = false; emission.rateOverTime = 0;
            ParticleSystem.ShapeModule shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = radius * S; shape.angle = isSmoke ? 10 : 12;
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime; color.enabled = true;
            Gradient gradient = new Gradient(); gradient.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                isSmoke ? new GradientAlphaKey[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(0, 1) }
                : new GradientAlphaKey[] { new GradientAlphaKey(0.8f, 0), new GradientAlphaKey(1, 0.08f), new GradientAlphaKey(0.75f, 0.6f), new GradientAlphaKey(0, 1) }); color.color = gradient;
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, isSmoke ? 4 : 2.5f));
            if (!isSmoke)
            {
                // Submerged bubbles rise from the nozzle rather than staying hidden
                // below the water plane. Surface foam receives its own low spray below.
                ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
                velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
                velocity.y = 1.8f * S;
                main.startLifetime = 4.5f;
                ParticleSystem.NoiseModule noise = ps.noise;
                noise.enabled = true; noise.strength = 0.12f * S; noise.frequency = 8; noise.scrollSpeed = 0.35f; noise.octaveCount = 1;
            }
            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = particlesMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play(false); ps.Pause(false);
            ps.Simulate(0, false, true, false); particles.Add(ps);
            rates[ps] = 0; emissionCarry[ps] = 0; return ps;
        }
        private void SetFlow(ParticleSystem ps, float strength, float rate, float speed)
        {
            if (ps == null) return;
            float nextRate = strength < 0.005f ? 0 : rate * strength;
            if (Mathf.Approximately(rates[ps], nextRate)) return;
            rates[ps] = nextRate;
            ParticleSystem.MainModule m = ps.main; m.startSpeed = speed * Mathf.Lerp(0.25f, 1, strength);
        }
        private void OnDestroy()
        {
            foreach (NavLens lamp in navLenses)
            {
                if (lamp.renderer != null) lamp.renderer.sharedMaterials = lamp.originals;
                if (lamp.glow != null) Destroy(lamp.glow);
            }
            foreach (Flag f in flags) { if (f.filter != null) f.filter.sharedMesh = f.original; if (f.mesh != null) Destroy(f.mesh); }
            foreach (GameObject go in owned) if (go != null) Destroy(go);
            if (particlesMaterial != null) Destroy(particlesMaterial);
            if (particleTexture != null) Destroy(particleTexture);
        }
    }
}
