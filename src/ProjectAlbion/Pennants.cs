using System;
using System.Collections.Generic;
using System.Reflection;
using SeaPower;
using UnityEngine;
using Obj = UnityEngine.Object;

namespace ProjectAlbion.Workshop
{
    internal static class Pennants
    {
        sealed class Binding
        {
            internal string Ensign;
            internal GameObject Cloth;
            internal Renderer Source;
            internal bool Visible;
            internal void Clear()
            {
                if (Cloth != null) { Cloth.SetActive(false); Obj.Destroy(Cloth); }
                Source = null;
                Cloth = null;
                Visible = false;
            }
        }

        static readonly Dictionary<Vessel,Binding> ships = new Dictionary<Vessel,Binding>();
        static readonly List<Vessel> retired = new List<Vessel>();
        static bool installed;
        static readonly Mesh[] shapes = new Mesh[3];
        static Material material;
        static Texture2D paint;
        static IniHandler mission;
        static string section, tag, path, statePath;
        static float next, refresh;
        static bool warned;
        static PropertyInfo enabled, instance;

        internal static void Install()
        {
            installed = true;
            var api = typeof(Vessel).Assembly.GetType("SeapowerUI.ViewModels.LinearCampaignForceFlagship");
            if (api != null)
            {
                enabled = api.GetProperty("EnabledNow", BindingFlags.Public | BindingFlags.Static);
                instance = api.GetProperty("InstanceId", BindingFlags.Public | BindingFlags.Static);
            }
        }

        static void Report(Exception e)
        {
            if (warned || !installed) return;
            warned = true;
            UnityEngine.Debug.LogError("[Project Albion] Albion pennant check: " + e);
        }
        internal static void Observe(Vessel v)
        {
            if (!installed || v == null || ships.ContainsKey(v)) return;
            try
            {
                var key = PennantRules.Ensign(v.getObjectIniName());
                if (key != null) ships.Add(v,new Binding { Ensign = key });
            }
            catch (Exception e) { Report(e); }
        }

        static void Designation()
        {
            IniHandler active = SceneCreator.InstanceExists(false) ? SceneCreator.Instance.MissionIni : null;
            if (ReferenceEquals(active,mission) && path == Globals._currentCampaignFilePath &&
                statePath == Globals._campaignTempFilePath && Time.unscaledTime < refresh) return;
            section = tag = null;
            mission = active;
            path = Globals._currentCampaignFilePath;
            statePath = Globals._campaignTempFilePath;
            refresh = Time.unscaledTime + 4f;
            section = PennantRules.Section(active == null ? null : active.Data);
            if (section != null)
            {
                string id;
                if (active.Data[section].TryGetValue("CampaignTag",out id)) tag = id;
                return;
            }
            if (enabled == null || instance == null || string.IsNullOrWhiteSpace(path)
                || string.IsNullOrWhiteSpace(statePath) || !System.IO.File.Exists(statePath)) return;
            if (true.Equals(enabled.GetValue(null,null))) tag = instance.GetValue(null,null) as string;
        }

        static bool Alive(Vessel v)
        {
            if (v == null || v.IsDestroyed || v._destroyedInSave) return false;
            var c = v.Compartments;
            return c == null || (!c._isSinking && !c._capSized);
        }

        static bool Selected(Vessel v)
        {
            if (!Alive(v) || v._taskforce == null) return false;
            var f = v.Formation;
            bool leader = f != null && f.LeaderStation != null && f.LeaderStation.UnitObject == v && v.IsFormationLeader;
            bool companion = false;
            if (leader && f.Stations != null)
            {
                foreach (var station in f.Stations)
                {
                    var other = station == null ? null : station.UnitObject as Vessel;
                    if (other != null && other != v && other.Formation == f && other._taskforce == v._taskforce && Alive(other))
                    { companion = true; break; }
                }
            }
            return PennantRules.Fly(true,v.IsPlayerUnit,v._sectionName,v._campaignTag,section,tag,leader,companion);
        }

        static void Update(Vessel v, Binding b)
        {
            bool show = Selected(v);
            if (show)
            {
                var flag = v.VP != null && v.VP._objectsDictionary != null ? ConquerorVisuals.Plugin.Find(v,b.Ensign) : null;
                if (b.Cloth != null && b.Cloth.transform.parent != flag) b.Clear();
                if (flag != null && b.Source == null) b.Source = flag.GetComponent<MeshRenderer>();
                show = flag != null && b.Source != null && b.Source.enabled && b.Source.sharedMaterial != null;
                if (show && b.Cloth == null)
                {
                    int fit = b.Ensign == "CQ_Flag_Main" || b.Ensign == "AFC_Ensign" ? 1 : b.Ensign == "ACT_Flag_Mast" ? 2 : 0;
                    var mesh = Prepare(b.Source.sharedMaterial,fit);
                    var obj = b.Cloth = new GameObject("Albion • command pennant");
                    obj.SetActive(false);
                    obj.layer = flag.gameObject.layer;
                    obj.transform.SetParent(flag,false);
                    obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                    obj.AddComponent<MeshRenderer>().sharedMaterial = material;
                }
            }
            if (b.Cloth != null && b.Cloth.activeSelf != show) b.Cloth.SetActive(show);
            if (b.Visible == show) return;
            b.Visible = show;
        }

