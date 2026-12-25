using System;
using System.Collections;
using System.Reflection;
using AnchorChain;
using BepInEx.Logging;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace AlbionCarrierTest
{
    [ACPlugin("albion.carrier.integration01", "Project Albion Endeavour and Arbalest", "1.0.1")]
    public sealed class Entry : IAnchorChainMod
    {
        public void TriggerEntryPoint()
        {
            const string name = "Albion Carrier Integration Test 05";
            if (GameObject.Find(name) != null) return;
            GameObject host = new GameObject(name);
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<Runtime>();
        }
    }
    public sealed class Runtime : MonoBehaviour
    {
        internal static ManualLogSource Log;
        private Harmony harmony;
        private static bool failureLogged;
        private static readonly FieldInfo Launched = AccessTools.Field(typeof(WeaponBase), "_isLaunched");
        private void Start()
        {
            Log = BepInEx.Logging.Logger.CreateLogSource("Project Albion Endeavour");
            harmony = new Harmony("albion.carrier.integration01");
            try
            {
                harmony.Patch(AccessTools.Method(typeof(Missile), "OnUpdateEveryFrame"),
                    postfix: new HarmonyMethod(typeof(Runtime), "AfterMissileUpdate"));
                
                TowIntegration.Install(harmony);
                HangarIntegration.Install(harmony);
                Log.LogInfo("Project Albion Endeavour module 1.0.1 ready: Arbalest staging, shared tow systems and live Wyvern hangar. Scoped unit: act_helicopter_carrier; missile: act_arbalest_hm1.");
            }
            catch (Exception e) { harmony.UnpatchSelf(); Log.LogError("Endeavour module initialization failed: " + e); }
        }
        private static void AfterMissileUpdate(Missile __instance)
        {
            try
            {
                if (__instance == null || __instance.IsDestroyed || !String.Equals(System.IO.Path.GetFileNameWithoutExtension(__instance.getObjectIniName()),"act_arbalest_hm1",StringComparison.OrdinalIgnoreCase)) return;
                var stage = __instance.GetComponent<ArbalestStages>();
                if (stage == null) stage = __instance.gameObject.AddComponent<ArbalestStages>();
                if (!stage.IsReady) stage.Bind(__instance);
                if(Launched!=null && (bool)Launched.GetValue(__instance))stage.Tick();
            }
            catch (Exception e)
            {
                if (!failureLogged) { failureLogged = true; Log.LogError("Arbalest visual integration failed; native flight retained: " + e); }
            }
        }
        private void OnDestroy()
        {
            if (harmony != null) harmony.UnpatchSelf();
            
        }
    }
    public sealed class ArbalestStages : MonoBehaviour
    {
        private const float S = .01488094f;
        private Missile missile;
        private GameObject boost, stored;
        private Transform second, boosterTemplate;
        private bool separated, ready;
        public bool IsReady { get { return ready; } }
        private static readonly FieldInfo Effects = AccessTools.Field(typeof(Missile), "_flightEffects");
        public void Bind(Missile owner)
        {
            missile = owner;
            boost = owner._weaponInstance._mainMesh;
            stored = owner._weaponInstance._mainMeshForLaunch;
            foreach (MeshFilter f in owner.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue;
                if (f.sharedMesh.name.StartsWith("act_arbalest_stage2", StringComparison.Ordinal)) second = f.transform;
                if (f.sharedMesh.name.StartsWith("act_arbalest_booster", StringComparison.Ordinal)) boosterTemplate = f.transform;
            }
            if (boost == null || second == null || boosterTemplate == null)
                throw new InvalidOperationException("Missing Arbalest model: boost="+(boost!=null)+", stage2="+(second!=null)+", booster="+(boosterTemplate!=null));
            second.localScale = Vector3.zero; boosterTemplate.localScale = Vector3.zero;
            ready = true;
            Runtime.Log.LogInfo("Arbalest launch bound: full launch-and-climb stage, then complete stage two.");
        }
        public void Tick()
        {
            if (!ready || missile == null || missile.IsDestroyed) return;
            double age = GameTime.missionElapsedTime - missile._launchTime;
            // Cosmetic staging only: native guidance, target tracking and damage
            // continue on this same missile instance. No spawned live warhead.
            bool atAltitude = missile.transform.position.y >= 800f * S;
            bool restoringTerminal = missile._flightStage.ToString().IndexOf("Terminal", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!separated && age >= 8 && (atAltitude || restoringTerminal)) Separate(age, age < 35);
            if (separated)
            {
                if (stored != null) stored.SetActive(false);
                boost.SetActive(false); second.gameObject.SetActive(true); second.localScale = Vector3.one;
            }
        }
        private void Separate(double age, bool showDebris)
        {
            separated = true;
            if (showDebris)
            {
                // Visual mesh only: no collider, ammunition, seeker, or damage.
                GameObject piece = new GameObject("Arbalest spent booster (visual)");
                piece.transform.SetParent(missile.transform, false);
                piece.transform.position = boosterTemplate.position;
                piece.transform.rotation = boosterTemplate.rotation;
                piece.transform.localScale = Vector3.one;
                piece.layer = boost.layer;
                var src = boosterTemplate.GetComponent<MeshFilter>();
                piece.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
                piece.AddComponent<MeshRenderer>().sharedMaterials = boosterTemplate.GetComponent<MeshRenderer>().sharedMaterials;
                var visual = piece.AddComponent<SpentBooster>(); visual.started = GameTime.missionElapsedTime;
            }
            if (Effects != null)
            {
                IEnumerable fx = Effects.GetValue(missile) as IEnumerable;
                if (fx != null) foreach (object effect in fx)
                {
                    Type t = effect.GetType(); int type = Convert.ToInt32(AccessTools.Field(t,"type").GetValue(effect));
                    if (type == 0)
                    {
                        GameObject go = AccessTools.Field(t,"instance").GetValue(effect) as GameObject;
                        if (go != null) foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                        AccessTools.Field(t,"endDelay").SetValue(effect, (float)age);
                    }
                    else if (type == 1) AccessTools.Field(t,"startDelay").SetValue(effect, 0f);
                }
            }
            Runtime.Log.LogInfo("Arbalest booster separated; stage two remains intact to impact. Age " + age.ToString("F1") + " s.");
        }
    }
    public sealed class SpentBooster : MonoBehaviour
    {
        internal double started;
        private Vector3 initial;
        private void Start() { initial = transform.localPosition; }
        private void LateUpdate()
        {
            float t = (float)(GameTime.missionElapsedTime - started);
            if (t > 5) { Destroy(gameObject); return; }
            transform.localPosition = initial + new Vector3(0, -.012f*t*t, -.08f*t - .03f*t*t);
            transform.localRotation = Quaternion.Euler(t*9, t*3, t*12);
        }
    }
}
