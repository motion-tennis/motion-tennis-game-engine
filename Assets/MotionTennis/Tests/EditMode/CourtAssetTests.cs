using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MotionTennis.Presentation.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MotionTennis.Presentation.Tests
{
    public sealed class CourtAssetTests
    {
        private GameObject court;
        private CourtArtSettings settings;

        [SetUp]
        public void LoadCourt()
        {
            court = AssetDatabase.LoadAssetAtPath<GameObject>(CourtVenueBuilder.PrefabPath);
            settings = AssetDatabase.LoadAssetAtPath<CourtArtSettings>(CourtVenueBuilder.SettingsPath);
            Assert.That(court, Is.Not.Null, "Create the modular court before running its asset checks.");
            Assert.That(settings, Is.Not.Null);
        }

        [Test]
        public void CourtHasMetreScalePlacementAnchorsAndNoAuthoritativePhysics()
        {
            Assert.That(court.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(court.transform.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(court.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(court.GetComponentsInChildren<Rigidbody>(true), Is.Empty);
            var anchors = court.GetComponent<CourtAnchors>();
            Assert.That(anchors.NearBaseline.localPosition.z, Is.EqualTo(-settings.CourtLength/2).Within(1e-5));
            Assert.That(anchors.FarBaseline.localPosition.z, Is.EqualTo(settings.CourtLength/2).Within(1e-5));
            Assert.That(anchors.NetCenter.localPosition, Is.EqualTo(Vector3.up*settings.NetCenterHeight));
            Assert.That(anchors.DoublesCorners.Length, Is.EqualTo(4));
        }

        [Test]
        public void MarkingsAreFlushAndDoNotOverlapSurfaceTriangles()
        {
            var surface = Mesh("CourtSurface"); var markings = Mesh("CourtMarkings");
            Assert.That(surface.vertices.All(v=>Mathf.Abs(v.y)<1e-7f), Is.True);
            Assert.That(markings.vertices.All(v=>Mathf.Abs(v.y)<1e-7f), Is.True);
            float area = Area(surface)+Area(markings);
            Assert.That(area, Is.EqualTo(settings.CourtLength*settings.DoublesWidth).Within(.005f));
            var groundRects = QuadRects(surface).ToArray(); var lineRects = QuadRects(markings).ToArray();
            foreach (var a in groundRects) foreach (var b in lineRects)
            {
                float width = Mathf.Min(a.xMax,b.xMax)-Mathf.Max(a.xMin,b.xMin);
                float depth = Mathf.Min(a.yMax,b.yMax)-Mathf.Max(a.yMin,b.yMin);
                Assert.That(width<=1e-5f || depth<=1e-5f, Is.True, "Coplanar paint must occupy holes in the surface rather than overlay it.");
            }
        }

        [Test]
        public void NetSagsAtCenterAndAllSurfaceWindingFacesUp()
        {
            var net = Mesh("NetCloth");
            float center = net.vertices.Where(v=>Mathf.Abs(v.x)<.001f).Max(v=>v.y);
            float end = net.vertices.Where(v=>Mathf.Abs(v.x-settings.NetSpan/2)<.001f).Max(v=>v.y);
            Assert.That(center, Is.EqualTo(settings.NetCenterHeight-settings.NetTapeHeight).Within(.001f));
            Assert.That(end, Is.EqualTo(settings.NetPostHeight-settings.NetTapeHeight).Within(.001f));
            Assert.That(center, Is.LessThan(end));
            foreach (string name in new[] {"CourtSurface","CourtMarkings","Runoff"})
            {
                var mesh = Mesh(name); var v = mesh.vertices; var t = mesh.triangles;
                for (int i=0;i<t.Length;i+=3) Assert.That(Vector3.Cross(v[t[i+1]]-v[t[i]],v[t[i+2]]-v[t[i]]).y, Is.GreaterThan(0));
            }
        }

        [Test]
        public void VenueRespectsArtBudgetAndEveryRepeatedPropHasSimplerLod()
        {
            long high = CourtAssetExporter.VisibleMeshes(court,0).Sum(m=>m.sharedMesh.triangles.Length/3L);
            long low = CourtAssetExporter.VisibleMeshes(court,1).Sum(m=>m.sharedMesh.triangles.Length/3L);
            Assert.That(high, Is.LessThanOrEqualTo(settings.TriangleBudget));
            Assert.That(low, Is.LessThan(high));
            var groups = court.GetComponentsInChildren<LODGroup>(true);
            Assert.That(groups.Length, Is.EqualTo(38));
            foreach (var group in groups)
            {
                var lod = group.GetLODs(); Assert.That(lod.Length, Is.EqualTo(2));
                int a = lod[0].renderers.Sum(r=>r.GetComponent<MeshFilter>().sharedMesh.triangles.Length);
                int b = lod[1].renderers.Sum(r=>r.GetComponent<MeshFilter>().sharedMesh.triangles.Length);
                Assert.That(b, Is.LessThan(a), group.name);
            }
        }

        [Test]
        public void SharedWorldConversionReflectsOnlyPresentationAndPreservesRotations()
        {
            var raw = new WorldVector(1,2,3); var converted = CourtSpace.ToUnity(raw);
            Assert.That(converted, Is.EqualTo(new Vector3(1,2,-3)));
            var back = CourtSpace.ToWorld(converted);
            Assert.That(back.X, Is.EqualTo(raw.X)); Assert.That(back.Y, Is.EqualTo(raw.Y)); Assert.That(back.Z, Is.EqualTo(raw.Z));
            var q = Quaternion.Euler(20,35,-12); var v = new Vector3(raw.X,raw.Y,raw.Z);
            var expectedRaw = q*v;
            var expected = CourtSpace.ToUnity(new WorldVector(expectedRaw.x,expectedRaw.y,expectedRaw.z));
            var actual = CourtSpace.ToUnityRotation(q.x,q.y,q.z,q.w)*converted;
            Assert.That((expected-actual).magnitude, Is.LessThan(1e-5f));
            Assert.Throws<ArgumentException>(()=>CourtSpace.ToUnityRotation(0,0,0,0));
        }

        [Test]
        public void ObjImportProbeVerifiesAsymmetricAxesAndUnitScale()
        {
            var report = JsonUtility.FromJson<ImportManifest>(File.ReadAllText(CourtVenueBuilder.ArtRoot+"/venue-manifest.json"));
            Assert.That(report.objImport.verified, Is.True);
            Assert.That(report.objImport.globalScale, Is.EqualTo(1));
            var imported = AssetDatabase.LoadAssetAtPath<GameObject>(CourtVenueBuilder.ArtRoot+"/Exports/AxisProbe.obj");
            var correction = Quaternion.Euler(0,report.objImport.unityRootYawCorrectionDegrees,0);
            var points = imported.GetComponentsInChildren<MeshFilter>(true).SelectMany(f=>f.sharedMesh.vertices
                .Select(v=>correction*imported.transform.InverseTransformPoint(f.transform.TransformPoint(v)))).ToArray();
            foreach (var expected in new[] {Vector3.zero,Vector3.right,Vector3.up*2,Vector3.forward*3})
                Assert.That(points.Any(v=>(v-expected).sqrMagnitude<1e-8f), Is.True, "Asymmetric OBJ basis did not round-trip.");
        }

        [Test]
        public void DecorativePropsDoNotBlockRearTeamPlaySightlines()
        {
            var modules = CourtAssetExporter.VisibleMeshes(court,0).Where(f=>f.GetComponentInParent<LODGroup>(true)!=null).ToArray();
            Assert.That(modules.Length, Is.GreaterThan(0));
            var targets = new List<Vector3>();
            foreach (var avatar in MockMatchProvider.CreateFixture(MockFixture.Rally).Snapshot.Avatars)
            {
                var p = CourtSpace.ToUnity(avatar.PositionM);
                targets.Add(p+Vector3.up); targets.Add(p+Vector3.up*1.9f);
            }
            targets.Add(CourtSpace.ToUnity(MockMatchProvider.CreateFixture(MockFixture.Rally).Snapshot.Ball.PositionM));
            foreach (var corner in court.GetComponent<CourtAnchors>().DoublesCorners) targets.Add(corner.position+Vector3.up*.05f);
            foreach (float sign in new[] {-1f,1f})
            {
                var eye = new Vector3(0,9,sign*26);
                foreach (var target in targets) foreach (var filter in modules)
                {
                    var bounds = WorldBounds(filter); var ray = new Ray(eye,(target-eye).normalized);
                    bool blocks = bounds.IntersectRay(ray,out float distance) && distance < (target-eye).magnitude-.15f;
                    Assert.That(blocks, Is.False, filter.transform.parent.name+" obstructs a play reference point.");
                }
            }
        }

        private static Mesh Mesh(string name) => AssetDatabase.LoadAssetAtPath<Mesh>(CourtVenueBuilder.ArtRoot+"/Meshes/"+name+".asset");
        private static float Area(Mesh mesh)
        {
            var v=mesh.vertices;var t=mesh.triangles;float area=0;
            for(int i=0;i<t.Length;i+=3)area+=Vector3.Cross(v[t[i+1]]-v[t[i]],v[t[i+2]]-v[t[i]]).magnitude/2;
            return area;
        }
        private static IEnumerable<Rect> QuadRects(Mesh mesh)
        {
            var v=mesh.vertices;
            for(int i=0;i<v.Length;i+=4)yield return Rect.MinMaxRect(v[i].x,v[i].z,v[i+2].x,v[i+2].z);
        }
        private static Bounds WorldBounds(MeshFilter filter)
        {
            var b=filter.sharedMesh.bounds;var result=new Bounds(filter.transform.TransformPoint(b.center),Vector3.zero);
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                result.Encapsulate(filter.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z))));
            return result;
        }
        [Serializable] private sealed class ImportManifest { public CourtAssetExporter.ObjImportReport objImport; }
    }
}
