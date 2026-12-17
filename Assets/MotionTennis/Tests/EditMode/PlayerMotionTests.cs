using System.IO;
using System.Linq;
using MotionTennis.Presentation.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MotionTennis.Presentation.Tests
{
    // Authored for the user to run; these checks do not replace camera/deformation acceptance.
    public sealed class PlayerMotionTests
    {
        [TestCase("Characters/Textures/AthleteAtlas.png",2048)]
        [TestCase("Equipment/Textures/EquipmentAtlas.png",1024)]
        public void SharedColorAtlasImportsAsTexture2DAndKeepsThatArtifactOnRepeat(string relativePath, int pixels)
        {
            string path = "Assets/MotionTennis/Art/"+relativePath;
            const ImportAssetOptions options = ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport;
            AssetDatabase.ImportAsset(path,options);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter; Assert.That(importer,Is.Not.Null);
            Assert.That(importer.textureShape,Is.EqualTo(TextureImporterShape.Texture2D));
            var atlas = AssetDatabase.LoadMainAssetAtPath(path); Assert.That(atlas,Is.InstanceOf<Texture2D>(),"A Cubemap cannot satisfy the URP Base Map Texture2D reference.");
            var texture = (Texture2D)atlas;
            Assert.That(texture.width,Is.EqualTo(pixels)); Assert.That(texture.height,Is.EqualTo(pixels));
            var before = AssetDatabase.GetAssetDependencyHash(path);
            AssetDatabase.ImportAsset(path,options);
            Assert.That(AssetDatabase.LoadMainAssetAtPath(path),Is.InstanceOf<Texture2D>());
            Assert.That(AssetDatabase.GetAssetDependencyHash(path),Is.EqualTo(before));
            if (path == PlayerAppearanceSetup.AtlasPath) Assert.That(PlayerAppearanceSetup.RequireAtlas2D(),Is.Not.Null);
        }
        [Test] public void RepeatedAtlasRepairMakesNoFurtherMaterialChanges()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit"); Assert.That(shader,Is.Not.Null);
            var material = new Material(shader); var atlas = new Texture2D(2,2);
            try
            {
                Assert.That(PlayerAppearanceSetup.ConfigureAtlasMaterial(material,atlas,shader),Is.True);
                for (int i = 0; i < 3; i++) Assert.That(PlayerAppearanceSetup.ConfigureAtlasMaterial(material,atlas,shader),Is.False,
                    "An already-correct material must not be dirtied on every repair.");
                Assert.That(material.GetTexture("_BaseMap"),Is.SameAs(atlas));
                Assert.That(material.GetTextureScale("_BaseMap"),Is.EqualTo(Vector2.one));
                Assert.That(material.GetTextureOffset("_BaseMap"),Is.EqualTo(Vector2.zero));
                Assert.That(material.GetColor("_BaseColor"),Is.EqualTo(Color.white));
            }
            finally { Object.DestroyImmediate(material); Object.DestroyImmediate(atlas); }
        }
        [TestCase("A1")] [TestCase("SeparateRacket")]
        public void RepeatedFbxImportKeepsDependenciesStableAndSkipsEmbeddedMaterials(string name)
        {
            string path = "Assets/MotionTennis/Art/Characters/Resources/MotionTennis/Players/"+name+".fbx";
            const ImportAssetOptions options = ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport;
            AssetDatabase.ImportAsset(path,options);
            var before = AssetDatabase.GetAssetDependencyHash(path);
            AssetDatabase.ImportAsset(path,options);
            Assert.That(AssetDatabase.GetAssetDependencyHash(path),Is.EqualTo(before),"Identical reimports must not change source dependencies.");
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.materialImportMode,Is.EqualTo(ModelImporterMaterialImportMode.None));
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>(),Is.Empty,"The external atlas material replaces embedded FBX material creation.");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path); Assert.That(model,Is.Not.Null);
            var shared = AssetDatabase.LoadAssetAtPath<Material>(PlayerAppearanceSetup.MaterialPath); Assert.That(shared,Is.Not.Null);
            var renderers = model.GetComponentsInChildren<Renderer>(true); Assert.That(renderers,Is.Not.Empty);
            foreach (var renderer in renderers) Assert.That(renderer.sharedMaterials.All(m => m == shared),Is.True);
        }
        [Test] public void PoseResponseHasTheSameDecayAtDifferentSamplingRates()
        {
            float Sample(int hz)
            {
                float value = 0;
                for (int i = 0; i < hz; i++) value = Mathf.Lerp(value,1,PlayerMotionMath.Response(1f/hz,.15f));
                return value;
            }
            Assert.That(Sample(30),Is.EqualTo(Sample(144)).Within(.00001f));
        }
        [Test] public void StrikeCurveReturnsToRestAndFootArcLandsOnTheGround()
        {
            foreach (float t in new[] { 0f,1f })
            {
                PlayerMotionMath.StrokeWeights(t,out float windup,out float strike);
                Assert.That(windup,Is.EqualTo(0).Within(.00001f)); Assert.That(strike,Is.EqualTo(0).Within(.00001f));
            }
            var start = new Vector3(-.2f,.12f,0); var end = new Vector3(.3f,.12f,.4f);
            Assert.That(Vector3.Distance(PlayerMotionMath.SwingFoot(start,end,0,.1f),start),Is.LessThan(.00001f));
            Assert.That(Vector3.Distance(PlayerMotionMath.SwingFoot(start,end,1,.1f),end),Is.LessThan(.00001f));
            Assert.That(PlayerMotionMath.SwingFoot(start,end,.5f,.1f).y,Is.EqualTo(.22f).Within(.00001f));
        }
        [TestCase(-.2f,-.2f)] [TestCase(.2f,.2f)] [TestCase(-.2f,.2f)] [TestCase(.2f,-.2f)]
        public void LegSolverPreservesBothSegmentsForForwardBackwardAndSideSteps(float x, float z)
        {
            var hip = new Vector3(0,.82f,0); var ankle = new Vector3(x,.12f,z);
            var knee = PlayerMotionMath.KneeTarget(hip,ankle,.3903f,.4003f,Vector3.forward);
            Assert.That(Vector3.Distance(hip,knee),Is.EqualTo(.3903f).Within(.0001f));
            Assert.That(Vector3.Distance(knee,ankle),Is.EqualTo(.4003f).Within(.0001f));
            Assert.That(knee.z,Is.GreaterThan(z*.5f),"Knee bending stays toward the anatomical front.");
        }
        [TestCase("A1",55,170,165)] [TestCase("A2",55,170,165)]
        [TestCase("B1",238,156,130)] [TestCase("B2",238,156,130)]
        public void EveryLodUsesTheCanonicalAtlasAndHasDistinctUvColors(string slot, int red, int green, int blue)
        {
            const string root = "Assets/MotionTennis/Art/Characters/";
            var library = PlayerAppearanceLibrary.Load(); Assert.That(library,Is.Not.Null);
            var material = AssetDatabase.LoadAssetAtPath<Material>(root+"MT_AthleteAtlas.mat");
            Assert.That(library.BodyMaterial,Is.SameAs(material)); Assert.That(library.Atlas,Is.Not.Null);
            Assert.That(material.shader.name,Is.EqualTo("Universal Render Pipeline/Lit"));
            Assert.That(material.GetTexture("_BaseMap"),Is.SameAs(library.Atlas));
            Assert.That(material.GetColor("_BaseColor"),Is.EqualTo(Color.white));
            var model = Resources.Load<GameObject>("MotionTennis/Players/"+slot); Assert.That(model,Is.Not.Null);
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true); Assert.That(skins.Length,Is.EqualTo(3));
            var png = new Texture2D(2,2,TextureFormat.RGBA32,false);
            try
            {
                Assert.That(png.LoadImage(File.ReadAllBytes(root+"Textures/AthleteAtlas.png")),Is.True);
                var target = new Color(red/255f,green/255f,blue/255f);
                foreach (var skin in skins)
                {
                    Assert.That(skin.sharedMaterials.All(m => m == material),Is.True);
                    var mesh = skin.sharedMesh; var uv = mesh.uv; var triangles = mesh.triangles;
                    Assert.That(uv.Length,Is.EqualTo(mesh.vertexCount));
                    var colors = new System.Collections.Generic.HashSet<Color32>(); bool team = false, dark = false, skinTone = false;
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        var p = (uv[triangles[i]]+uv[triangles[i+1]]+uv[triangles[i+2]])/3;
                        var c = png.GetPixel(Mathf.Clamp((int)(p.x*png.width),0,png.width-1),Mathf.Clamp((int)(p.y*png.height),0,png.height-1));
                        colors.Add((Color32)c);
                        team |= Mathf.Abs(c.r-target.r)+Mathf.Abs(c.g-target.g)+Mathf.Abs(c.b-target.b)<.02f;
                        dark |= c.r<.4f && c.g<.4f && c.b<.4f;
                        skinTone |= c.r>.4f && c.r>c.g*1.15f && c.g>c.b*1.1f;
                    }
                    Assert.That(colors.Count,Is.GreaterThanOrEqualTo(5),skin.name);
                    Assert.That(team && dark && skinTone,Is.True,skin.name+" must retain team, hair/shoe and skin color information.");
                }
                Assert.That(model.GetComponent<LODGroup>().GetLODs().Length,Is.EqualTo(3));
            }
            finally { Object.DestroyImmediate(png); }
        }
    }
}
