using UnityEngine;
namespace Albion.MortarTrial {
 // Short camera-facing wisps driven by the simulation clock, without pooled game effects.
 sealed class Air {
  const float S=.01488094f;
  static Material material;
  static Mesh quad;
  Transform root;
  Transform[] puff=new Transform[9];
  double start=-2;
  static void Assets(){
   if(material&&quad)return;
   Shader sh=Shader.Find("Legacy Shaders/Particles/Alpha Blended");
   if(!sh||!sh.isSupported)sh=Shader.Find("Unlit/Transparent");
   if(!sh||!sh.isSupported)sh=Shader.Find("Legacy Shaders/Particles/Additive");
   if(!sh||!sh.isSupported){UnityEngine.Debug.LogError("[Project Albion] No air shader");return;}
   const int n=48;
   var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);
   for(int y=0;y<n;y++)for(int x=0;x<n;x++){
    float a=(x+.5f)*2/n-1,b=(y+.5f)*2/n-1;
    float d=Mathf.Clamp01(1-a*a-b*b);
    tex.SetPixel(x,y,new Color(.91f,.96f,1,d*d*(.26f+.3f*Mathf.PerlinNoise(x*.13f,y*.13f))));
   }
   tex.wrapMode=TextureWrapMode.Clamp;tex.Apply(false,true);
   material=new Material(sh);material.mainTexture=tex;
   quad=new Mesh();quad.name="TM01 air";
   quad.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0),new Vector3(.5f,-.5f,0)};
   quad.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
   quad.colors=new[]{Color.white,Color.white,Color.white,Color.white};
   quad.triangles=new[]{0,1,2,0,2,3};quad.RecalculateBounds();
  }
  public Air(Transform parent,int i){
   Assets();if(!material)return;
   root=new GameObject("TM01 vapour").transform;root.SetParent(parent,false);
   root.localPosition=S*new Vector3(i==0?.366f:-.366f,0,1.72f);
   for(int j=0;j<puff.Length;j++){
    var p=new GameObject("Mist");p.layer=parent.gameObject.layer;
    puff[j]=p.transform;p.transform.SetParent(root,false);
    p.AddComponent<MeshFilter>().sharedMesh=quad;
    var r=p.AddComponent<MeshRenderer>();r.sharedMaterial=material;
    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
   }
  }
  public void Start(double t){start=t;if(root)root.gameObject.SetActive(true);}
  public void Step(double now){
   if(!root||!root.gameObject.activeSelf)return;
   float age=(float)(now-start);
   if(age>.63f||age<0){root.gameObject.SetActive(false);return;}
   var cam=Camera.main;
   for(int i=0;i<puff.Length;i++){
    float t=Mathf.Clamp01((age-.018f*i)/.48f);
    puff[i].localPosition=S*new Vector3(Mathf.Sin(2.4f*i)*.32f*t,Mathf.Cos(2.4f*i)*.32f*t+.22f*t,.06f+t*(2.08f-.128f*i));
    puff[i].localScale=Vector3.one*(S*(.64f+.54f*t)*Mathf.Sin(Mathf.PI*t));
    if(cam)puff[i].rotation=cam.transform.rotation;
   }
  }
 }
}
