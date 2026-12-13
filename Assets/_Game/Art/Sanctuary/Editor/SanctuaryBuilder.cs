using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;
using R=UnityEngine.Random;

namespace FateRogue.Art
{
    public static class SanctuaryBuilder
    {
        const string Path="Assets/_Game/Art/Sanctuary/";
        const string Scene="Assets/_Game/Scenes/ForestSanctuary.unity";
        static readonly Dictionary<string,Material> materials=new();
        static readonly List<MeshRenderer> pieces=new();
        static Camera camera;
        static Material Mat(string hex,float glow=0,string texture=null)
        {
            string key=texture??hex+(glow>0?"Glow":"");
            if(materials.TryGetValue(key,out var old))return old;
            var m=new Material(Shader.Find(texture=="Ravine"||glow>0?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit"));
            ColorUtility.TryParseHtmlString("#"+hex,out var color);
            m.SetColor("_BaseColor",color);
            if(texture!=null)m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Path+texture+".png"));
            if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",0.14f);
            if(glow>0)m.SetColor("_BaseColor",(color.linear*glow).gamma);
            AssetDatabase.CreateAsset(m,Path+key+".mat");
            materials.Add(key,m);
            return m;
        }

        // 小尺寸植物与藤蔓共享低面数模板，避免把高精度球体逐个烘焙进场景。
        static Mesh bud,stem;
        static Mesh Profile(bool round)
        {
            var vertices=new List<Vector3>();
            var indices=new List<int>();
            int sides=round?7:10;
            int rows=round?4:3;
            for(int i=0;i<=rows;i++)
            {
                float angle=Mathf.PI*i/rows;
                float radius=round?.5f*Mathf.Sin(angle):i==0||i==rows?0:.5f;
                float y=round?-.5f*Mathf.Cos(angle):i<2?-1:1;
                for(int j=0;j<sides;j++)
                {
                    float a=j*2*Mathf.PI/sides;
                    vertices.Add(V(radius*Mathf.Cos(a),y,radius*Mathf.Sin(a)));
                    if(i==0)continue;
                    int u=i*sides+j,v=i*sides+(j+1)%sides;
                    if(i<rows)indices.AddRange(new[]{u-sides,u,v});
                    if(i>1)indices.AddRange(new[]{u-sides,v,v-sides});
                }
            }
            var mesh=new Mesh{vertices=vertices.ToArray(),triangles=indices.ToArray()};
            mesh.RecalculateNormals();
            return mesh;
        }
        static Transform Shape(PrimitiveType type,Vector3 p,Vector3 scale,Material m)
        {
            var go=GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if(type==PrimitiveType.Sphere && m.name!="070B16")go.GetComponent<MeshFilter>().sharedMesh=bud;
            if(type==PrimitiveType.Cylinder && scale.x<2)go.GetComponent<MeshFilter>().sharedMesh=stem;
            go.transform.position=p;go.transform.localScale=scale;
            var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=m;pieces.Add(r);
            return go.transform;
        }
        static Transform Ball(Vector3 p,Vector3 s,Material m)=>Shape(PrimitiveType.Sphere,p,s,m);
        static Transform Box(Vector3 p,Vector3 s,Material m)=>Shape(PrimitiveType.Cube,p,s,m);
        static void Rod(Vector3 a,Vector3 b,float w,Material m)
        {
            Shape(PrimitiveType.Cylinder,(a+b)/2,new Vector3(w,(b-a).magnitude/2,w),m).up=b-a;
        }
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static float Rand(float a,float b)=>R.Range(a,b);
        static void Gate()
        {
            var pillar=AssetDatabase.LoadAssetAtPath<GameObject>(Path+"Pillar.obj");
            var stone=Mat("D3C49F");var gold=Mat("CB903F");
            foreach(float side in new[]{-1f,1f})
            {
                foreach(var p in new[]{V(1.95f*side,0,3.05f),V(6.7f*side,0,1.7f),V(6.1f*side,0,-3.45f)})
                {
                    float h=p.z>3?1f:p.z>0?.8f:.45f;
                    if(p.z<3)
                    {
                        var top=p+Vector3.up*3.1f*h;
                        for(int k=0;k<8;k++){
                            float a=k*Mathf.PI*.25f;
                            var chip=Box(top+V(.31f*Mathf.Cos(a),.02f,.31f*Mathf.Sin(a)),V(.34f,Rand(.22f,.57f),.29f),k%3==0?Mat("A6A187"):stone);
                            chip.rotation=Quaternion.Euler(Rand(-15,15),-45*k,Rand(-17,17));
                        }
                        Ball(top+Vector3.up*.15f,V(.64f,.21f,.69f),Mat("537B37"));
                        Ball(top+Vector3.up*.35f,V(.17f,.48f,.17f),Mat("38F8EC",3));
                    }
                    var obj=Object.Instantiate(pillar,p,Quaternion.identity);
                    obj.transform.localScale=V(.86f,h,.86f);
                    var renderer=obj.GetComponentInChildren<MeshRenderer>();
                    renderer.sharedMaterial=stone;pieces.Add(renderer);
                    foreach(float y in new[]{.33f,.57f,2.61f,2.84f})
                        Rod(p+Vector3.up*y*h,p+Vector3.up*(y+.07f)*h,y<.4f?1.1f:.84f,gold);
                    for(int j=0;j<42;j++){
                        float u=j/41f;
                        var q=p+V(.45f*Mathf.Cos(u*10),u*2.85f*h,.45f*Mathf.Sin(u*10));
                        Ball(q,V(.15f,.29f,.19f),Mat(j%3==0?"86A22C":"42702C")).rotation=R.rotation;
                    }
                }
            }
            for(int i=0;i<17;i++){
                float a=(i+.5f)*Mathf.PI/17;
                var d=V(Mathf.Cos(a),Mathf.Sin(a),0);
                var p=V(0,3,3.05f)+1.95f*d;
                Box(p,V(.37f,i==8?.96f:Rand(.57f,.7f),.74f),i%3==0?Mat("A6A187"):stone).up=d;
                Box(p-d*.21f-Vector3.forward*.38f,V(.37f,.09f,.05f),gold).up=d;
            }
            var center=V(0,3.75f,2.62f);
            Box(center,V(.5f,.5f,.09f),Mat("61FCEA",3)).rotation=Quaternion.Euler(0,0,45);
            Rod(center,center+Vector3.up*1.25f,.04f,gold);
        }

