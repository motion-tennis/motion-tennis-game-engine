using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MotionTennis.Presentation.Editor
{
    public sealed class EquipmentModelImporter : AssetPostprocessor
    {
        public const string Root = "Assets/MotionTennis/Art/Equipment/";
        public override uint GetVersion() => 2;
        private bool Equipment => assetPath.StartsWith(Root, StringComparison.Ordinal) && assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
        private void OnPreprocessModel()
        {
            if (!Equipment) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1; importer.useFileScale = true; importer.bakeAxisConversion = true;
            importer.importAnimation = false; importer.animationType = ModelImporterAnimationType.None;
            importer.addCollider = false; importer.importCameras = false; importer.importLights = false;
            importer.isReadable = true; importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            context.DependsOnSourceAsset(Root + "MT_EquipmentAtlas.mat");
            context.DependsOnSourceAsset(Root + "Textures/EquipmentAtlas.png");
        }
        private Material OnAssignMaterialModel(Material material, Renderer renderer) => Equipment ?
            AssetDatabase.LoadAssetAtPath<Material>(Root + "MT_EquipmentAtlas.mat") : null;
        private void OnPostprocessModel(GameObject model)
        {
            if (!Equipment) return;
            var nodes = model.GetComponentsInChildren<Transform>(true);
            Transform Find(string name) => nodes.FirstOrDefault(t => t.name == name) ?? nodes.FirstOrDefault(t => t.name.StartsWith(name + ".", StringComparison.Ordinal));
            model.AddComponent<EquipmentAssetView>().Configure(Path.GetFileNameWithoutExtension(assetPath).StartsWith("Racket", StringComparison.Ordinal),
                Find("BasisRight_1m"), Find("BasisUp_1m"), Find("BasisForward_1m"), Find("FaceCenter"), Find("FaceNormalReference"), Find("GripOrigin"));
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            { renderer.enabled = true; renderer.gameObject.SetActive(true); }
        }
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root, StringComparison.Ordinal) || !assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return;
            var importer = (TextureImporter)assetImporter; bool soft = assetPath.EndsWith("SoftDisc.png", StringComparison.Ordinal);
            importer.textureType = TextureImporterType.Default; importer.textureShape = TextureImporterShape.Texture2D;
            importer.maxTextureSize = soft ? 64 : 1024; importer.sRGBTexture = true;
            importer.alphaIsTransparency = soft; importer.mipmapEnabled = !soft; importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
        [MenuItem("Motion Tennis/Equipment/Reimport Equipment")]
        public static void Reimport()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
            AssetDatabase.ImportAsset(Root + "Textures/EquipmentAtlas.png", ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(Root + "MT_EquipmentAtlas.mat", ImportAssetOptions.ForceUpdate);
            foreach (string path in Directory.GetFiles(Root, "*.fbx", SearchOption.AllDirectories)) AssetDatabase.ImportAsset(path.Replace('\\','/'), ImportAssetOptions.ForceUpdate);
        }
        [MenuItem("Motion Tennis/Equipment/Create Equipment Prefabs")]
        public static void CreatePrefabs()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
            const string folder = "Assets/MotionTennis/Prefabs/Equipment/"; Directory.CreateDirectory(folder);
            foreach (string name in new[] { "RacketTeal", "RacketCoral", "RacketProxy", "TennisBall", "BallProxy" })
            {
                string path = folder + name + ".prefab"; if (File.Exists(path)) continue;
                var asset = Resources.Load<GameObject>("MotionTennis/Equipment/" + name);
                if (asset == null) throw new InvalidOperationException("Reimport the equipment assets first: " + name);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                try { instance.transform.rotation = instance.GetComponent<EquipmentAssetView>().FacingCorrection; PrefabUtility.SaveAsPrefabAsset(instance,path); }
                finally { UnityEngine.Object.DestroyImmediate(instance); }
            }
            string effectPath = folder + "ContactEffects.prefab";
            if (!File.Exists(effectPath))
            {
                var effects = new GameObject("Pooled contact effects"); effects.AddComponent<ContactEffectsPresentation>();
                try { PrefabUtility.SaveAsPrefabAsset(effects,effectPath); } finally { UnityEngine.Object.DestroyImmediate(effects); }
            }
            AssetDatabase.SaveAssets();
        }
    }
}
