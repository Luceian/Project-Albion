using System;
using System.Collections.Generic;
using SeaPower;
using UnityEngine;
namespace AlbionFleetCarrier
{
 internal sealed class CarrierWater
 {
  const float S=.01488094f;
  readonly Vessel vessel;
  readonly List<ParticleSystem> wash=new List<ParticleSystem>();
  readonly List<GameObject> bows=new List<GameObject>();
  readonly List<Transform> bowSockets=new List<Transform>();
  readonly List<ParticleSystem[]> bowParticles=new List<ParticleSystem[]>();
  GameObject bowSource;ParticleSystem[] sourceParticles;
  readonly float[] carry=new float[4];
  Material material;float nextBind,load;bool disposed;
  Transform Find(string n){GameObject o;if(!vessel.VP._objectsDictionary.TryGetValue(n,out o)||o==null)throw new InvalidOperationException(n);return o.transform;}
  internal CarrierWater(Vessel v){vessel=v;}
  void Bind()
  {
   var native=vessel.VP._propWash;if(native==null)return;
   var template=native.GetComponent<ParticleSystemRenderer>();if(template==null||template.sharedMaterial==null)return;
   if(material==null){
    material=new Material(template.sharedMaterial);
    if(material.HasProperty("_EmissionColor"))material.SetColor("_EmissionColor",Color.black);material.DisableKeyword("_EMISSION");
    for(int i=0;i<4;i++){
     var go=new GameObject("Carrier waterjet outlet "+(i+1));go.layer=template.gameObject.layer;go.transform.SetParent(Find("AFC_Wash"+(i+1)),false);go.transform.localRotation=Quaternion.Euler(0,180,0);
     var ps=go.AddComponent<ParticleSystem>();wash.Add(ps);ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
     var m=ps.main;m.loop=true;m.playOnAwake=false;m.simulationSpace=ParticleSystemSimulationSpace.World;m.scalingMode=ParticleSystemScalingMode.Shape;m.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;m.maxParticles=100;m.startLifetime=2;m.startSize=.6f*S;m.startSpeed=8*S;m.startColor=new Color(.6f,.68f,.7f,.35f);
     var em=ps.emission;em.enabled=false;var shape=ps.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Cone;shape.radius=.55f*S;shape.angle=8;
     var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;velocity.y=new ParticleSystem.MinMaxCurve(.55f*S);
     var fade=ps.colorOverLifetime;fade.enabled=true;var g=new Gradient();g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.8f,.12f),new GradientAlphaKey(0,1)});fade.color=g;
     var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.8f,1,3));go.GetComponent<ParticleSystemRenderer>().sharedMaterial=material;
     ParticleUtils.SetAutoDestroyAndCustomWorldSpace(go,false,null);ps.Play(false);ps.Pause(false);ps.Simulate(0,false,true,false);
    }
    Runtime.Log.LogInfo("Carrier: four native-water outlet wakes bound.");
   }
   var bow=vessel.VP._bowWave;if(bow!=null&&bows.Count==0){
    for(int i=0;i<2;i++){
     var go=UnityEngine.Object.Instantiate(bow.gameObject);go.name="Carrier outer-hull bow wave "+(i+1);go.transform.SetParent(Find("AFC_OuterBow"+(i+1)),false);go.transform.localPosition=Vector3.zero;go.transform.localRotation=Quaternion.identity;go.transform.localScale=bow.transform.localScale*.56f;
     ParticleUtils.SetAutoDestroyAndCustomWorldSpace(go,false,null);var particles=go.GetComponentsInChildren<ParticleSystem>(true);foreach(var p in particles){p.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);var m=p.main;m.playOnAwake=false;p.Play(false);p.Pause(false);}bows.Add(go);bowSockets.Add(go.transform.parent);bowParticles.Add(particles);
    }
    Runtime.Log.LogInfo("Carrier: paired outer-hull bow waves bound to native speed-controlled effect.");
   }
  }
  internal void Tick(float dt)
  {
   if(disposed||GameTime.IsPaused())return;
   if((material==null||bows.Count==0)&&Time.unscaledTime>=nextBind){nextBind=Time.unscaledTime+2;Bind();}
   float wanted=vessel.IsDestroyed?0:vessel.Compartments.WantedVelocityInKnots;load=Mathf.MoveTowards(load,Mathf.Clamp01(Mathf.Abs(wanted)/30),dt*.4f);
   for(int i=0;i<wash.Count;i++){
    var ps=wash[i];if(ps==null||(load<=0&&ps.particleCount==0))continue;ps.Simulate(dt,false,false,false);var m=ps.main;m.startSpeed=(2+6*load)*S;float n=carry[i]+36*load*dt;int count=Mathf.FloorToInt(n);carry[i]=n-count;if(count>0)ps.Emit(count);
   }
   var native=vessel.VP._bowWave;if(native==null)return;
   if(bowSource!=native.gameObject){bowSource=native.gameObject;sourceParticles=native.GetComponentsInChildren<ParticleSystem>(true);}
   var sources=sourceParticles;
   for(int i=0;i<bows.Count;i++){
    var go=bows[i];if(go==null||bowSockets[i]==null)continue;var p=bowSockets[i].position;p.y=native.transform.position.y;go.transform.position=p;
    var targets=bowParticles[i];
    for(int j=0;j<Math.Min(sources.Length,targets.Length);j++){
     var src=sources[j];var dst=targets[j];if(src==null||dst==null)continue;var em=dst.emission;var se=src.emission;em.enabled=se.enabled&&src.isPlaying&&!vessel.IsDestroyed;em.rateOverTime=se.rateOverTime;em.rateOverDistance=se.rateOverDistance;var dm=dst.main;var sm=src.main;dm.startColor=sm.startColor;dm.startSpeed=sm.startSpeed;dst.Simulate(dt,false,false,false);
    }
   }
  }
  internal void Dispose(){disposed=true;foreach(var ps in wash)if(ps!=null)UnityEngine.Object.Destroy(ps.gameObject);foreach(var o in bows)if(o!=null)UnityEngine.Object.Destroy(o);if(material!=null)UnityEngine.Object.Destroy(material);}
 }
}
