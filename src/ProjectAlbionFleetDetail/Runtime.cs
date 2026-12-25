using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using AnchorChain;
using BepInEx.Logging;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace AlbionFleetRender {
 [ACPlugin("albion.fleet.render01", "Project Albion Fleet Distance Detail", "0.2.1")]
 public sealed class Entry : IAnchorChainMod {
  public void TriggerEntryPoint() {
   if (GameObject.Find("Albion Fleet Distance Detail") != null) return;
   var host = new GameObject("Albion Fleet Distance Detail");
   UnityEngine.Object.DontDestroyOnLoad(host);
   host.AddComponent<Runtime>();
  }
 }

 public sealed class Runtime : MonoBehaviour {
  internal static ManualLogSource Log;
  static readonly Dictionary<Vessel, Detail> tracked = new Dictionary<Vessel, Detail>();
  static readonly List<Vessel> stale = new List<Vessel>();
  static bool warned;
  Harmony patch;
  float nextCheck;

  void Start() {
   Log = BepInEx.Logging.Logger.CreateLogSource("Albion Fleet Detail");
   patch = new Harmony("albion.fleet.render01");
   try {
    patch.Patch(AccessTools.Method(typeof(Vessel), "OnUpdateEveryFrame"),
     postfix: new HarmonyMethod(typeof(Runtime), "Attach"));
    Log.LogInfo("Fleet distance detail v0.2.1 ready: persistent host updates; geometry and thresholds retained; temporary profiling disabled.");
   } catch (Exception e) {
    patch.UnpatchSelf();
    Log.LogError("Distance detail unavailable; original models retained: " + e);
   }
  }

  static void Attach(Vessel __instance) {
   if (__instance == null || __instance.VP == null || __instance.VP._meshesObject == null ||
       !Rules.IsShip(__instance.getObjectIniName()) || tracked.ContainsKey(__instance)) return;
   try {
    var detail = __instance.GetComponent<Detail>();
    if (detail == null) { detail = __instance.gameObject.AddComponent<Detail>(); detail.Initialize(__instance); }
    tracked[__instance] = detail;
   } catch (Exception e) {
    if (!warned) { warned = true; Log.LogWarning("Distance detail initialization skipped: " + e); }
   }
  }

  void LateUpdate() {
   // Run on the persistent, active host: visual-root callbacks and simulation time
   // are not prerequisites for updating detail while the user moves a paused camera.
   float now = Time.unscaledTime;
   if (now < nextCheck) return;
   nextCheck = now + .2f;
   Camera camera = null;
   if (CameraManager.InstanceExists(false)) {
    var controller = CameraManager.Instance.getCurrentCamera();
    if (controller != null) camera = controller.getCamera();
   }
   stale.Clear();
   foreach (var pair in tracked) {
    if (pair.Key == null || pair.Value == null) { stale.Add(pair.Key); continue; }
    pair.Value.Tick(camera);
   }
   foreach (var vessel in stale) tracked.Remove(vessel);
  }

  void OnDestroy() {
   if (patch != null) patch.UnpatchSelf();
   foreach (var detail in tracked.Values) if (detail != null) detail.Restore();
   tracked.Clear(); stale.Clear();
  }
 }

 public sealed class Spec {
  public readonly string Original, Medium, Far;
  public readonly int Triangles, CleanTriangles;
  public Spec(string original, string medium, string far, int triangles, int cleanTriangles) {
   Original = original; Medium = medium; Far = far; Triangles = triangles; CleanTriangles = cleanTriangles;
  }
 }

 public sealed class Detail : MonoBehaviour {
  sealed class Part {
   public MeshFilter Filter;
   public Mesh Original, Medium, Far;
   public bool Retired;
  }
  readonly List<Part> parts = new List<Part>();
  readonly Dictionary<Mesh, long> triangles = new Dictionary<Mesh, long>();
  Vessel vessel;
  Transform root;
  MeshFilter[] filters;
  MeshRenderer[] renderers;
  Vector3 center;
  float diameter;
  int level, ticks, transitions;
  bool ready;
  double fraction = double.NaN;
  string status = "not ready", unit;
  internal bool Available { get { return ready && vessel != null && root != null && root.gameObject.activeInHierarchy; } }

  public void Initialize(Vessel owner) {
   vessel = owner; unit = owner.getObjectIniName(); root = owner.VP._rootGameObject.transform;
   var defs = Data.For(unit);
   if (defs == null || owner.VP._meshesObject.Length == 0 || owner.VP._meshesObject[0] == null) return;
   var dict = new Dictionary<string, Spec>();
   foreach (var spec in defs) dict[spec.Original] = spec;
   filters = owner.VP._meshesObject[0].GetComponentsInChildren<MeshFilter>(true);
   renderers = new MeshRenderer[filters.Length];
   Bounds all = new Bounds(root.position, Vector3.zero); bool have = false;
   try {
    for (int index = 0; index < filters.Length; index++) {
     var filter = filters[index]; var mesh = filter.sharedMesh;
     var renderer = filter.GetComponent<MeshRenderer>(); renderers[index] = renderer;
     if (mesh != null) CountTriangles(mesh);
     Spec spec;
     if (mesh == null || renderer == null || mesh.subMeshCount != 1 || !dict.TryGetValue(mesh.name, out spec)) continue;
     uint indices = mesh.GetIndexCount(0);
     if (indices != (uint)(spec.Triangles * 3) && indices != (uint)(spec.CleanTriangles * 3)) continue;
     // Never touch colliders, transforms, visibility, materials or damage meshes.
     var medium = ResourceLoader.Instance.getMeshResource("ships/alb_fleet_lod01/" + unit + ".obj", spec.Medium);
     var far = ResourceLoader.Instance.getMeshResource("ships/alb_fleet_lod01/" + unit + ".obj", spec.Far);
     if (medium == null || far == null) throw new InvalidOperationException("Missing distance mesh: " + spec.Original);
     CountTriangles(medium); CountTriangles(far);
     parts.Add(new Part { Filter = filter, Original = mesh, Medium = medium, Far = far });
     if (filter.gameObject.activeInHierarchy) {
      if (!have) { all = renderer.bounds; have = true; } else all.Encapsulate(renderer.bounds);
     }
    }
    if (!have || parts.Count == 0) return;
    center = root.InverseTransformPoint(all.center);
    diameter = Mathf.Max(all.size.x, Mathf.Max(all.size.y, all.size.z));
    ready = true;
    Runtime.Log.LogInfo(unit + ": distance meshes bound to " + parts.Count + " visual parts; close model retained.");
   } catch (Exception e) {
    parts.Clear(); Runtime.Log.LogWarning(unit + ": original detail retained: " + e.Message);
   }
  }

  internal void Tick(Camera camera) {
   ticks++;
   if (!ready || vessel == null || root == null) return;
   try {
    if (vessel.IsDestroyed) { Apply(0); ready = false; status = "destroyed"; return; }
    if (!root.gameObject.activeInHierarchy) { Apply(0); status = "inactive root"; return; }
    if (camera == null || !camera.isActiveAndEnabled) {
     Apply(0); fraction = double.NaN; status = camera == null ? "no camera" : "camera disabled"; return;
    }
    float distance = Vector3.Distance(camera.transform.position, root.TransformPoint(center));
    fraction = camera.orthographic ? diameter / (2 * Math.Max(.00001, camera.orthographicSize)) :
     diameter / (2 * Math.Max(.00001, distance) * Math.Tan(camera.fieldOfView * Math.PI / 360));
    Apply(Rules.Level(fraction, level)); status = "active";
   } catch (Exception e) {
    Apply(0); ready = false; status = "error";
    Runtime.Log.LogWarning("Restored original ship meshes after distance-detail error: " + e.Message);
   }
  }

  void Apply(int target) {
   if (target == level) return;
   foreach (var p in parts) {
    if (p.Retired || p.Filter == null) continue;
    var current = p.Filter.sharedMesh;
    if (current != p.Original && current != p.Medium && current != p.Far) { p.Retired = true; continue; }
    p.Filter.sharedMesh = target == 0 ? p.Original : target == 1 ? p.Medium : p.Far;
   }
   level = target; transitions++;
  }

  long CountTriangles(Mesh mesh) {
   if (mesh == null) return 0;
   long count;
   if (triangles.TryGetValue(mesh, out count)) return count;
   count = 0;
   for (int i = 0; i < mesh.subMeshCount; i++)
    if (mesh.GetTopology(i) == UnityEngine.MeshTopology.Triangles) count += mesh.GetIndexCount(i) / 3;
   triangles[mesh] = count; return count;
  }

  internal string Snapshot() {
   int original = 0, medium = 0, far = 0, other = 0, activeRenderers = 0, visibleRenderers = 0;
   long activeTriangles = 0;
   foreach (var part in parts) {
    var mesh = part.Filter == null ? null : part.Filter.sharedMesh;
    if (mesh == part.Original) original++; else if (mesh == part.Medium) medium++;
    else if (mesh == part.Far) far++; else other++;
   }
   if (filters != null) for (int i = 0; i < filters.Length; i++) {
    var filter = filters[i]; var renderer = renderers[i];
    if (filter == null || renderer == null || !renderer.enabled || !filter.gameObject.activeInHierarchy) continue;
    activeRenderers++; activeTriangles += CountTriangles(filter.sharedMesh);
    if (renderer.isVisible) visibleRenderers++;
   }
   return string.Format(CultureInfo.InvariantCulture,
    "LOD {0}#{1}: state={2}, level={3}, screenFraction={4:F3}, ticks={5}, changes={6}, actualMeshes(full/medium/far/other)={7}/{8}/{9}/{10}, activeMainModelRenderers={11}, visibleAnyCamera={12}, activeMainModelTriangles={13}",
    unit, GetInstanceID(), status, level, fraction, ticks, transitions,
    original, medium, far, other, activeRenderers, visibleRenderers, activeTriangles);
  }

  internal void Restore() { Apply(0); }
  void OnDisable() { Apply(0); }
  void OnDestroy() { Apply(0); }
 }
}
