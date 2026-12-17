using System;
using UnityEditor;
using UnityEngine;

namespace MotionTennis.Presentation.Editor
{
    public static class PlayerAppearanceSetup
    {
        public const string Root = "Assets/MotionTennis/Art/Characters/";
        public const string MaterialPath = Root + "MT_AthleteAtlas.mat";
        public const string AtlasPath = Root + "Textures/AthleteAtlas.png";
        // Explicit menu only: persist dimension BEFORE import so a cached Cubemap cannot keep
        // invalidating consumers that reference this PNG as Texture2D (fileID 2800000).
        public static void PrepareAtlasImport()
        {
            var importer = AssetImporter.GetAtPath(AtlasPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing texture importer for " + AtlasPath);
            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (importer.textureShape != TextureImporterShape.Texture2D) { importer.textureShape = TextureImporterShape.Texture2D; changed = true; }
            if (changed) AssetDatabase.WriteImportSettingsIfDirty(AtlasPath);
        }
        public static Texture2D RequireAtlas2D()
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(AtlasPath);
            if (asset is Texture2D atlas) return atlas;
            var importer = AssetImporter.GetAtPath(AtlasPath) as TextureImporter;
            throw new InvalidOperationException("The athlete atlas must import as Texture2D, but imported type=" +
                (asset != null ? asset.GetType().Name : "unavailable") + ", texture shape=" +
                (importer != null ? importer.textureShape.ToString() : "missing importer") + ". Path: " + AtlasPath);
        }
        // Called by explicit reimport, not by a render callback. One material/atlas for every body/LOD.
        public static Material BindAtlas()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var atlas = RequireAtlas2D();
            if (material == null) throw new InvalidOperationException("The shared athlete material is unavailable after import: " + MaterialPath);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("The player material requires the installed URP Lit shader.");
            ConfigureAtlasMaterial(material,atlas,shader);
            return material;
        }
        // Returns whether anything changed. Safe to repeat without dirtying the asset again.
        // Deliberately contains no AssetDatabase/Save/Import calls and is never called by an importer.
        public static bool ConfigureAtlasMaterial(Material material, Texture2D atlas, Shader shader)
        {
            if (material == null || atlas == null || shader == null) throw new ArgumentNullException("An atlas, material and shader are required.");
            bool changed = false;
            if (material.shader != shader) { material.shader = shader; changed = true; }
            Texture("_BaseMap");
            if (material.GetTextureScale("_BaseMap") != Vector2.one) { material.SetTextureScale("_BaseMap",Vector2.one); changed = true; }
            if (material.GetTextureOffset("_BaseMap") != Vector2.zero) { material.SetTextureOffset("_BaseMap",Vector2.zero); changed = true; }
            ColorValue("_BaseColor",Color.white); FloatValue("_Metallic",0); FloatValue("_Smoothness",.15f);
            if (material.HasProperty("_MainTex")) Texture("_MainTex");
            if (material.HasProperty("_Color")) ColorValue("_Color",Color.white);
            if (changed) EditorUtility.SetDirty(material);
            return changed;

            void Texture(string property)
            { if (material.GetTexture(property) != atlas) { material.SetTexture(property,atlas); changed = true; } }
            void ColorValue(string property, Color value)
            { if (material.GetColor(property) != value) { material.SetColor(property,value); changed = true; } }
            void FloatValue(string property, float value)
            { if (!Mathf.Approximately(material.GetFloat(property),value)) { material.SetFloat(property,value); changed = true; } }
        }
    }
}