        static void Grove()
        {
            for(int i=0;i<62;i++){
                float a=i*2*Mathf.PI/62;
                var dir=V(Mathf.Cos(a),0,Mathf.Sin(a));
                var p=dir*7.42f;
                float h=Rand(.5f,1.6f);
                Box(p-Vector3.up*(h*.5f-.08f),V(.77f,h,.87f),Mat(i%3==0?"786F5F":"9A9178")).forward=dir;
                if(Mathf.Abs(p.x)<2&&p.z>0)continue;
                for(int j=0;j<9;j++){
                    var b=p+V(Rand(-.64f,.64f),Rand(0,.18f),Rand(-.6f,.6f));
                    Ball(b,V(Rand(.3f,.75f),Rand(.18f,.45f),.45f),Mat(j%2==0?"39632A":"537B37"));
                    for(int k=0;k<4;k++){
                        var leaf=Box(b+Vector3.up*.23f,V(.09f,Rand(.33f,.72f),.034f),Mat(k==0?"AAC849":k==1?"44865B":"225441"));
                        leaf.rotation=Quaternion.Euler(Rand(-48,48),Rand(0,360),Rand(-50,50));
                    }
                    if(j%3==0){
                        Vector3 tip=b+V(.13f,Rand(.36f,.76f),-.12f);
                        Rod(b,tip,.026f,Mat("368C73"));
                        Ball(tip,V(.12f,.21f,.12f),Mat("38F8EC",3));
                    }
                }
            }
            foreach(int side in new[]{-1,1})
            for(int i=0;i<10;i++){
                float z=Rand(-3.7f,3.7f);
                Vector3 last=V(7f*side,-4,z);
                var bark=Mat(i%3==0?"715032":i%3==1?"4A3427":"342621");
                for(int j=1;j<=26;j++){
                    float t=j/26f;
                    var next=V(side*(7f+.92f*Mathf.Sin(t*4)+.28f*Mathf.Sin(t*8+i)),.22f+1.15f*Mathf.Sin(t*3.14f)-4.2f*Mathf.Pow(1-t,12),z+2*Mathf.Sin(t*4+i));
                    float w=(.69f*(1-t)+.045f)*Mathf.SmoothStep(.02f,1,t*6);
                    Rod(last,next,w,bark);
                    Ball(next,Vector3.one*w,bark);
                    if(j%2==0)Ball(next+Vector3.up*w*.43f,V(.18f,.12f,.65f),Mat("42702C")).rotation=R.rotation;
                    last=next;
                }
            }
        }
        static void Hero()
        {
            var ink=Mat("070B16");var gold=Mat("FFB01E",1.35f);
            var hip=V(-.3f,.9f,-1.3f);var neck=hip+V(.23f,.75f,.02f);
            Ball(neck+V(.07f,.25f,0),Vector3.one*.47f,ink);
            Rod(hip,neck,.3f,ink);
            foreach(int side in new[]{-1,1}){
                var knee=hip+V(.51f*side,-.38f,.1f);
                var foot=hip+V(.7f*side,-.86f,-.24f*side);
                Rod(hip,knee,.16f,ink);Rod(knee,foot,.12f,ink);
                Ball(foot,V(.29f,.12f,.19f),ink);
                var elbow=neck+V(.35f*side,-.31f,0);
                var hand=neck+V(.68f*side,-.18f,.05f);
                Rod(neck,elbow,.115f,ink);Rod(elbow,hand,.095f,ink);
                if(side==1){
                    Rod(hand,hand+V(1.35f,.35f,.1f),.065f,Mat("FFF1B0",3));
                    Rod(hand+V(.2f,-.15f,0),hand+V(.1f,.23f,0),.065f,gold);
                }
            }
            Ball(neck,V(.42f,.21f,.38f),gold);
            Vector3 last=neck;
            for(int j=1;j<=26;j++){
                var p=neck+V(-j*.07f,.12f*Mathf.Sin(j*.33f)+j*.01f,.021f*j);
                Rod(last,p,.15f-j*.004f,gold);last=p;
            }
        }
        static void Floor()
        {
            var v=new List<Vector3>{Vector3.zero};var tri=new List<int>();
            for(int i=0;i<96;i++){
                float a=i*Mathf.PI/48;
                v.Add(V(Mathf.Cos(a),0,Mathf.Sin(a))*7.45f);
                tri.AddRange(new[]{0,(i+1)%96+1,i+1});
            }
            var mesh=new Mesh{vertices=v.ToArray(),uv=v.Select(p=>new Vector2(.5f+p.x/15,.5f+p.z/15)).ToArray(),triangles=tri.ToArray()};
            mesh.RecalculateNormals();
            var go=new GameObject("Floor",typeof(MeshFilter),typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=Mat("FFFFFF",0,"Paving");pieces.Add(renderer);
            Rod(Vector3.down*2,Vector3.down*.04f,14.65f,Mat("393F40"));
        }
        static void Bake()
        {
            foreach(var group in pieces.GroupBy(p=>p.sharedMaterial)){
                var m=new Mesh{indexFormat=IndexFormat.UInt32};
                m.CombineMeshes(group.Select(p=>new CombineInstance{mesh=p.GetComponent<MeshFilter>().sharedMesh,transform=p.localToWorldMatrix}).ToArray());
                // 建筑和树皮按世界位置采样石板中心的风化细节，避免重复的平涂色块。
                if(new[]{"D3C49F","A6A187","786F5F","9A9178","393F40","4A3427","342621","715032"}.Contains(group.Key.name))
                {
                    var uv=m.vertices.Select(v=>new Vector2(.49f+.15f*Mathf.Sin(.82f*v.x+.45f*v.z),.49f+.17f*Mathf.Sin(.9f*v.y+.35f*v.z-.21f*v.x))).ToArray();
                    m.uv=uv;
                    group.Key.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Path+"Paving.png"));
                    group.Key.SetColor("_BaseColor",group.Key.GetColor("_BaseColor").linear*3.4f);
                    EditorUtility.SetDirty(group.Key);
                }
                AssetDatabase.CreateAsset(m,Path+group.Key.name+".asset");
                var go=new GameObject(group.Key.name,typeof(MeshFilter),typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh=m;
                go.GetComponent<MeshRenderer>().sharedMaterial=group.Key;
            }
            foreach(var p in pieces)Object.DestroyImmediate(p.transform.root.gameObject);
            pieces.Clear();
        }
        static void Capture(string name)
        {
            bool previous=ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation=false;
            var rt=RenderTexture.GetTemporary(1600,900,24);
            var old=RenderTexture.active;
            camera.targetTexture=rt;camera.Render();
            RenderTexture.active=rt;
            var t=new Texture2D(1600,900,TextureFormat.RGB24,false);
            t.ReadPixels(new Rect(0,0,1600,900),0,0);t.Apply();
            File.WriteAllBytes("Logs/Sanctuary-"+name+".png",t.EncodeToPNG());
            Object.DestroyImmediate(t);camera.targetTexture=null;RenderTexture.active=old;
            RenderTexture.ReleaseTemporary(rt);
            ShaderUtil.allowAsyncCompilation=previous;
        }
        public static void Probe()
        {
            EditorSceneManager.OpenScene(Scene);
            camera=Camera.main;
            foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if(!r.sharedMaterial || !r.GetComponent<MeshFilter>().sharedMesh)
                    throw new Exception("样板网格或材质缺失："+r.name);
            Object.FindFirstObjectByType<ParticleSystem>().Simulate(7);
            Capture("4");
            Debug.Log("SANCTUARY_RELOAD_OK");
        }

