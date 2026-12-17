using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace MotionTennis.Presentation.Editor
{
    public static class CourtAssetExporter
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public static IEnumerable<MeshFilter> VisibleMeshes(GameObject root, int level)
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var lod = filter.GetComponentInParent<LODGroup>(true);
                if (lod != null)
                {
                    var levels = lod.GetLODs();
                    var renderer = filter.GetComponent<Renderer>();
                    if (!levels[Mathf.Min(level,levels.Length-1)].renderers.Contains(renderer)) continue;
                }
                yield return filter;
            }
        }

        [MenuItem("Motion Tennis/Court/Export Saved Venue")]
        public static void ExportSavedVenue()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CourtVenueBuilder.PrefabPath);
            var settings = AssetDatabase.LoadAssetAtPath<CourtArtSettings>(CourtVenueBuilder.SettingsPath);
            if (prefab == null || settings == null) throw new InvalidOperationException("Create the court before exporting it.");
            var palette = VisibleMeshes(prefab,0).SelectMany(f=>f.GetComponent<Renderer>().sharedMaterials).Distinct().ToArray();
            Export(prefab,settings,palette);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("Saved venue exported with explicit LOD selection; see venue-manifest.json for the measured mesh statistics.");
        }

        public static void Export(GameObject prefab, CourtArtSettings settings, Material[] materials)
        {
            string root = CourtVenueBuilder.ArtRoot, destination = root + "/Exports";
            WriteMtl(destination + "/SharedVenue.mtl",materials);
            var high = VisibleMeshes(prefab,0).ToArray(); var low = VisibleMeshes(prefab,1).ToArray();
            WriteObj(destination + "/Venue_LOD0.obj",high,prefab.transform);
            WriteObj(destination + "/Venue_LOD1.obj",low,prefab.transform);
            var unique = prefab.GetComponentsInChildren<MeshFilter>(true).GroupBy(m=>m.sharedMesh).Select(g=>g.First()).ToArray();
            foreach (var filter in unique) WriteObj(destination+"/"+filter.sharedMesh.name+".obj",new[] { filter },filter.transform);
            string probe = destination + "/AxisProbe.obj";
            File.WriteAllText(probe,"# Right-handed, Y-up, metre OBJ. Unity asset +X is exported as -X.\no AxisProbe\nv 0 0 0\nv -1 0 0\nv 0 2 0\nv 0 0 3\nf 1 3 2\nf 1 2 4\nf 1 4 3\nf 2 3 4\n");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string file in Directory.GetFiles(destination,"*.obj"))
            {
                string path = file.Replace('\\','/');
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;
                importer.globalScale = 1;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
            var import = VerifyAxisProbe(probe);
            var manifest = new VenueManifest
            {
                status = "proposed_visual_art_only",
                units = "1 Unity unit = 1 metre; OBJ values are metres",
                nativeFrame = "Unity LH: X right, Y up, +Z toward far baseline. Origin is court center; all root scales are one.",
                canonicalToUnity = "Canonical RH metres (x,y,z) -> Unity (x,y,-z); quaternion (x,y,z,w) -> (-x,-y,z,w).",
                objFrame = "Right-handed Y-up asset frame. Export mirrors native X, transforms normals and reverses triangle winding. This is an asset frame, not the canonical match frame.",
                objImport = import,
                colliders = prefab.GetComponentsInChildren<Collider>(true).Length,
                rigidbodies = prefab.GetComponentsInChildren<Rigidbody>(true).Length,
                rootPosition = prefab.transform.localPosition, rootScale = prefab.transform.localScale,
                highTriangles = high.Sum(m=>m.sharedMesh.triangles.Length/3),
                distantTriangles = low.Sum(m=>m.sharedMesh.triangles.Length/3), triangleBudget = settings.TriangleBudget,
                modules = prefab.GetComponentsInChildren<LODGroup>().Length,
                settings = new ArtDimensions(settings),
                meshes = unique.Select(m=>new MeshEntry { path=AssetDatabase.GetAssetPath(m.sharedMesh),
                    name=m.sharedMesh.name,vertices=m.sharedMesh.vertexCount,triangles=m.sharedMesh.triangles.Length/3,
                    submeshes=m.sharedMesh.subMeshCount }).ToArray(),
                materials = materials.Select(m=>new MaterialEntry { name=m.name,path=AssetDatabase.GetAssetPath(m),
                    shader=m.shader.name,color=m.GetColor("_BaseColor") }).ToArray(),
                textures = new[] { "Textures/NetGrid_1024.png / 1024x1024 RGBA / alpha cutout / mipmaps / no other venue textures" },
                exports = new[] { "Exports/Venue_LOD0.obj", "Exports/Venue_LOD1.obj", "Exports/SharedVenue.mtl", "Exports/<mesh name>.obj", "Exports/AxisProbe.obj" },
                limits = "Native prefab uses URP materials. OBJ/MTL transfers geometry, UVs and approximate diffuse/cutout appearance, not Unity LODGroups or URP shader settings. Reapply the included URP palette after external edits. Review player/ball proxies are excluded from venue, exports and budget. No authoritative collision/rules configuration was created."
            };
            File.WriteAllText(root+"/venue-manifest.json",JsonUtility.ToJson(manifest,true)+"\n");
            Directory.CreateDirectory("Design");
            File.WriteAllText("Design/Court-Art-Configuration.json",JsonUtility.ToJson(new ArtDimensions(settings),true)+"\n");
        }

        private static ObjImportReport VerifyAxisProbe(string path)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) throw new InvalidOperationException("Unity did not import the OBJ axis probe.");
            var points = model.GetComponentsInChildren<MeshFilter>(true)
                .SelectMany(f=>f.sharedMesh.vertices.Select(v=>model.transform.InverseTransformPoint(f.transform.TransformPoint(v)))).ToArray();
            var expected = new[] { Vector3.zero,Vector3.right,Vector3.up*2,Vector3.forward*3 };
            bool Fits(Quaternion q) => expected.All(e=>points.Any(p=>(q*p-e).sqrMagnitude<1e-8f));
            float yaw = Fits(Quaternion.identity) ? 0 : Fits(Quaternion.Euler(0,180,0)) ? 180 : float.NaN;
            if (float.IsNaN(yaw)) throw new InvalidOperationException("Imported OBJ axes/scale do not match the documented probe; inspect the importer before using these exports.");
            return new ObjImportReport { verified=true,unityVersion=Application.unityVersion,
                unityRootYawCorrectionDegrees=yaw,globalScale=1,
                result=yaw==0?"Native Unity OBJ import round-trips the three asymmetric metre axes without a rotation correction.":
                    "Unity OBJ import needs an explicit 180 degree Y root correction; native Court.prefab does not need this correction." };
        }

        private static string N(float value) => value.ToString("0.######",Invariant);
        private static string Name(string value) => new string(value.Select(c=>char.IsLetterOrDigit(c)||c=='_'?c:'_').ToArray());

        private static void WriteObj(string path, IEnumerable<MeshFilter> source, Transform root)
        {
            var text = new StringBuilder("# Motion Tennis editable venue art. RH Y-up, metres, reflected X, reversed face winding.\nmtllib SharedVenue.mtl\n");
            int offset = 1;
            foreach (var filter in source)
            {
                var mesh = filter.sharedMesh; var palette = filter.GetComponent<Renderer>().sharedMaterials;
                var matrix = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var normalMatrix = matrix.inverse.transpose;
                text.Append("o ").Append(Name(filter.name+"_"+offset)).Append('\n');
                foreach (var raw in mesh.vertices)
                {
                    var v = matrix.MultiplyPoint3x4(raw);
                    text.Append("v ").Append(N(-v.x)).Append(' ').Append(N(v.y)).Append(' ').Append(N(v.z)).Append('\n');
                }
                foreach (var uv in mesh.uv) text.Append("vt ").Append(N(uv.x)).Append(' ').Append(N(uv.y)).Append('\n');
                foreach (var raw in mesh.normals)
                {
                    var n = normalMatrix.MultiplyVector(raw).normalized;
                    text.Append("vn ").Append(N(-n.x)).Append(' ').Append(N(n.y)).Append(' ').Append(N(n.z)).Append('\n');
                }
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    text.Append("usemtl ").Append(Name(palette[sub].name)).Append('\n');
                    var indices = mesh.GetTriangles(sub);
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        text.Append('f');
                        foreach (int index in new[] {indices[i],indices[i+2],indices[i+1]})
                        {
                            int v = index+offset;
                            text.Append(' ').Append(v).Append('/').Append(v).Append('/').Append(v);
                        }
                        text.Append('\n');
                    }
                }
                offset += mesh.vertexCount;
            }
            File.WriteAllText(path,text.ToString());
        }

        private static void WriteMtl(string path, IEnumerable<Material> source)
        {
            var text = new StringBuilder("# Approximate DCC diffuse palette; native URP materials are the rendering reference.\n");
            foreach (var material in source)
            {
                var c = material.GetColor("_BaseColor");
                text.Append("newmtl ").Append(Name(material.name)).Append("\nKd ")
                    .Append(N(c.r)).Append(' ').Append(N(c.g)).Append(' ').Append(N(c.b)).Append("\nKs 0 0 0\nNs 1\nd 1\n");
                if (material.name == "NetGrid") text.Append("map_Kd ../Textures/NetGrid_1024.png\nmap_d -imfchan a ../Textures/NetGrid_1024.png\n");
                text.Append('\n');
            }
            File.WriteAllText(path,text.ToString());
        }

        [Serializable] public sealed class ArtDimensions
        {
            public string status = "proposed_visual_only_not_physics";
            public string units = "metres";
            public float courtLength,doublesWidth,singlesWidth,serviceDistance,lineWidth,baselineWidth,centerMarkLength;
            public float netSpan,netPostHeight,netCenterHeight,netTapeHeight,runoffWidth,runoffLength;
            public ArtDimensions(CourtArtSettings s)
            {
                courtLength=s.CourtLength; doublesWidth=s.DoublesWidth; singlesWidth=s.SinglesWidth;
                serviceDistance=s.ServiceDistance; lineWidth=s.LineWidth; baselineWidth=s.BaselineWidth; centerMarkLength=s.CenterMarkLength;
                netSpan=s.NetSpan; netPostHeight=s.NetPostHeight; netCenterHeight=s.NetCenterHeight;
                netTapeHeight=s.NetTapeHeight; runoffWidth=s.RunoffWidth; runoffLength=s.RunoffLength;
            }
        }
        [Serializable] public sealed class ObjImportReport { public bool verified; public string unityVersion,result; public float unityRootYawCorrectionDegrees,globalScale; }
        [Serializable] private sealed class MeshEntry { public string name,path; public int vertices,triangles,submeshes; }
        [Serializable] private sealed class MaterialEntry { public string name,path,shader; public Color color; }
        [Serializable] private sealed class VenueManifest
        {
            public string status,units,nativeFrame,canonicalToUnity,objFrame,limits;
            public ObjImportReport objImport;
            public Vector3 rootPosition,rootScale;
            public int colliders,rigidbodies,highTriangles,distantTriangles,triangleBudget,modules;
            public ArtDimensions settings;
            public MeshEntry[] meshes;
            public MaterialEntry[] materials;
            public string[] textures,exports;
        }
    }
}
