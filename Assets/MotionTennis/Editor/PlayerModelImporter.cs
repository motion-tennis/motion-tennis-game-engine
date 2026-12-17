using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MotionTennis.Presentation.Editor
{
    public sealed class PlayerModelImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 6;
        public const string Root = "Assets/MotionTennis/Art/Characters/";
        private static bool reimporting;
        private bool CharacterAsset => assetPath.StartsWith(Root, StringComparison.Ordinal) && assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
        private bool Athlete => CharacterAsset && Path.GetFileNameWithoutExtension(assetPath) != "SeparateRacket";
        public static readonly string[] HumanJoints = { "Hips", "Spine", "Chest", "UpperChest", "Neck", "Head",
            "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "LeftToes", "RightUpperLeg", "RightLowerLeg", "RightFoot", "RightToes" };
        private void OnPreprocessAsset()
        {
            if (!CharacterAsset) return;
            // We consume the imported material, not its raw YAML. Artifact dependencies order
            // the FBX after that material; no source callbacks force another asset import.
            context.DependsOnArtifact(PlayerAppearanceSetup.MaterialPath);
        }
        private void OnPreprocessModel()
        {
            if (!CharacterAsset) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1; importer.useFileScale = true; importer.bakeAxisConversion = true;
            importer.addCollider = false; importer.importCameras = false; importer.importLights = false;
            importer.importAnimation = false; importer.isReadable = true;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            // The one shared URP material is assigned below. Do not extract/recreate embedded
            // FBX materials/textures while importing the atlas they would depend on.
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = Athlete ? ModelImporterAnimationType.Human : ModelImporterAnimationType.None;
            if (!Athlete) return;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            var human = importer.humanDescription;
            human.skeleton = Array.Empty<SkeletonBone>(); // Use the current generated FBX reference pose after axis conversion.
            human.human = HumanJoints.Select(name => new HumanBone { boneName = name, humanName = name,
                limit = new HumanLimit { useDefaultValues = true } }).ToArray();
            human.upperArmTwist = .5f; human.lowerArmTwist = .5f;
            human.upperLegTwist = .5f; human.lowerLegTwist = .5f;
            human.armStretch = .05f; human.legStretch = .05f; human.feetSpacing = 0;
            human.hasTranslationDoF = false;
            importer.humanDescription = human;
        }
        private void OnPreprocessTexture()
        {
            if (assetPath != Root + "Textures/AthleteAtlas.png") return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default; importer.sRGBTexture = true;
            // Default is a texture usage, not its dimension. A stored Cubemap setting survives
            // textureType=Default and cannot satisfy the material's Texture2D reference.
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.maxTextureSize = 2048; importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
        private void OnPostprocessModel(GameObject model)
        {
            if (!CharacterAsset) return;
            var sharedBody = AssetDatabase.LoadAssetAtPath<Material>(PlayerAppearanceSetup.MaterialPath);
            if (sharedBody != null)
            {
                foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                {
                    int count = renderer is SkinnedMeshRenderer skin && skin.sharedMesh != null ? skin.sharedMesh.subMeshCount :
                        renderer.GetComponent<MeshFilter>()?.sharedMesh?.subMeshCount ?? 1;
                    renderer.sharedMaterials = Enumerable.Repeat(sharedBody,Math.Max(1,count)).ToArray();
                }
            }
            // A missing prerequisite must not request another import from inside this callback.
            // The explicit menu command validates the material/atlas after synchronous import.
            if (!Athlete) return;
            var transforms = model.GetComponentsInChildren<Transform>(true);
            // Blender keeps object names unique across the family source; helper empties may
            // retain a .001 suffix in an individual FBX. Joint names are shared and unsuffixed.
            Transform Find(string name) => transforms.FirstOrDefault(t => t.name == name) ??
                transforms.FirstOrDefault(t => t.name.StartsWith(name + ".", StringComparison.Ordinal));
            if (HumanJoints.Any(name => Find(name) == null))
                throw new InvalidOperationException("Motion Tennis model is missing a named humanoid joint: " + assetPath);
            var left = Find("LeftHandGrip"); var right = Find("RightHandGrip");
            if (left == null || right == null) throw new InvalidOperationException("Both racket grips are required.");
            var upProbe = Find("BasisUp_1m"); var forwardProbe = Find("BasisForward_1m");
            var assetUp = upProbe != null ? upProbe.position - model.transform.position : model.transform.up;
            var assetForward = forwardProbe != null ? forwardProbe.position - model.transform.position : model.transform.forward;
            // Author one explicit Unity socket frame after FBX axis conversion: +Z shaft, +Y face normal.
            foreach (var pair in new[] { (left, "LeftHand", "LeftLowerArm"), (right, "RightHand", "RightLowerArm") })
            {
                var alongHand = Find(pair.Item2).position - Find(pair.Item3).position;
                pair.Item1.rotation = Quaternion.LookRotation(alongHand, assetUp);
                pair.Item1.localScale = Vector3.one;
            }
            if (Find("NeutralTorso") != null) Find("NeutralTorso").rotation = Quaternion.LookRotation(assetForward, assetUp);
            if (Find("ReplaceableIdentityPatch") != null) Find("ReplaceableIdentityPatch").rotation = Quaternion.LookRotation(assetForward, assetUp);
            var visual = model.AddComponent<TennisPlayerVisual>();
            visual.Configure(Path.GetFileNameWithoutExtension(assetPath), HumanJoints.Select(Find).ToArray(), left, right,
                Find("NeutralTorso"), Find("ReplaceableIdentityPatch"), Find("NameplateAnchor"),
                Find("LeftUpperArm"), Find("LeftLowerArm"), Find("RightUpperArm"), Find("RightLowerArm"),
                Find("BasisForward_1m"), Find("BasisUp_1m"), Find("BasisRight_1m"));
            var animator = model.GetComponent<Animator>();
            if (animator != null) { animator.applyRootMotion = false; animator.enabled = false; }
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (sharedBody != null) visual.ConfigureAppearance(sharedBody);
            var levels = new LOD[3];
            for (int i = 0; i < 3; i++)
            {
                int lod = i;
                var renderers = skins.Where(r => r.name.EndsWith("_LOD" + lod, StringComparison.Ordinal)).Cast<Renderer>().ToArray();
                foreach (var renderer in renderers) { renderer.gameObject.SetActive(true); renderer.enabled = true; }
                levels[i] = new LOD(i == 0 ? .08f : i == 1 ? .035f : .012f, renderers);
            }
            var group = model.GetComponent<LODGroup>() ?? model.AddComponent<LODGroup>();
            group.SetLODs(levels); group.fadeMode = LODFadeMode.None; group.RecalculateBounds();
            foreach (var skin in skins)
            {
                skin.updateWhenOffscreen = false;
                skin.localBounds = new Bounds(new Vector3(0, 1, 0), new Vector3(2.8f, 2.8f, 2.8f));
            }
        }
        [MenuItem("Motion Tennis/Players/Reimport Character Family")]
        public static void ReimportFamily()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode before reimporting characters."); return; }
            if (reimporting || EditorApplication.isUpdating || EditorApplication.isCompiling || AssetDatabase.IsAssetImportWorkerProcess())
            { Debug.LogWarning("Wait for the current import/compilation to finish before reimporting characters."); return; }
            reimporting = true;
            try
            {
                const ImportAssetOptions options = ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport;
                var models = Directory.GetFiles(Root + "Resources/MotionTennis/Players/", "*.fbx", SearchOption.TopDirectoryOnly)
                    .Select(p => p.Replace('\\','/')).OrderBy(p => p,StringComparer.Ordinal).ToArray();
                if (models.Length == 0) throw new InvalidOperationException("No character FBX sources were found in Resources/MotionTennis/Players.");
                foreach (string path in new[] { PlayerAppearanceSetup.AtlasPath,PlayerAppearanceSetup.MaterialPath }.Concat(models))
                    if (!File.Exists(path)) throw new FileNotFoundException("Required character source asset is missing: " + path,path);
                // Each prerequisite must finish before it is read. No StartAssetEditing/Refresh
                // or project-wide SaveAssets: those can defer imports or save unrelated prefabs.
                PlayerAppearanceSetup.PrepareAtlasImport();
                AssetDatabase.ImportAsset(PlayerAppearanceSetup.AtlasPath,options);
                // Stop at a failed/wrong-type PNG; do not trigger the same broken dependency
                // through a second material import and then every model in the family.
                PlayerAppearanceSetup.RequireAtlas2D();
                AssetDatabase.ImportAsset(PlayerAppearanceSetup.MaterialPath,options);
                var material = PlayerAppearanceSetup.BindAtlas();
                AssetDatabase.SaveAssetIfDirty(material);
                foreach (string path in models) AssetDatabase.ImportAsset(path,options);
                Debug.Log("Character family reimport completed. Use Report Imported Models to check the shared atlas binding.");
            }
            catch (Exception exception)
            {
                Debug.LogError("Character family reimport stopped: " + exception.Message +
                    " No automatic retry was queued. Let Unity finish importing, then inspect the first import error.");
            }
            finally { reimporting = false; }
        }
        [MenuItem("Motion Tennis/Players/Reimport Character Family",true)]
        private static bool CanReimportFamily() => !reimporting && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isUpdating && !EditorApplication.isCompiling && !AssetDatabase.IsAssetImportWorkerProcess();
        [MenuItem("Motion Tennis/Players/Report Imported Models")]
        public static void ReportModels()
        {
            var atlasImporter = AssetImporter.GetAtPath(PlayerAppearanceSetup.AtlasPath) as TextureImporter;
            var importedAtlas = AssetDatabase.LoadMainAssetAtPath(PlayerAppearanceSetup.AtlasPath);
            Debug.Log("Athlete atlas: shape=" + (atlasImporter != null ? atlasImporter.textureShape.ToString() : "missing importer") +
                ", imported type=" + (importedAtlas != null ? importedAtlas.GetType().Name : "unavailable") + ". Expected Texture2D for both.");
            foreach (string slot in new[] { "Base", "A1", "A2", "B1", "B2" })
            {
                var model = Resources.Load<GameObject>("MotionTennis/Players/" + slot);
                var visual = model != null ? model.GetComponent<TennisPlayerVisual>() : null;
                var canonical = AssetDatabase.LoadAssetAtPath<Material>(Root + "MT_AthleteAtlas.mat");
                var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Textures/AthleteAtlas.png");
                var skins = model != null ? model.GetComponentsInChildren<SkinnedMeshRenderer>(true) : Array.Empty<SkinnedMeshRenderer>();
                bool atlasBound = canonical != null && atlas != null && canonical.GetTexture("_BaseMap") == atlas && skins.Length > 0 &&
                    skins.All(s => s.sharedMaterials.Length > 0 && s.sharedMaterials.All(m => m == canonical));
                Debug.Log(slot + ": present=" + (model != null) + ", humanoid=" + (visual != null && visual.HasHumanoidAvatar) +
                    ", positive basis=" + (visual != null && visual.HasPositiveBasis) + ", shared atlas bound=" + atlasBound +
                    ", skinned LODs=" + skins.Length + ". Visual/deformation acceptance is separate.");
            }
        }
    }
}
