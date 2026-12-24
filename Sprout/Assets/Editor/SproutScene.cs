using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Sprout.Editor
{
    public static class SproutScene
    {
        const string ScenePath = "Assets/Sprout.unity";
        static GameObject Child(string name, Transform parent = null)
        {
            var o = new GameObject(name);
            if (parent) o.transform.SetParent(parent, false);
            return o;
        }

        static Material MaterialAsset(string name, string color, bool mask = false)
        {
            string path = $"Assets/Settings/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Sprout/Botanical"));
                AssetDatabase.CreateAsset(mat, path);
            }
            if (name=="Foliage")
            {
                mat.shader = Shader.Find("Sprout/Vine");
                mat.SetTexture("_Leaf", SurfaceMap("LeafSet004_1K-PNG_Color.png",false));
                mat.SetTexture("_Opacity", SurfaceMap("LeafSet004_1K-PNG_Opacity.png",true));
                mat.SetTexture("_Relief", SurfaceMap("LeafSet004_1K-PNG_NormalGL.png",true));
            }
            else
            {
                ColorUtility.TryParseHtmlString(color, out var tint);
                mat.color = tint;
                if (name=="Maple" || name=="Cabinet" || name=="Oak")
                {
                    mat.SetTexture("_Veneer",SurfaceMap("Oak.jpg",false));
                    mat.SetFloat("_Wood",1);
                }
            }
            if (mask) { mat.SetFloat("_Mask", 0); mat.renderQueue = 1900; }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D SurfaceMap(string filename, bool linear)
        {
            string path = "Assets/Surfaces/" + filename;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = !linear;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void Daylight()
        {
            var light = Child("Window light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1,.965f,.92f);
            light.intensity = 1.08f;
            light.transform.rotation = Quaternion.LookRotation(new Vector3(.52f,-1,.39f));
            light.shadows = LightShadows.Soft;
            light.shadowBias = .18f;
            light.shadowNormalBias = .24f;
            light.shadowNearPlane = .02f;
            RenderSettings.sun = light;
        }

        public static void UpdateMaterials()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            MaterialAsset("Foliage","#FFFFFF");
            MaterialAsset("Maple","#FFF9F3");
            MaterialAsset("Oak","#9D8772");
            MaterialAsset("Cabinet","#887562");
            if (!GameObject.Find("Window light")) Daylight();
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            RenderProof.Run();
        }

        static GameObject SurfacePrefab(bool plane, Material depth)
        {
            var obj = Child(plane ? "RoomPlane" : "RoomMesh");
            obj.layer = SurfacePath.Layer;
            obj.AddComponent<MeshFilter>();
            obj.AddComponent<MeshCollider>();
            obj.AddComponent<MeshRenderer>().sharedMaterial = depth;
            if (plane)
            {
                obj.AddComponent<ARPlane>();
                obj.AddComponent<ARPlaneMeshVisualizer>();
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(obj, $"Assets/Settings/{obj.name}.prefab");
            Object.DestroyImmediate(obj);
            return prefab;
        }

        static void Block(Transform parent, string name, Vector3 p, Vector3 scale, Material mat)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
            o.transform.SetParent(parent, false);
            o.transform.localPosition = p;
            o.transform.localScale = scale;
            o.name = name;
            o.layer = SurfacePath.Layer;
            o.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static void Desktop(SproutApp app)
        {
            app.desktop = Child("Desktop lab");
            Transform t = app.desktop.transform;
            var top = MaterialAsset("Maple", "#FFF9F3");
            var leg = MaterialAsset("Oak", "#9D8772");
            Block(t, "35 mm tabletop", new Vector3(0,.7425f,0), new Vector3(1.1f,.035f,.66f), top);
            foreach (int x in new[] {-1,1}) foreach (int z in new[] {-1,1})
                Block(t,"Leg",new Vector3(.46f*x,.36f,.25f*z),new Vector3(.05f,.73f,.05f),leg);
            Block(t,"Floor",new Vector3(0,-.025f,0),new Vector3(8,.05f,8),MaterialAsset("Floor","#263E3B"));
            Block(t,"Wall",new Vector3(0,1.5f,.84f),new Vector3(8,3,.04f),MaterialAsset("Wall","#405C51"));
            Block(t,"Cabinet",new Vector3(-.83f,.46f,.28f),new Vector3(.36f,.92f,.68f),MaterialAsset("Cabinet","#887562"));
            var cam = Child("Desktop Camera",t).AddComponent<Camera>();
            cam.transform.position = new Vector3(.45f,1.25f,-1.01f);
            cam.transform.LookAt(new Vector3(-.06f,.72f,-.035f));
            cam.fieldOfView = 43;
            cam.nearClipPlane = .025f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.04f,.09f,.08f);
            cam.tag = "MainCamera";
            cam.gameObject.AddComponent<AudioListener>();
            app.previewCamera = cam;
        }

        static void Headset(SproutApp app)
        {
            var depth = MaterialAsset("RoomDepth","#FFFFFF",true);
            app.headset = Child("Quest");
            app.headset.SetActive(false);
            var t = app.headset.transform;
            app.session = Child("AR Session",t).AddComponent<ARSession>();
            var rig = Child("XR Origin",t);
            var origin = rig.AddComponent<XROrigin>();
            app.trackingSpace = Child("Tracking Space",rig.transform).transform;
            var eye = Child("Center Eye",app.trackingSpace);
            eye.tag = "MainCamera";
            var cam = eye.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.allowHDR = false;
            cam.nearClipPlane = .025f;
            cam.farClipPlane = 40;
            eye.AddComponent<AudioListener>();
            eye.AddComponent<ARCameraManager>();
            var pose = eye.AddComponent<TrackedPoseDriver>();
            pose.ignoreTrackingState = true;
            pose.positionInput = new InputActionProperty(new InputAction("Position",InputActionType.Value,
                "<XRHMD>/centerEyePosition", expectedControlType:"Vector3"));
            pose.rotationInput = new InputActionProperty(new InputAction("Rotation",InputActionType.Value,
                "<XRHMD>/centerEyeRotation", expectedControlType:"Quaternion"));
            origin.Origin = rig;
            origin.Camera = cam;
            origin.CameraFloorOffsetObject = app.trackingSpace.gameObject;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            app.meshes = Child("Scanned surfaces",rig.transform).AddComponent<ARMeshManager>();
            app.meshes.enabled = false;
            app.meshes.normals = false;
            app.meshes.meshPrefab = SurfacePrefab(false,depth).GetComponent<MeshFilter>();
            app.planes = rig.AddComponent<ARPlaneManager>();
            app.planes.enabled = false;
            app.planes.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
            app.planes.planePrefab = SurfacePrefab(true,depth);
            var label = Child("First plant guide",eye.transform);
            label.transform.localPosition = new Vector3(0,-.15f,.85f);
            app.status = label.AddComponent<TextMesh>();
            app.status.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = app.status.font.material;
            app.status.anchor = TextAnchor.MiddleCenter;
            app.status.fontSize = 48;
            app.status.characterSize = .0034f;
            app.status.color = new Color(.87f,1,.61f);
        }

        public static void Create()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var app = Child("Sprout").AddComponent<SproutApp>();
            app.plantMaterial = MaterialAsset("Foliage","#FFFFFF");
            Daylight();
            Desktop(app);
            Headset(app);
            if (!EditorSceneManager.SaveScene(scene,ScenePath)) throw new System.Exception("Cannot save Sprout scene");
            EditorBuildSettings.scenes = new[] {new EditorBuildSettingsScene(ScenePath,true)};
            EditorBuildSettings.RemoveConfigObject("com.unity.input.settings.actions");
            AssetDatabase.SaveAssets();
            Debug.Log("Sprout: scene created.");
        }

        public static void FirstBuild()
        {
            Create();
            QuestBuild.Build();
        }
    }
}
