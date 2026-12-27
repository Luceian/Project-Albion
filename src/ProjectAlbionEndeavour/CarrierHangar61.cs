using System;
using System.Collections.Generic;
using System.IO;
using SeaPower;
using HarmonyLib;
using UnityEngine;

namespace AlbionCarrierTest
{
    internal static class HangarInventory
    {
        private static readonly string[] Supported={"alb_wyvern_has1","alb_wyvern_ah2"};
        internal static string Key(string value)
        {
            if(value==Supported[0] || value==Supported[1])return value;
            return String.IsNullOrEmpty(value) ? "" : Path.GetFileNameWithoutExtension(value.Replace('\\','/')).ToLowerInvariant();
        }
        private static void Add(Dictionary<string,int> result,string key,int amount)
        {
            key=Key(key);if(key.Length==0 || amount<=0)return;
            int previous;result.TryGetValue(key,out previous);result[key]=previous+amount;
        }
        internal static Dictionary<string,int> Read(FlightDeck deck)
        {
            var result=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            Read(deck,result,new HashSet<FlightDeckTask>());return result;
        }
        internal static void Read(FlightDeck deck,Dictionary<string,int> result,HashSet<FlightDeckTask> tasks)
        {
            result.Clear();tasks.Clear();
            // Native Numbers excludes reserved launch groups and cooldowns.
            // Spawned launch/recovery aircraft already have their own model.
            foreach(var vehicle in deck._vehiclesOnBoard)
                if(vehicle!=null)Add(result,vehicle._fileName,vehicle.Numbers);
            foreach(var task in deck.FlightDeckTasks)tasks.Add(task);
            foreach(var task in deck._flightDeckTasksToAdd)tasks.Add(task);
            foreach(var task in deck._flightDeckTasksToRemove)tasks.Remove(task);
            foreach(var task in tasks)
            {
                var pending=task as PendingLaunchTask;
                if(pending!=null && pending.VehicleType!=null)
                    Add(result,pending.VehicleType._fileName,pending.LaunchCount);
                var cooldown=task as CoolDownTask;
                if(cooldown!=null)Add(result,cooldown.iniRef,1);
            }
        }
        internal static string[] Plan(string[] previous,Dictionary<string,int> requested)
        {
            var remaining=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            var result=new string[previous.Length];Plan(previous,requested,result,remaining);return result;
        }
        internal static void Plan(string[] previous,Dictionary<string,int> requested,string[] result,Dictionary<string,int> remaining)
        {
            remaining.Clear();Array.Clear(result,0,result.Length);
            foreach(var pair in requested)
                if(pair.Key=="alb_wyvern_has1" || pair.Key=="alb_wyvern_ah2")remaining[pair.Key]=Math.Max(0,pair.Value);
            // Preserve occupied spaces when another aircraft leaves or returns.
            for(int i=0;i<result.Length;i++)
            {
                int count;var key=previous[i];
                if(key!=null && remaining.TryGetValue(key,out count) && count>0){result[i]=key;remaining[key]=count-1;}
            }
            foreach(string key in Supported)
            {
                int count;if(!remaining.TryGetValue(key,out count))continue;
                for(int i=0;i<result.Length && count>0;i++)
                    if(result[i]==null){result[i]=key;count--;}
            }
        }
    }
    internal static class HangarIntegration
    {
        private static bool failed;
        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(FlightDeck),"OnUpdate"),postfix:new HarmonyMethod(typeof(HangarIntegration),"AfterUpdate"));
        }
        private static void AfterUpdate(FlightDeck __instance)
        {
            try
            {
                ObjectBase owner=__instance._baseObject;
                if(owner==null || owner.IsDestroyed || !ShipScope.IsAlbion(owner.getObjectIniName()))return;
                var display=owner.GetComponent<HangarDisplay>();
                if(display==null)display=owner.gameObject.AddComponent<HangarDisplay>();
                display.Deck=__instance;
            }
            catch(Exception ex)
            {
                if(!failed){failed=true;UnityEngine.Debug.LogError("[Project Albion] Hangar display attachment failed; native flight deck unchanged: "+ex);}
            }
        }
    }
    public sealed class HangarDisplay : MonoBehaviour
    {
        internal FlightDeck Deck;
        private Transform[] slots;
        private GameObject[] displayed;
        private string[] current;
        private readonly Dictionary<string,MeshFilter[]> templates=new Dictionary<string,MeshFilter[]>();
        private readonly HashSet<string> warned=new HashSet<string>();
        private readonly Dictionary<string,int> counts=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string,int> remaining=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<FlightDeckTask> taskScratch=new HashSet<FlightDeckTask>();
        private string[] plan;
        private bool ready;
        private bool Bind()
        {
            if(Deck==null || Deck._baseObject==null || Deck._baseObject._obp==null)return false;
            var objects=Deck._baseObject._obp._objectsDictionary;
            // Preserve the eight-space display for the previous ship definition.
            int capacity=objects.ContainsKey("ACT_HangarSlot09") ? 16 : 8;
            if(slots==null || slots.Length!=capacity)slots=new Transform[capacity];
            for(int i=0;i<capacity;i++)
            {
                GameObject slot;if(!objects.TryGetValue("ACT_HangarSlot"+(i+1).ToString("00"),out slot) || slot==null)return false;
                slots[i]=slot.transform;
            }
            foreach(var tag in new[]{"HAS1","AH2"})
            {
                GameObject template;
                if(!objects.TryGetValue("ACT_HangarTemplate_"+tag,out template) || template==null)return false;
                var parts=template.GetComponentsInChildren<MeshFilter>(true);
                if(parts.Length<2)return false;
                templates[tag=="HAS1"?"alb_wyvern_has1":"alb_wyvern_ah2"]=parts;
                // INI leaf Scale=0 prevents a template flash before startup;
                // its parent stays invertible during native loading.
                template.SetActive(false);
            }
            displayed=new GameObject[capacity];
            current=new string[capacity];
            plan=new string[capacity];
            ready=true;

            return true;
        }
        private GameObject Build(string type,int index)
        {
            GameObject root=new GameObject("Parked "+type+" "+(index+1));
            root.SetActive(false);root.transform.SetParent(slots[index],false);root.layer=slots[index].gameObject.layer;
            displayed[index]=root; // Retain ownership even if a part fails.
            foreach(var src in templates[type])
            {
                if(src.sharedMesh==null || !src.sharedMesh.name.StartsWith("act_parked_",StringComparison.Ordinal))continue;
                var renderer=src.GetComponent<MeshRenderer>();if(renderer==null)continue;
                var part=new GameObject(src.sharedMesh.name);part.layer=src.gameObject.layer;part.transform.SetParent(root.transform,false);
                // Assets are baked in aircraft-local coordinates. Sharing the
                // native meshes/materials avoids duplicating the assets.
                part.AddComponent<MeshFilter>().sharedMesh=src.sharedMesh;
                var dst=part.AddComponent<MeshRenderer>();dst.sharedMaterials=renderer.sharedMaterials;
                dst.shadowCastingMode=renderer.shadowCastingMode;dst.receiveShadows=renderer.receiveShadows;
            }
            root.SetActive(true);return root;
        }
        private void LateUpdate()
        {
            try
            {
                if(Deck==null || Deck._baseObject==null || Deck._baseObject.IsDestroyed){Clear();return;}
                if(!ready && !Bind())return;
                HangarInventory.Read(Deck,counts,taskScratch);
                foreach(var pair in counts)
                    if(!templates.ContainsKey(pair.Key) && warned.Add(pair.Key))
                        UnityEngine.Debug.LogError("[Project Albion] No parked visual for "+pair.Key+"; leaving its hangar space unrepresented. Native aircraft retained.");
                HangarInventory.Plan(current,counts,plan,remaining);
                for(int i=0;i<plan.Length;i++)
                {
                    if(plan[i]==current[i])continue;
                    if(displayed[i]!=null){displayed[i].SetActive(false);Destroy(displayed[i]);displayed[i]=null;}
                    current[i]=plan[i];
                    if(plan[i]!=null)Build(plan[i],i);
                }
            }
            catch(Exception ex)
            {
                Clear();enabled=false;
                UnityEngine.Debug.LogError("[Project Albion] Endeavour hangar visuals disabled; native aircraft operations unchanged: "+ex);
            }
        }
        private void Clear()
        {
            if(displayed==null)return;
            for(int i=0;i<displayed.Length;i++)
            {
                if(displayed[i]!=null){displayed[i].SetActive(false);Destroy(displayed[i]);displayed[i]=null;}
                current[i]=null;
            }
        }
        private void OnDestroy(){Clear();}
    }
}
