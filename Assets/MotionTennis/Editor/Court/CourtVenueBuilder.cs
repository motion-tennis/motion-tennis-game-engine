using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MotionTennis.Presentation.Editor
{
    public static class CourtVenueBuilder
    {
        public const string ArtRoot = "Assets/MotionTennis/Art/Court";
        public const string PrefabPath = "Assets/MotionTennis/Prefabs/Court/Court.prefab";
        public const string ScenePath = "Assets/MotionTennis/Scenes/CourtArtPreview.unity";
        public const string SettingsPath = ArtRoot + "/CourtArtSettings.asset";
        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private static CourtArtSettings settings;

        [MenuItem("Motion Tennis/Court/Create Modular Venue")]
        public static void Build()
        {
            if (File.Exists(PrefabPath))
            {
                Debug.Log("The court already exists. Its source settings, mesh assets and OBJ exports are editable; existing art was preserved.");
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Create court art outside Play mode.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var path in new[] { ArtRoot, ArtRoot + "/Meshes", ArtRoot + "/Textures", ArtRoot + "/Exports",
                "Assets/MotionTennis/Materials/Court", "Assets/MotionTennis/Prefabs/Court/Modules", "Assets/MotionTennis/Prototype/CourtReview" })
                Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
            settings = AssetDatabase.LoadAssetAtPath<CourtArtSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<CourtArtSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            settings.ValidateDimensions();
            CreateMaterials();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var court = new GameObject("Court / Visual Geometry Only");
            var surfaceGroup = Group(court.transform, "01 Playing Surface");
            BuildPlayingSurface(surfaceGroup);
            BuildNet(Group(court.transform, "02 Net Assembly"));
            BuildAnchors(Group(court.transform, "03 Placement Anchors"), court.AddComponent<CourtAnchors>());
            BuildVenue(Group(court.transform, "04 Modular Venue"));
            long triangleCount = CourtAssetExporter.VisibleMeshes(court, 0).Sum(m => m.sharedMesh.triangles.Length / 3L);
            if (triangleCount > settings.TriangleBudget) throw new InvalidOperationException("Venue exceeds its proposed art triangle budget.");
            var prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(court, PrefabPath, InteractionMode.AutomatedAction);
            CourtAssetExporter.Export(prefab, settings, materials.Values.ToArray());
            BuildReviewScene(court);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Modular court created: {triangleCount} LOD0 triangles. Open {ScenePath}; keys 1/2/3 select the two rear views and overhead review.");
        }

        private static void CreateMaterials()
        {
            materials.Clear();
            Material("CourtTeal", "388F91"); Material("Runoff", "286E73");
            Material("WarmLines", "FFFEFA"); Material("InkMetal", "263F47");
            Material("WarmWood", "B58C65"); Material("Grass", "91AE8D");
            Material("Leaves", "6C987A"); Material("LeavesLight", "8BB18B");
            var grid = Material("NetGrid", "263F47");
            var texture = new Texture2D(1024, 1024, TextureFormat.RGBA32, true);
            var pixels = new Color32[1024 * 1024];
            for (int y = 0; y < 1024; y++) for (int x = 0; x < 1024; x++)
                pixels[y * 1024 + x] = new Color32(255, 255, 255, (byte)(x % 16 < 2 || y % 128 < 12 ? 255 : 0));
            texture.SetPixels32(pixels); texture.Apply();
            string texturePath = ArtRoot + "/Textures/NetGrid_1024.png";
            File.WriteAllBytes(texturePath, texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.alphaSource = TextureImporterAlphaSource.FromInput; importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true; importer.mipMapsPreserveCoverage = true; importer.alphaTestReferenceValue = .5f;
            importer.wrapMode = TextureWrapMode.Repeat; importer.anisoLevel = 2;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            grid.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            grid.SetFloat("_AlphaClip", 1); grid.SetFloat("_Cutoff", .5f); grid.SetFloat("_Cull", 0);
            grid.EnableKeyword("_ALPHATEST_ON"); grid.SetOverrideTag("RenderType", "TransparentCutout");
            grid.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(grid);
        }

        private static Material Material(string name, string hex)
        {
            if (materials.TryGetValue(name, out var existing)) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("The installed URP Lit shader is required.");
            var material = new Material(shader) { name = name, enableInstancing = true };
            material.SetColor("_BaseColor", MotionTennisTheme.Hex(hex));
            material.SetFloat("_Smoothness", .08f); material.SetFloat("_Metallic", 0);
            material.SetFloat("_SpecularHighlights", 0);
            AssetDatabase.CreateAsset(material, "Assets/MotionTennis/Materials/Court/" + name + ".mat");
            materials.Add(name, material);
            return material;
        }

        private static void BuildPlayingSurface(Transform parent)
        {
            float x = settings.DoublesWidth / 2, z = settings.CourtLength / 2, s = settings.SinglesWidth / 2;
            float w = settings.LineWidth, b = settings.BaselineWidth, d = settings.ServiceDistance;
            var paint = new List<Rect>
            {
                Rect.MinMaxRect(-x,-z,-x+w,z), Rect.MinMaxRect(x-w,-z,x,z),
                Rect.MinMaxRect(-x,-z,x,-z+b), Rect.MinMaxRect(-x,z-b,x,z),
                Rect.MinMaxRect(-s-w/2,-z,-s+w/2,z), Rect.MinMaxRect(s-w/2,-z,s+w/2,z),
                Rect.MinMaxRect(-s,-d-w/2,s,-d+w/2), Rect.MinMaxRect(-s,d-w/2,s,d+w/2),
                Rect.MinMaxRect(-w/2,-d,w/2,d),
                Rect.MinMaxRect(-w/2,-z,w/2,-z+settings.CenterMarkLength),
                Rect.MinMaxRect(-w/2,z-settings.CenterMarkLength,w/2,z)
            };
            var xs = new SortedSet<float> { -x, x };
            var zs = new SortedSet<float> { -z, z };
            foreach (var line in paint) { xs.Add(line.xMin); xs.Add(line.xMax); zs.Add(line.yMin); zs.Add(line.yMax); }
            var a = xs.ToArray(); var c = zs.ToArray();
            var surface = new MeshComposer(); var markings = new MeshComposer();
            for (int i = 0; i < a.Length - 1; i++) for (int j = 0; j < c.Length - 1; j++)
            {
                var sample = new Vector2((a[i] + a[i + 1]) / 2, (c[j] + c[j + 1]) / 2);
                var mesh = paint.Any(rect => rect.Contains(sample)) ? markings : surface;
                mesh.Floor(a[i], c[j], a[i + 1], c[j + 1]);
            }
            Node(parent, "Court Surface / Paint Cutouts", Save(surface, "CourtSurface"), materials["CourtTeal"]);
            Node(parent, "Court Markings / Inset Coplanar", Save(markings, "CourtMarkings"), materials["WarmLines"]);
            var runoff = new MeshComposer(); float rx = settings.RunoffWidth / 2, rz = settings.RunoffLength / 2;
            runoff.Floor(-rx,-rz,-x,rz); runoff.Floor(x,-rz,rx,rz);
            runoff.Floor(-x,-rz,x,-z); runoff.Floor(-x,z,x,rz);
            Node(parent, "Runoff / Court Opening", Save(runoff, "Runoff"), materials["Runoff"]);
            var grass = new MeshComposer(); grass.Floor(-18.5f,-24,18.5f,24,-.045f);
            Node(parent, "Ground Surround", Save(grass, "GroundSurround"), materials["Grass"]);
        }

        private static void BuildNet(Transform parent)
        {
            var cloth = new MeshComposer(); var tape = new MeshComposer();
            float width = settings.NetSpan;
            float Top(float x) => settings.NetCenterHeight + (settings.NetPostHeight - settings.NetCenterHeight) * Mathf.Pow(2 * x / width, 2);
            for (int i = 0; i < 64; i++)
            {
                float a = -width / 2 + width * i / 64, b = -width / 2 + width * (i + 1) / 64;
                float topA = Top(a), topB = Top(b);
                cloth.Quad(new Vector3(a,.035f,0), new Vector3(a,topA-settings.NetTapeHeight,0),
                    new Vector3(b,topB-settings.NetTapeHeight,0), new Vector3(b,.035f,0), 0,
                    new Vector2((float)i/64,0), new Vector2((float)i/64,topA-settings.NetTapeHeight),
                    new Vector2((float)(i+1)/64,topB-settings.NetTapeHeight), new Vector2((float)(i+1)/64,0));
                var from = new Vector3(a, topA - settings.NetTapeHeight / 2, 0);
                var to = new Vector3(b, topB - settings.NetTapeHeight / 2, 0);
                tape.Box((from+to)/2, new Vector3((to-from).magnitude,settings.NetTapeHeight,.035f),
                    0, Quaternion.FromToRotation(Vector3.right,to-from));
            }
            var net = Node(parent, "Net Mesh / Two Sided Alpha Clip", Save(cloth, "NetCloth"), materials["NetGrid"]);
            net.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            net.GetComponent<MeshRenderer>().receiveShadows = false;
            Node(parent, "Net Top Tape / Sagging", Save(tape, "NetTopTape"), materials["WarmLines"]);
            var strap = new MeshComposer(); strap.Box(new Vector3(0,settings.NetCenterHeight/2,0),new Vector3(.035f,settings.NetCenterHeight,.045f));
            Node(parent, "Center Strap", Save(strap, "CenterStrap"), materials["WarmLines"]);
            var post = new MeshComposer(); post.Cylinder(Vector3.up*.05f,Vector3.up*(settings.NetPostHeight-.05f),.065f,12);
            post.Ellipsoid(Vector3.up*(settings.NetPostHeight-.065f),Vector3.one*.065f,4,12);
            post.Box(new Vector3(0,.035f,0),new Vector3(.21f,.07f,.21f));
            var mesh = Save(post,"NetPost");
            foreach (int sign in new[] {-1,1}) Node(parent,sign < 0 ? "Net Post Left" : "Net Post Right",mesh,materials["InkMetal"]).transform.localPosition = new Vector3(sign*width/2,0,0);
        }

        private static void BuildAnchors(Transform parent, CourtAnchors anchors)
        {
            anchors.ArtSettings = settings;
            anchors.NearBaseline = Anchor(parent,"Near Baseline Center",new Vector3(0,0,-settings.CourtLength/2));
            anchors.FarBaseline = Anchor(parent,"Far Baseline Center",new Vector3(0,0,settings.CourtLength/2));
            anchors.NetCenter = Anchor(parent,"Net Center / Top Tape",new Vector3(0,settings.NetCenterHeight,0));
            anchors.NearCamera = Anchor(parent,"Near Rear Camera Reference",new Vector3(0,9,-26));
            anchors.FarCamera = Anchor(parent,"Far Rear Camera Reference",new Vector3(0,9,26));
            anchors.SinglesCorners = Corners(parent,"Singles",settings.SinglesWidth);
            anchors.DoublesCorners = Corners(parent,"Doubles",settings.DoublesWidth);
        }

        private static Transform[] Corners(Transform parent, string prefix, float width)
        {
            return new[] { Anchor(parent,prefix+" Near Left",new Vector3(-width/2,0,-settings.CourtLength/2)),
                Anchor(parent,prefix+" Near Right",new Vector3(width/2,0,-settings.CourtLength/2)),
                Anchor(parent,prefix+" Far Left",new Vector3(-width/2,0,settings.CourtLength/2)),
                Anchor(parent,prefix+" Far Right",new Vector3(width/2,0,settings.CourtLength/2)) };
        }

        private static void BuildVenue(Transform parent)
        {
            var fence = Module("FenceSegment", Fence(false), Fence(true), new[] { materials["InkMetal"], materials["NetGrid"] });
            var bench = Module("Bench", Bench(false), Bench(true), new[] { materials["WarmWood"], materials["InkMetal"] });
            var lamp = Module("LightPole", Lamp(false), Lamp(true), new[] { materials["InkMetal"], materials["WarmLines"] });
            var tree = Module("Tree", Tree(false), Tree(true), new[] { materials["WarmWood"], materials["Leaves"], materials["LeavesLight"] });
            var fences = Group(parent,"Fence Segments / Open Rear Sightlines");
            var benches = Group(parent,"Benches"); var lamps = Group(parent,"Light Poles"); var trees = Group(parent,"Distant Trees");
            foreach (int sign in new[] {-1,1})
            {
                for (int z = -16; z <= 16; z += 4) Instance(fence,fences,new Vector3(sign*11.3f,0,z),90);
                foreach (int x in new[] {-1,1}) Instance(fence,fences,new Vector3(x*9.2f,0,sign*20.7f),0);
                foreach (int z in new[] {-8,8}) Instance(bench,benches,new Vector3(sign*9.2f,0,z),sign*90);
                foreach (float z in new[] {-13.5f,13.5f}) Instance(lamp,lamps,new Vector3(sign*12.7f,0,z),sign*90);
                foreach (float z in new[] {-18f,-7f,7f,18f}) Instance(tree,trees,new Vector3(sign*15.5f,0,z),0);
            }
        }

        private static MeshComposer Fence(bool low)
        {
            var m = new MeshComposer(2);
            m.Cylinder(new Vector3(-2,0,0),new Vector3(-2,1.6f,0),.04f,low?4:8);
            m.Cylinder(new Vector3(2,0,0),new Vector3(2,1.6f,0),.04f,low?4:8);
            m.Box(new Vector3(0,1.55f,0),new Vector3(4,.045f,.045f));
            if (!low)
            {
                m.Box(new Vector3(0,.18f,0),new Vector3(4,.035f,.035f));
                m.Quad(new Vector3(-2,.2f,0),new Vector3(-2,1.53f,0),new Vector3(2,1.53f,0),new Vector3(2,.2f,0),1,
                    Vector2.zero,new Vector2(0,1.33f),new Vector2(4/12.8f,1.33f),new Vector2(4/12.8f,0));
            }
            return m;
        }

        private static MeshComposer Bench(bool low)
        {
            var m = new MeshComposer(2);
            if (low) { m.Box(new Vector3(0,.46f,0),new Vector3(1.8f,.12f,.5f)); m.Box(new Vector3(0,.8f,.23f),new Vector3(1.8f,.42f,.08f)); }
            else for (int i = 0; i < 4; i++)
            {
                m.Box(new Vector3(0,.46f,-.21f+i*.14f),new Vector3(1.9f,.08f,.105f));
                if (i < 3) m.Box(new Vector3(0,.65f+i*.14f,.25f),new Vector3(1.9f,.105f,.07f));
            }
            foreach (float x in new[] {-.66f,.66f})
            {
                m.Box(new Vector3(x,.23f,0),new Vector3(.09f,.46f,.5f),1);
                if (!low) m.Box(new Vector3(x,.7f,.28f),new Vector3(.07f,.6f,.07f),1);
            }
            return m;
        }

        private static MeshComposer Lamp(bool low)
        {
            var m = new MeshComposer(2);
            m.Cylinder(Vector3.zero,Vector3.up*4.8f,.075f,low?4:10);
            m.Box(new Vector3(0,.09f,0),new Vector3(.32f,.18f,.32f));
            m.Box(new Vector3(0,4.75f,-.3f),new Vector3(.1f,.1f,.6f));
            m.Box(new Vector3(0,4.72f,-.63f),new Vector3(.55f,.15f,.4f));
            m.Box(new Vector3(0,4.637f,-.63f),new Vector3(.46f,.015f,.31f),1);
            if (!low) m.Box(new Vector3(0,4.8f,-.65f),new Vector3(.65f,.06f,.52f));
            return m;
        }

        private static MeshComposer Tree(bool low)
        {
            var m = new MeshComposer(3);
            m.Cylinder(Vector3.zero,Vector3.up*2.6f,.15f,low?5:9);
            m.Ellipsoid(new Vector3(0,3.2f,0),new Vector3(1.4f,1.85f,1.3f),low?3:6,low?6:10,1);
            if (!low) m.Ellipsoid(new Vector3(-.45f,3.65f,-.1f),new Vector3(.9f,1.1f,1),4,8,2);
            return m;
        }

        private static GameObject Module(string name, MeshComposer high, MeshComposer low, Material[] palette)
        {
            var go = new GameObject(name);
            var near = Node(go.transform,"LOD0",Save(high,name+"_LOD0"),palette);
            var far = Node(go.transform,"LOD1",Save(low,name+"_LOD1"),palette);
            foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
                if (name == "FenceSegment") renderer.shadowCastingMode = ShadowCastingMode.Off;
            var group = go.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(name == "FenceSegment" ? .3f : .055f,new[] { near.GetComponent<Renderer>() }), new LOD(.008f,new[] { far.GetComponent<Renderer>() }) });
            group.RecalculateBounds();
            string path = "Assets/MotionTennis/Prefabs/Court/Modules/"+name+".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go,path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static void Instance(GameObject prefab, Transform parent, Vector3 position, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
            go.name = prefab.name+" "+parent.childCount.ToString("00");
            go.transform.localPosition = position; go.transform.localRotation = Quaternion.Euler(0,yaw,0);
        }

        private static void BuildReviewScene(GameObject court)
        {
            RenderSettings.skybox = null; RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = MotionTennisTheme.Hex("C4D6DC");
            RenderSettings.ambientEquatorColor = MotionTennisTheme.Hex("B4C5B4");
            RenderSettings.ambientGroundColor = MotionTennisTheme.Hex("687F75");
            var sun = new GameObject("Soft Daylight").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.2f; sun.color = MotionTennisTheme.Hex("FFF0DA");
            sun.transform.rotation = Quaternion.Euler(65,-25,0); sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            var root = new GameObject("Court Art Review / Keys 1 2 3");
            var cameras = new[] { ReviewCamera(root.transform,"Team A Rear Review",new Vector3(0,9,-26),new Vector3(0,0,-2)),
                ReviewCamera(root.transform,"Team B Rear Review",new Vector3(0,9,26),new Vector3(0,0,2)),
                ReviewCamera(root.transform,"Overhead Layout Review",new Vector3(0,45,0),Vector3.zero) };
            cameras[0].gameObject.tag = "MainCamera";
            cameras[0].gameObject.AddComponent<AudioListener>();
            cameras[2].transform.rotation = Quaternion.Euler(90,0,0);
            cameras[2].orthographic = true; cameras[2].orthographicSize = 25;
            cameras[1].enabled = cameras[2].enabled = false;
            root.AddComponent<CourtReviewViews>().Views = cameras;
            BuildReviewProxies(new GameObject("Review Proxies / Not Part of Court Asset").transform);
            Selection.activeGameObject = court;
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.Frame(new Bounds(Vector3.zero,new Vector3(28,6,44)),false);
        }

        private static Camera ReviewCamera(Transform parent, string name, Vector3 position, Vector3 target)
        {
            var camera = new GameObject(name).AddComponent<Camera>();
            camera.transform.SetParent(parent,false); camera.transform.position = position; camera.transform.LookAt(target);
            camera.fieldOfView = 29; camera.nearClipPlane = .1f; camera.farClipPlane = 100;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = MotionTennisTheme.Hex("D8E3D6");
            camera.allowHDR = false; camera.allowMSAA = true;
            return camera;
        }

        private static void BuildReviewProxies(Transform parent)
        {
            var teamA = Material("ReviewTeamA","37AAA5"); var teamB = Material("ReviewTeamB","EE9C82");
            var skin = Material("ReviewSkin","B98060"); var ball = Material("ReviewBall","E0EF58");
            var frame = MockMatchProvider.CreateFixture(MockFixture.Rally);
            var player = new MeshComposer(4);
            player.Cylinder(new Vector3(-.12f,.12f,0),new Vector3(-.12f,.84f,0),.09f,8,1);
            player.Cylinder(new Vector3(.12f,.12f,0),new Vector3(.12f,.84f,0),.09f,8,1);
            player.Box(new Vector3(-.12f,.09f,.06f),new Vector3(.18f,.15f,.32f),3);
            player.Box(new Vector3(.12f,.09f,.06f),new Vector3(.18f,.15f,.32f),3);
            player.Ellipsoid(new Vector3(0,1.16f,0),new Vector3(.27f,.4f,.2f),6,12);
            player.Ellipsoid(new Vector3(0,1.72f,0),new Vector3(.19f,.23f,.19f),6,10,2);
            player.Cylinder(new Vector3(-.25f,1.4f,0),new Vector3(-.39f,.97f,.06f),.075f,8,2);
            player.Cylinder(new Vector3(.25f,1.4f,0),new Vector3(.4f,1.02f,.14f),.075f,8,2);
            player.Racket(new Vector3(.4f,1.02f,.16f),3);
            var mesh = player.Build("ReviewPlayerProxy");
            AssetDatabase.CreateAsset(mesh,"Assets/MotionTennis/Prototype/CourtReview/ReviewPlayerProxy.asset");
            foreach (var avatar in frame.Snapshot.Avatars)
            {
                bool isA = (int)avatar.Slot <= 2;
                var go = Node(parent,avatar.Slot+" / Readability Proxy",mesh,isA?teamA:teamB,materials["InkMetal"],skin,materials["WarmLines"]);
                go.transform.position = CourtSpace.ToUnity(avatar.PositionM);
                go.transform.rotation = Quaternion.LookRotation(isA?Vector3.forward:Vector3.back);
            }
            var sphere = new MeshComposer(); sphere.Ellipsoid(Vector3.zero,Vector3.one*.08f,8,12);
            var ballMesh = sphere.Build("ReviewBallVisualProxy_Radius008");
            AssetDatabase.CreateAsset(ballMesh,"Assets/MotionTennis/Prototype/CourtReview/ReviewBallVisualProxy.asset");
            Node(parent,"Ball / Enlarged Visual Readability Proxy",ballMesh,ball).transform.position = CourtSpace.ToUnity(frame.Snapshot.Ball.PositionM);
        }

        internal static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name); go.transform.SetParent(parent,false); return go.transform;
        }

        private static Transform Anchor(Transform parent, string name, Vector3 position)
        { var anchor = Group(parent,name); anchor.localPosition = position; return anchor; }

        private static Mesh Save(MeshComposer source, string name)
        {
            var mesh = source.Build(name); AssetDatabase.CreateAsset(mesh,ArtRoot+"/Meshes/"+name+".asset"); return mesh;
        }

        private static GameObject Node(Transform parent, string name, Mesh mesh, params Material[] palette)
        {
            var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false); go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = palette;
            return go;
        }
    }
}
