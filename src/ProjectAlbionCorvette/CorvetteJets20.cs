using System;
using System.Collections.Generic;
using UnityEngine;
using SeaPower;
namespace AlbionCorvette
{
    internal sealed class JetWash
    {
        const float S=.01488094f;
        readonly Vessel vessel;
        readonly List<ParticleSystem> systems=new List<ParticleSystem>();
        readonly Transform[] nozzles=new Transform[2],commands=new Transform[2],outlets=new Transform[2];
        readonly float[] carry=new float[2];
        readonly List<Link> links=new List<Link>();
        class Link { public Transform body,end;public float length; }
        Material material;float nextBind;bool disposed;
        Transform Find(string name)
        {
            GameObject o;
            if(!vessel.VP._objectsDictionary.TryGetValue(name,out o) || o==null)throw new InvalidOperationException("Missing "+name);
            return o.transform;
        }
        internal JetWash(Vessel owner)
        {
            vessel=owner;int i=0;
            foreach(string side in new[]{"Port","Starboard"})
            {
                nozzles[i]=Find("ACV_Jet_"+side);commands[i]=Find("ACV_Jet_Control_"+side);outlets[i]=Find("ACV_Wash_"+side);i++;
                foreach(string tag in new[]{"Port","Starboard"})
                {
                    var l=new Link();l.body=Find("ACV_Actuator_"+side+"_"+tag);l.end=Find("ACV_Actuator_End_"+side+"_"+tag);
                    l.length=Vector3.Distance(l.body.position,l.end.position);links.Add(l);
                }
            }
        }
        void Bind()
        {
            // Borrow the game's actual water material and its foam texture;
            // never use the exhaust sprite/shader for underwater wash.
            var native=vessel.VP._propWash;if(native==null)return;
            var template=native.GetComponent<ParticleSystemRenderer>();
            if(template==null || template.sharedMaterial==null)return;
            material=new Material(template.sharedMaterial);
            if(material.HasProperty("_EmissionColor"))material.SetColor("_EmissionColor",Color.black);
            material.DisableKeyword("_EMISSION");
            for(int i=0;i<2;i++)
            {
                var go=new GameObject("Corvette outlet wash "+i);go.layer=template.gameObject.layer;
                go.transform.SetParent(outlets[i],false);go.transform.localRotation=Quaternion.Euler(0,180,0);
                var ps=go.AddComponent<ParticleSystem>();systems.Add(ps);ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=ps.main;main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.Local;
                main.scalingMode=ParticleSystemScalingMode.Shape;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
                main.maxParticles=64;main.startLifetime=1.7f;main.startSize=.36f*S;main.startSpeed=5f*S;
                main.startColor=new Color(.45f,.52f,.55f,.24f);
                var emission=ps.emission;emission.enabled=false;
                var shape=ps.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Cone;shape.radius=.25f*S;shape.angle=5;
                var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;velocity.y=new ParticleSystem.MinMaxCurve(.35f*S);
                var fade=ps.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();
                gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.75f,.15f),new GradientAlphaKey(0,1)});fade.color=gradient;
                var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.7f,1,2.2f));
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial=material;
                ParticleUtils.SetAutoDestroyAndCustomWorldSpace(go,false,null);
                ps.Play(false);ps.Pause(false);ps.Simulate(0,false,true,false);
            }
            Runtime.Log.LogInfo("Corvette waterjets: native water material, restrained outlet wash, 15-degree visual nozzle travel.");
        }
        internal void Tick(float load,float dt)
        {
            if(disposed)return;
            for(int i=0;i<2;i++)
            {
                float angle=Mathf.Clamp(Mathf.DeltaAngle(0,commands[i].localEulerAngles.y),-15,15);
                nozzles[i].localRotation=Quaternion.Euler(0,angle,0);
            }
            foreach(var l in links)
            {
                Vector3 direction=l.end.position-l.body.position;float length=direction.magnitude;if(length<.00001f || l.length<.00001f)continue;
                l.body.rotation=Quaternion.LookRotation(direction/length,vessel.VP._objectResourcesRoot.transform.up);
                l.body.localScale=new Vector3(1,1,length/l.length);
            }
            if(material==null && Time.unscaledTime>=nextBind){nextBind=Time.unscaledTime+1;Bind();}
            for(int i=0;i<systems.Count;i++)
            {
                var ps=systems[i];if(ps==null || (load<=0 && ps.particleCount==0))continue;
                ps.Simulate(dt,false,false,false);var main=ps.main;main.startSpeed=(1.5f+3.5f*load)*S;
                float n=carry[i]+26*load*dt;int count=Mathf.FloorToInt(n);carry[i]=n-count;if(count>0)ps.Emit(count);
            }
        }
        internal void Dispose()
        {
            disposed=true;foreach(var ps in systems)if(ps!=null)UnityEngine.Object.Destroy(ps.gameObject);systems.Clear();
            if(material!=null)UnityEngine.Object.Destroy(material);
        }
    }
}