        internal static void Tick()
        {
            if (!installed || ships.Count == 0 || Time.unscaledTime < next) return;
            next = Time.unscaledTime + .20f;
            try { Designation(); }
            catch (Exception e) { Report(e); }
            retired.Clear();
            foreach (var item in ships)
            {
                if (item.Key == null) { item.Value.Clear(); retired.Add(item.Key); continue; }
                try { Update(item.Key,item.Value); }
                catch (Exception e) { item.Value.Clear(); Report(e); }
            }
            foreach (var v in retired) ships.Remove(v);
            retired.Clear();
        }

        // Local coordinates of the top hoist, top fly and lower hoist of the
        // shared Kilauea animated ensign. Its origin is well outside the cloth.
        static Mesh Prepare(Material source, int fit)
        {
            if (shapes[fit] != null && material != null) return shapes[fit];
            var a = new Vector3(.39743471f,.00028174f,.52985150f);
            var fly = new Vector3(.43566909f,-.00033346f,.52636254f)-a;
            var up = a-new Vector3(.39500561f,-.00421348f,.50435787f);
            float h = fit == 1 ? .63f : .35f;
            var offset = fit == 2 ? fly*.06f : Vector3.zero;
            var vv = new List<Vector3>(); var uv = new List<Vector2>();
            var colors = new List<Color32>(); var triangles = new List<int>();
            Action<int,int,int> face = (i,j,k) => { triangles.Add(i); triangles.Add(j); triangles.Add(k); };
            Action<int,int,int,int> quad = (i,j,k,l) => { face(i,j,k); face(k,l,i); };
            for (int i=0;i<=16;i++)
            {
                float u = i/16f;
                var centre = a+offset+up*h+fly*(.96f*u);
                float half = .225f*(1f-.96f*u);
                byte tint = (byte)Math.Min(255, i*64);
                for(int j=0;j<2;j++)
                {
                    vv.Add(centre + up*(j==0?-half:half));
                    uv.Add(new Vector2(.02f+.94f*u,j==0?.05f:.95f));
                    colors.Add(new Color32(tint,tint,tint,tint));
                }
                if(i>0) quad(i*2-2,i*2,i*2+1,i*2-1);
            }
            // Independent back normals keep the two sides lit when viewed from either beam.
            int back=vv.Count;
            vv.AddRange(vv.ToArray()); uv.AddRange(uv.ToArray()); colors.AddRange(colors.ToArray());
            for(int i=0,n=triangles.Count;i<n;i+=3)
                face(back+triangles[i+2],back+triangles[i+1],back+triangles[i]);
            // A short halyard extension holds the hoist above the existing ensign.
            var side = Vector3.Cross(up,fly).normalized;
            Action<Vector3,Vector3> stay = (bottom,top) => {
                int start=vv.Count;
                var tangent=Vector3.Cross(side,top-bottom).normalized;
                for(int i=0;i<6;i++)
                {
                    float angle = i*Mathf.PI/3;
                    var r = (side*Mathf.Cos(angle)+tangent*Mathf.Sin(angle))*up.magnitude*.011f;
                    vv.Add(bottom+r); vv.Add(top+r);
                    for(int j=0;j<2;j++) { uv.Add(new Vector2(.992f,.5f));colors.Add(new Color32(0,0,0,0)); }
                    int k=start+i*2, l=start+(i+1)%6*2;
                    face(k,l+1,l);face(l+1,k,k+1);
                }
            };
            stay(a+offset-up*.02f,a+offset+up*(h+.24f));
            if (fit==2) stay(a,a+offset);
            var mesh = shapes[fit] = new Mesh { name = "Albion • command pennant" };
            mesh.SetVertices(vv); mesh.SetUVs(0,uv); mesh.SetColors(colors);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            var bounds=mesh.bounds;bounds.Expand(.03f);mesh.bounds=bounds;
            if (material != null) return mesh;
            paint = new Texture2D(128,32,TextureFormat.RGBA32,true);
            paint.name="Albion • command colours";paint.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[4096];
            for(int y=0;y<32;y++) for(int x=0;x<128;x++)
                pixels[y*128+x]=x>=125 ? new Color32(138,146,151,255) :
                    x>72 ? new Color32(14,40,76,255) :
                    (x>=19 && x<25 || y>=13 && y<19) ? new Color32(198,26,47,255) : new Color32(249,248,239,255);
            paint.SetPixels32(pixels);paint.Apply(true,true);
            material = new Material(source) { name="Albion • command wind" };
            material.SetTexture("_MainTex",paint);
            return mesh;
        }
        internal static void Shutdown()
        {
            foreach (var b in ships.Values) b.Clear();
            ships.Clear(); retired.Clear();
            if (material != null) Obj.Destroy(material);
            foreach (var shape in shapes) if (shape != null) Obj.Destroy(shape);
            Array.Clear(shapes,0,shapes.Length);
            if (paint != null) Obj.Destroy(paint);
            installed=false; mission=null; path=statePath=tag=section=null; next=refresh=0;
        }
    }
}