        public static void BuildDusk()
        {
            const string dusk = "Assets/_Game/Scenes/ForestDusk.unity";
            var scene = EditorSceneManager.OpenScene(Scene);
            var sun = GameObject.Find("Sun").GetComponent<Light>();
            sun.color = new Color(.68f,.84f,1f);
            sun.intensity = 1.12f;
            sun.shadowStrength = .72f;
            RenderSettings.ambientLight = new Color(.23f,.36f,.53f);
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.name == "Spirit") light.intensity = 1.7f;

            void Tint(string name, string field, Color tint, string asset)
            {
                var renderer = GameObject.Find(name).GetComponent<MeshRenderer>();
                var material = new Material(renderer.sharedMaterial);
                material.SetColor(field,tint);
                AssetDatabase.CreateAsset(material, Path + asset + ".mat");
                renderer.sharedMaterial = material;
            }
            Tint("Ravine","_BaseColor",new Color(.24f,.46f,.57f),"DuskRavine");
            Tint("Light Shafts","_Beam",new Color(.28f,.49f,.61f),"MoonVeil");
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene,dusk,true)) throw new Exception("暗林保存失败");
            EditorSceneManager.OpenScene(dusk);
            camera = Camera.main;
            Object.FindFirstObjectByType<ParticleSystem>().Simulate(7);
            Capture("Dusk");
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/MvpCombat.unity");
            camera = Camera.main;
            Capture("Combat");
            Debug.Log("DUSK_OK");
        }

        public static void Build()
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            R.InitState(2703);materials.Clear();pieces.Clear();
            bud=Profile(true);stem=Profile(false);
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/GameplayCamera.prefab");
            camera=Object.Instantiate(source).GetComponent<Camera>();
            camera.transform.LookAt(Vector3.zero);
            camera.backgroundColor=new Color(.06f,.12f,.15f);
            camera.clearFlags=CameraClearFlags.SolidColor;
            var data=camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=false;
            Floor();Gate();Grove();Hero();Bake();
            var sun=new GameObject("Sun").AddComponent<Light>();
            sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(46,125,0);
            sun.intensity=.9f;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=Color.gray;
            var renderers=Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            var saved=renderers.Select(r=>r.sharedMaterial).ToArray();
            var gray=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            foreach(var r in renderers)r.sharedMaterial=gray;
            Capture("1");
            for(int i=0;i<renderers.Length;i++)renderers[i].sharedMaterial=saved[i];
            Object.DestroyImmediate(gray);
            var bg=Shape(PrimitiveType.Quad,camera.transform.position+camera.transform.forward*28,V(23,13,1),Mat("FFFFFF",0,"Ravine"));
            bg.rotation=camera.transform.rotation;bg.name="Ravine";
            Capture("2");
            sun.intensity=2.25f;sun.color=new Color(1,.85f,.59f);
            sun.shadows=LightShadows.Soft;sun.shadowStrength=.87f;
            RenderSettings.ambientLight=new Color(.37f,.54f,.69f);
            foreach(int s in new[]{-1,1}){
                var l=new GameObject("Spirit").AddComponent<Light>();
                l.transform.position=V(5*s,1,-2);l.range=5;l.color=Color.cyan;l.intensity=5;
            }
            Capture("3");
            var volume=new GameObject("Air").AddComponent<Volume>();volume.isGlobal=true;
            var profile=ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile,Path+"Atmosphere.asset");
            var bloom=profile.Add<Bloom>();bloom.intensity.Override(.65f);bloom.threshold.Override(.96f);
            var vignette=profile.Add<Vignette>();vignette.intensity.Override(.27f);
            var color=profile.Add<ColorAdjustments>();color.contrast.Override(12);color.saturation.Override(8);
            foreach(var part in profile.components)AssetDatabase.AddObjectToAsset(part,profile);
            EditorUtility.SetDirty(profile);volume.sharedProfile=profile;
            data.renderPostProcessing=true;
            var veil=new Material(Shader.Find("FateRogue/SunVeil"));AssetDatabase.CreateAsset(veil,Path+"Veil.mat");
            var quad=Shape(PrimitiveType.Quad,camera.transform.position+camera.transform.forward*2,V(22,12,1),veil);
            quad.rotation=camera.transform.rotation;quad.name="Light Shafts";
            quad.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
            var dust=new GameObject("Fireflies").AddComponent<ParticleSystem>();
            dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=dust.main;main.startLifetime=7;main.startSpeed=.18f;main.startSize=new ParticleSystem.MinMaxCurve(.012f,.051f);main.prewarm=true;
            var shape=dust.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=V(15,2,10);
            dust.transform.position=Vector3.up;
            var emission=dust.emission;emission.rateOverTime=14;
            var pr=dust.GetComponent<ParticleSystemRenderer>();pr.renderMode=ParticleSystemRenderMode.Mesh;pr.mesh=Resources.GetBuiltinResource<Mesh>("Sphere.fbx");pr.sharedMaterial=Mat("FFDA62",4);
            dust.Simulate(7);
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene,Scene))throw new Exception("场景保存失败");
            Capture("4");
            Debug.Log("SANCTUARY_OK");
        }
    }
}
