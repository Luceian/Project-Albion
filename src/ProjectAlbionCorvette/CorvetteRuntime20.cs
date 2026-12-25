using System;
using System.Collections.Generic;
using System.IO;
using AnchorChain;
using BepInEx.Logging;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace AlbionCorvette
{
    [ACPlugin("albion.corvette.test01", "Project Albion Corvette", "1.1.0")]
    public sealed class Entry : IAnchorChainMod
    {
        public void TriggerEntryPoint()
        {
            if (GameObject.Find("Albion Corvette Test 01 Runtime") != null) return;
            GameObject host = new GameObject("Albion Corvette Test 01 Runtime");
            UnityEngine.Object.DontDestroyOnLoad(host); host.AddComponent<Runtime>();
        }
    }
    public sealed class Runtime : MonoBehaviour
    {
        internal static ManualLogSource Log;
        private Harmony patch;
        private static bool failed;
        private void Start()
        {
            Log = BepInEx.Logging.Logger.CreateLogSource("Project Albion Corvette");
            patch = new Harmony("albion.corvette.test01");
            try
            {
                patch.Patch(AccessTools.Method(typeof(Vessel), "OnUpdateEveryFrame"), postfix:new HarmonyMethod(typeof(Runtime), "AfterVesselUpdate"));
                TowIntegration.Install(patch);
                Log.LogInfo("Project Albion Corvette module 1.1.0 ready: scoped acv_corvette visuals, exhaust, night lamps and independent stern towing ramps.");
            }
            catch(Exception e) { patch.UnpatchSelf(); Log.LogError("Corvette initialization failed: "+e); }
        }
        private static void AfterVesselUpdate(Vessel __instance)
        {
            if (__instance == null || !ShipScope.IsAlbion(__instance.getObjectIniName()) || __instance.VP == null || __instance.VP._objectResourcesRoot == null) return;
            try
            {
                var controller=__instance.GetComponent<Visuals>();
                if (controller == null) { controller=__instance.gameObject.AddComponent<Visuals>(); controller.Initialize(__instance); }
                controller.Tick();
            }
            catch(Exception e) { if(!failed) { failed=true; Log.LogError("Corvette visuals stopped safely; native systems retained: "+e); } }
        }
        private void OnDestroy() { if(patch!=null)patch.UnpatchSelf(); }
    }
    public sealed class Visuals : MonoBehaviour
    {
        const float S=.01488094f;
        Vessel vessel; Material smokeMaterial; Texture2D texture; JetWash jets;
        readonly List<ParticleSystem> smoke=new List<ParticleSystem>();
        readonly List<float> carry=new List<float>();
        readonly List<Lens> lenses=new List<Lens>();
        bool ready,nightKnown,night; int frame=-1; float load,nextNavigationCheck;
        class Lens { public MeshRenderer renderer; public Material[] original,lit; public Material material; }
        Transform Find(string n) { GameObject o; return vessel.VP._objectsDictionary.TryGetValue(n,out o) && o!=null ? o.transform : null; }
        public void Initialize(Vessel owner)
        {
            vessel=owner;
            try { BindLamps(); } catch(Exception e) { Runtime.Log.LogWarning("Corvette lamps unavailable: "+e.Message); }
            try { BindSmoke(); } catch(Exception e) { Runtime.Log.LogWarning("Corvette exhaust unavailable: "+e.Message); }
            try { jets=new JetWash(vessel); } catch(Exception e) { Runtime.Log.LogWarning("Corvette jet wash unavailable: "+e.Message); }
            ready=true;Runtime.Log.LogInfo("Corvette visual instance bound: "+smoke.Count+" exhaust outlets, "+lenses.Count+" lens groups.");
        }
        void BindLamps()
        {
            Shader sh=Shader.Find("Standard"); if(sh==null || !sh.isSupported)sh=Shader.Find("Unlit/Color");
            if(sh==null || !sh.isSupported)throw new InvalidOperationException("No lamp shader");
            foreach(var pair in CorvetteData.Lamps)
            {
                Transform node=Find(pair.Key);if(node==null)throw new InvalidOperationException("Missing "+pair.Key);
                foreach(var r in node.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var l=new Lens();l.renderer=r;l.original=r.sharedMaterials;l.material=new Material(sh);
                    l.material.SetColor("_Color",pair.Value);
                    if(l.material.HasProperty("_EmissionColor")){l.material.EnableKeyword("_EMISSION");l.material.SetColor("_EmissionColor",pair.Value*4);}
                    l.lit=new Material[l.original.Length];for(int i=0;i<l.lit.Length;i++)l.lit[i]=l.material;lenses.Add(l);
                }
            }
        }
        void BindSmoke()
        {
            Shader sh=Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if(sh==null || !sh.isSupported)sh=Shader.Find("Particles/Standard Unlit");
            if(sh==null || !sh.isSupported)throw new InvalidOperationException("No supported smoke shader");
            smokeMaterial=new Material(sh);
            if(smokeMaterial.HasProperty("_Mode"))smokeMaterial.SetFloat("_Mode",2);
            if(smokeMaterial.HasProperty("_SrcBlend"))smokeMaterial.SetInt("_SrcBlend",5);
            if(smokeMaterial.HasProperty("_DstBlend"))smokeMaterial.SetInt("_DstBlend",10);
            if(smokeMaterial.HasProperty("_ZWrite"))smokeMaterial.SetInt("_ZWrite",0);
            smokeMaterial.DisableKeyword("_ALPHATEST_ON");smokeMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");smokeMaterial.DisableKeyword("SOFTPARTICLES_ON");smokeMaterial.EnableKeyword("_ALPHABLEND_ON");smokeMaterial.renderQueue=3100;
            texture=new Texture2D(64,64,TextureFormat.RGBA32,false);texture.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color[4096];for(int y=0;y<64;y++)for(int x=0;x<64;x++){float r=new Vector2((x-31.5f)/32,(y-31.5f)/35).magnitude;pixels[y*64+x]=new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r),2));}
            texture.SetPixels(pixels);texture.Apply();smokeMaterial.mainTexture=texture;
            if(smokeMaterial.HasProperty("_Color"))smokeMaterial.SetColor("_Color",Color.white);
            if(smokeMaterial.HasProperty("_TintColor"))smokeMaterial.SetColor("_TintColor",Color.white);
            int layer=vessel.VP._objectResourcesRoot.layer;
            foreach(var r in vessel.VP._objectResourcesRoot.GetComponentsInChildren<ParticleSystemRenderer>(true))if(r.sharedMaterial!=null){layer=r.gameObject.layer;break;}
            for(int i=1;i<=4;i++)
            {
                Transform socket=Find("ACV_Exhaust_"+i.ToString("00"));if(socket==null)throw new InvalidOperationException("Missing exhaust "+i);
                var go=new GameObject("Corvette exhaust "+i);go.layer=layer;go.transform.SetParent(socket,false);go.transform.localRotation=Quaternion.Euler(-90,0,0);
                var ps=go.AddComponent<ParticleSystem>();smoke.Add(ps);carry.Add(0);ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=ps.main;main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.Local;main.scalingMode=ParticleSystemScalingMode.Shape;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;main.maxParticles=90;main.startLifetime=4;main.startSize=1.0f*S;main.startSpeed=2.7f*S;main.startColor=new Color(.38f,.4f,.42f,.28f);
                var emission=ps.emission;emission.enabled=false;
                var shape=ps.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Cone;shape.radius=.30f*S;shape.angle=10;
                var fade=ps.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.15f),new GradientAlphaKey(0,1)});fade.color=gradient;
                var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.6f,1,4));
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial=smokeMaterial;
                ParticleUtils.SetAutoDestroyAndCustomWorldSpace(go,false,null);
                ps.Play(false);ps.Pause(false);ps.Simulate(0,false,true,false);
            }
        }
        public void Tick()
        {
            if(!ready || vessel==null || frame==Time.frameCount)return;frame=Time.frameCount;
            if(!nightKnown || Time.unscaledTime>=nextNavigationCheck || vessel.IsDestroyed && night)
            {
                nextNavigationCheck=Time.unscaledTime+.5f;
                float altitude=DynamicSky.Instance!=null?DynamicSky.Instance.getSunAltitude():float.NaN;
                bool lit=!vessel.IsDestroyed && (float.IsNaN(altitude)?night:altitude<(nightKnown && night?.5f:0f));
                if(!nightKnown || lit!=night){foreach(var l in lenses)if(l.renderer!=null)l.renderer.sharedMaterials=lit?l.lit:l.original;night=lit;nightKnown=true;}
            }
            if(GameTime.IsPaused())return;
            float dt=Mathf.Max(0,(float)GameTime.deltaTime);float wanted=vessel.IsDestroyed?0:(float)vessel.Compartments.WantedVelocityInKnots;
            load=Mathf.MoveTowards(load,Mathf.Clamp01(Mathf.Abs(wanted)/35),dt*.35f);float step=Mathf.Min(dt,.25f);
            if(jets!=null)jets.Tick(load,step);
            for(int i=0;i<smoke.Count;i++){var ps=smoke[i];if(ps==null || (load<=0 && ps.particleCount==0))continue;ps.Simulate(step,false,false,false);float n=carry[i]+12*load*step;int count=Mathf.FloorToInt(n);carry[i]=n-count;if(count>0)ps.Emit(count);}
        }
        void OnDestroy()
        {
            if(jets!=null)jets.Dispose();
            foreach(var l in lenses){if(l.renderer!=null)l.renderer.sharedMaterials=l.original;if(l.material!=null)Destroy(l.material);}
            foreach(var ps in smoke)if(ps!=null)Destroy(ps.gameObject);
            if(smokeMaterial!=null)Destroy(smokeMaterial);if(texture!=null)Destroy(texture);
        }
    }
}
