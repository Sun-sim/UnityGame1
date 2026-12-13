using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public sealed class TravelerBake
{
    const string Art = "Assets/_Game/Art/Traveler/";
    const string Prefabs = "Assets/_Game/Prefabs/";
    const int N = 32;
    readonly static string[] Colors = {"192A36","090F19","030407","A40720","386578","495459"};
    readonly List<Vector3> vertices = new();
    readonly List<BoneWeight> weights = new();
    readonly List<Transform> bones = new();
    readonly List<int>[] faces = Colors.Select(_ => new List<int>()).ToArray();
    Transform[] rig;

    int Bone(string name)
    {
        var t = rig.Single(x => x.name == name);
        if (!bones.Contains(t)) bones.Add(t);
        return bones.IndexOf(t);
    }

    // 逐圈构造衣片。每圈绑定到关节，圈间三角形随动作变形。
    void Surface(int color, int count, System.Func<int,float,Vector3> point, System.Func<int,string> joint, bool open=false)
    {
        int start = vertices.Count;
        for(int j=0;j<count;j++)
        {
            var weight = new BoneWeight {boneIndex0=Bone(joint(j)), weight0=1};
            for(int i=0;i<N;i++)
            {
                var v=point(j,(float)i/(open?N-1:N));
                vertices.Add(v);
                weights.Add(weight);
                if(j==0 || (open && i==N-1)) continue;
                int a=start+(j-1)*N+i, b=start+(j-1)*N+(i+1)%N;
                faces[color].AddRange(new[]{a,b,a+N,b,b+N,a+N});
            }
        }
    }

    void Rings(int color, string bone, params (float y,float w,float d,float z)[] rings)
    {
        Surface(color,rings.Length,(j,u)=>{
            var r=rings[j];
            float a=u*2*Mathf.PI;
            return new Vector3(r.w*Mathf.Sin(a),r.y,r.z+r.d*Mathf.Cos(a));
        },_=>bone);
    }

    void Rig(GameObject player)
    {
        var drivers=new List<Transform>();
        var targets=new List<Transform>();
        Transform Joint(string name,Transform parent,float x,float y,float z=0)
        {
            var old=rig.Single(t=>t.name==name);
            var joint=new GameObject(name).transform;
            joint.SetParent(parent,false);
            joint.SetPositionAndRotation(new Vector3(x,y,z),old.rotation);
            drivers.Add(old);
            targets.Add(joint);
            return joint;
        }
        var root=new GameObject("TravelerRig").transform;
        root.SetParent(player.transform,false);
        var hips=Joint("hips",root,0,.76f);
        var spine=Joint("spine",hips,0,.93f);
        var chest=Joint("chest",spine,0,1.22f);
        Joint("head",chest,0,1.445f);
        foreach(int sign in new[]{-1,1})
        {
            string side=sign<0?".l":".r";
            var thigh=Joint("upperleg"+side,hips,sign*.098f,.80f);
            var knee=Joint("lowerleg"+side,thigh,sign*.098f,.425f,.014f);
            Joint("foot"+side,knee,sign*.098f,.09f,-.012f);
            var arm=Joint("upperarm"+side,chest,sign*.183f,1.347f);
            var elbow=Joint("lowerarm"+side,arm,sign*.462f,1.347f,-.012f);
            var hand=Joint("hand"+side,elbow,sign*.736f,1.347f);
            if(sign<0) continue;
            var grip=Joint("handslot.r",hand,.797f,1.316f);
            var sword=rig.Single(t=>t.name=="sword_1handed");
            var copy=Object.Instantiate(sword,grip,false);
            copy.name="TravelerSword";
            copy.localScale=Vector3.Scale(copy.localScale,new Vector3(.51f,.86f,.51f));
            sword.gameObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(sword.gameObject);
        }
        rig=targets.ToArray();
        root.gameObject.AddComponent<FateRogue.Player.TravelerPose>().Configure(
            drivers.ToArray(),rig,rig.Single(t=>t.name=="foot.l"),rig.Single(t=>t.name=="foot.r"));
    }

    void Shape()
    {
        Rings(1,"spine",(.703f,0,0,0),(.692f,.218f,.166f,0),(.957f,.134f,.098f,0),(1.22f,.18f,.129f,0),(1.37f,.176f,.10f,0),(1.39f,0,0,0));
        Rings(2,"spine",(.934f,.149f,.113f,0),(.985f,.149f,.11f,0));
        Rings(5,"spine",(.94f,.037f,.014f,.104f),(.98f,.037f,.014f,.104f));
        for(int s=-1;s<=1;s+=2)
        {
            string side=s<0?".l":".r";
            float[] x={.11f,.18f,.256f,.416f,.462f,.528f,.68f,.74f,.804f,.856f};
            float[] radius={.028f,.081f,.073f,.056f,.051f,.061f,.039f,.047f,.049f,.005f};
            Surface(1,x.Length,(j,u)=>{
                float a=u*2*Mathf.PI;
                return new Vector3(s*x[j],1.347f+radius[j]*Mathf.Sin(a),radius[j]*Mathf.Cos(a));
            },j=>(j<4?"upperarm":j<7?"lowerarm":"hand")+side);
            float[] y={0,.009f,.061f,.112f,.174f,.298f,.422f,.53f,.704f,.81f,.86f};
            float[] w={0,.061f,.06f,.054f,.05f,.07f,.061f,.076f,.093f,.09f,0};
            Surface(1,y.Length,(j,u)=>{
                float a=u*2*Mathf.PI;
                return new Vector3(.098f*s+w[j]*Mathf.Sin(a),y[j],j<3?.052f+w[j]*1.97f*Mathf.Cos(a):w[j]*Mathf.Cos(a));
            },j=>(j<3?"foot":j<6?"lowerleg":"upperleg")+side);
        }
        Surface(0,14,(j,u)=>{
            float t=j/13f, f=u*2-1;
            float hem=.396f+.16f*Mathf.PingPong(Mathf.Abs(f)*3.24f,1)+.067f*f+.026f*Mathf.Sin(37*f);
            float fold=Mathf.Cos(f*4*Mathf.PI)*.031f*t;
            return new Vector3(f*(.19f+.217f*t),Mathf.Lerp(1.41f,hem,t),
                -.126f-.315f*t+f*f*(.114f+.016f*t)+fold);
        },j=>j<5?"chest":j<9?"spine":"hips",true);
        Rings(0,"chest",(1.222f,.294f,.169f,0),(1.323f,.274f,.166f,0),(1.382f,.183f,.142f,0),(1.421f,.105f,.095f,0));
        Rings(0,"head",(1.397f,.12f,.113f,0),(1.526f,.143f,.144f,0),(1.628f,.124f,.122f,-.015f),(1.69f,.074f,.115f,-.06f),(1.714f,.039f,.062f,-.123f),(1.708f,.001f,.001f,-.219f));
        Surface(2,2,(j,u)=>{
            float a=u*2*Mathf.PI;
            return new Vector3(j*.111f*Mathf.Sin(a)*(1-.31f*Mathf.Abs(Mathf.Cos(a))),1.543f+j*.132f*Mathf.Cos(a),.162f-j*.048f*Mathf.Abs(Mathf.Cos(a)));
        },_=>"head");
        Surface(4,2,(j,u)=>{
            float a=u*2*Mathf.PI;
            return new Vector3((.11f+j*.012f)*Mathf.Sin(a)*(1-.31f*Mathf.Abs(Mathf.Cos(a))),1.543f+(.131f+j*.012f)*Mathf.Cos(a),.163f-.048f*Mathf.Abs(Mathf.Cos(a))-.026f*j);
        },_=>"head");
        Rings(3,"chest",(1.338f,.104f,.12f,0),(1.377f,.158f,.152f,0),(1.411f,.141f,.148f,0),(1.447f,.154f,.162f,0),(1.468f,.134f,.142f,0),(1.457f,.084f,.081f,0));
        Surface(3,2,(j,u)=>new Vector3((u-.5f)*.088f+.048f*j,j==0?1.435f:1.129f+.09f*Mathf.Abs(u-.5f),-.151f-.115f*j),_=>"chest",true);
    }
    static T Save<T>(T value,string path) where T:Object
    {
        var old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(old==null) { AssetDatabase.CreateAsset(value,path); return value; }
        EditorUtility.CopySerialized(value,old);
        return old;
    }

    [MenuItem("FateRogue/美术/创建旅者战斗试玩副本")]
    public static void CreatePreview()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        if(!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        const string source="Assets/_Game/Scenes/MvpCombat.unity";
        var path=AssetDatabase.GenerateUniqueAssetPath("Assets/_Game/Scenes/TravelerPreview.unity");
        if(!AssetDatabase.CopyAsset(source,path)) throw new System.IO.IOException(path);
        var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path);
        var player=scene.GetRootGameObjects().Single(o=>PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(o)==Prefabs+"Player.prefab");
        var traveler=AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"Traveler.prefab");
        PrefabUtility.ReplacePrefabAssetOfPrefabInstance(player,traveler,new PrefabReplacingSettings(),InteractionMode.AutomatedAction);
        if(!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene)) throw new System.IO.IOException(path);
        Debug.Log("旅者试玩副本已创建 "+path);
    }
    public static void WireCombat()
    {
        var path = Prefabs + "Traveler.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            ConfigureCombat(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void ConfigureCombat(GameObject root)
    {
        if (!root.GetComponent<FateRogue.Core.HitStop>())
            root.AddComponent<FateRogue.Core.HitStop>();
        var combat = new SerializedObject(root.GetComponent<FateRogue.Player.PlayerCombat>());
        var combo = combat.FindProperty("combo");
        combo.arraySize = 3;
        combo.GetArrayElementAtIndex(0).objectReferenceValue = Move("Cut", 16, 1.95f, 108, .065f, .20f, .032f);
        combo.GetArrayElementAtIndex(1).objectReferenceValue = Move("ReturnCut", 18, 2.05f, 128, .08f, .21f, .045f);
        combo.GetArrayElementAtIndex(2).objectReferenceValue = Move("Finisher", 32, 2.35f, 155, .16f, .34f, .082f);
        combat.FindProperty("dashStrike").objectReferenceValue = Move("DashCut", 28, 2.25f, 136, .045f, .25f, .055f);
        combat.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }

    static FateRogue.Data.AttackDefinition Move(string name, float damage, float range, float arc,
        float windup, float recovery, float stop)
    {
        string path = "Assets/_Game/ScriptableObjects/" + name + ".asset";
        var asset = AssetDatabase.LoadAssetAtPath<FateRogue.Data.AttackDefinition>(path);
        if (asset) return asset;
        asset = ScriptableObject.CreateInstance<FateRogue.Data.AttackDefinition>();
        var data = new SerializedObject(asset);
        void Set(string field, float value) => data.FindProperty("<" + field + ">k__BackingField").floatValue = value;
        Set("Damage", damage);
        Set("Range", range);
        Set("Arc", arc);
        Set("Windup", windup);
        Set("Recovery", recovery);
        Set("HitStopSeconds", stop);
        data.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    public static void Build()
    {
        var p=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"Player.prefab"));
        p.name="Traveler";
        var bake=new TravelerBake {rig=p.GetComponentsInChildren<Transform>(true)};
        bake.Rig(p);
        bake.Shape();
        foreach(var r in p.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            r.enabled=false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        var skin=new GameObject("TravelerSkin").AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(p.transform,false);
        var m=AssetDatabase.LoadAssetAtPath<Mesh>(Art+"Traveler.asset");
        if(m==null) m=new Mesh {name="Traveler"};
        m.Clear(false);
        m.subMeshCount=Colors.Length;
        m.SetVertices(bake.vertices);
        for(int i=0;i<Colors.Length;i++) m.SetTriangles(bake.faces[i],i);
        m.boneWeights=bake.weights.ToArray();
        m.bindposes=bake.bones.Select(t=>t.worldToLocalMatrix).ToArray();
        m.RecalculateNormals();
        skin.bones=bake.bones.ToArray();
        if(!AssetDatabase.Contains(m)) AssetDatabase.CreateAsset(m,Art+"Traveler.asset");
        EditorUtility.SetDirty(m);
        skin.sharedMesh=m;
        skin.localBounds=new Bounds(Vector3.up*.75f,Vector3.one*3);
        skin.sharedMaterials=Colors.Select(hex=>{
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=hex};
            ColorUtility.TryParseHtmlString("#"+hex,out var c);
            mat.SetColor("_BaseColor",c);
            mat.SetFloat("_Cull",0);
            mat.SetFloat("_Smoothness",.07f);
            mat.SetFloat("_SpecularHighlights",0);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor",c.linear*(hex=="A40720"?.24f:.32f));
            return Save(mat,Art+hex+".mat");
        }).ToArray();
        AssetDatabase.SaveAssets();
        ConfigureCombat(p);
        PrefabUtility.SaveAsPrefabAsset(p,Prefabs+"Traveler.prefab");
        Object.DestroyImmediate(p);
        Preview();

    }
    public static void Preview()
    {
        var camera=new GameObject().AddComponent<Camera>();
        camera.orthographic=true;
        camera.orthographicSize=1.16f;
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color(.39f,.48f,.53f);
        var light=new GameObject().AddComponent<Light>();
        light.type=LightType.Directional;
        light.intensity=2;
        light.transform.rotation=Quaternion.Euler(40,-35,0);
        var rt=new RenderTexture(1550,490,24);
        camera.targetTexture=rt;
        camera.transform.position=new Vector3(0,1.8f,-5);
        camera.transform.LookAt(Vector3.up*.85f);
        string[] states={"Idle","RunForward","Attack"};
        for(int i=0;i<3;i++)
        {
            var player=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"Traveler.prefab"));
            var anim=player.GetComponentInChildren<Animator>();
            var controller=(UnityEditor.Animations.AnimatorController)anim.runtimeAnimatorController;
            var clip=(AnimationClip)controller.layers[0].stateMachine.states.Single(s=>s.state.name==states[i]).state.motion;
            clip.SampleAnimation(anim.gameObject,clip.length*.24f);
            player.transform.SetPositionAndRotation(Vector3.right*(i-1)*2.23f,Quaternion.Euler(0,new[]{166,-27,221}[i],0));
            player.GetComponentInChildren<FateRogue.Player.TravelerPose>().ApplyPose();
            Debug.Log("Traveler "+states[i]+" renderers "+player.GetComponentsInChildren<Renderer>().Count(r=>r.enabled));
        }
        camera.Render();
        RenderTexture.active=rt;
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
        System.IO.File.WriteAllBytes("Logs/Traveler.png",tex.EncodeToPNG());
    }
}
