using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace MotionTennis.Presentation
{
    [DefaultExecutionOrder(20)]
    [DisallowMultipleComponent]
    public sealed class EquipmentWorldPresentation : MonoBehaviour
    {
        private SharedMatchWorld world;
        private PresentationShell shell;
        private EquipmentPresentationSettings settings;
        private bool ownsSettings;
        private Renderer[] originalRenderers;
        private bool[] originalEnabled;
        private GameObject ball, ground, trailObject;
        private TrailRenderer trail;
        private Mesh disc;
        private MeshRenderer groundRenderer;
        private Material groundMaterial, trailMaterial;
        // Native graphics state is not serialized across script reloads. Create it on the main
        // thread when used, rather than in a MonoBehaviour constructor/field initializer.
        private MaterialPropertyBlock groundProperties;
        private ContactEffectsPresentation effects;
        private Guid session;
        private ulong rally;
        private Vector3 previousBall;
        private bool positioned, initialized;
        public ContactEffectsPresentation Effects => effects;
        public TrailRenderer BallTrailRenderer => trail;
        public void Configure(SharedMatchWorld value) => world = value;
        private bool Initialize()
        {
            if (world == null) world = GetComponent<SharedMatchWorld>();
            if (world == null || world.BallRoot == null) return false;
            if (initialized) { EnsureGroundMarker(); return true; }
            var asset = Resources.Load<GameObject>("MotionTennis/Equipment/TennisBall");
            if (asset == null || asset.GetComponent<EquipmentAssetView>() == null) return false;
            settings = EquipmentPresentationSettings.Load();
            if (settings == null) { settings = ScriptableObject.CreateInstance<EquipmentPresentationSettings>(); ownsSettings = true; }
            shell = FindFirstObjectByType<PresentationShell>();
            originalRenderers = world.BallRoot.GetComponentsInChildren<Renderer>(true); originalEnabled = new bool[originalRenderers.Length];
            for (int i = 0; i < originalRenderers.Length; i++) { originalEnabled[i] = originalRenderers[i].enabled; originalRenderers[i].enabled = false; }
            ball = Instantiate(asset,world.BallRoot,false); ball.name = "Step 10 / visual ball / no collision authority";
            var art = ball.GetComponent<EquipmentAssetView>(); ball.transform.localRotation = art.FacingCorrection;
            ball.transform.localPosition = Vector3.zero;
            ball.transform.localScale = Vector3.one * (SharedMatchWorld.BallProxyReferenceRadiusM / art.NominalBallRadiusM);
            // Keep the ribbon in world metres, outside the ball's radius/visibility scale.
            trailObject=new GameObject("Ball motion trail / visual only");trailObject.transform.SetParent(world.transform,false);
            trail = trailObject.AddComponent<TrailRenderer>(); trailMaterial = ContactEffectsPresentation.MakeTransparentMaterial("Short visual ball trail");
            trailMaterial.SetTexture("_BaseMap",Texture2D.whiteTexture); trail.sharedMaterial = trailMaterial;
            trailMaterial.SetColor("_BaseColor",new Color(.92f,1f,.30f,.60f));
            trail.minVertexDistance = .035f; trail.emitting = false; trail.shadowCastingMode = ShadowCastingMode.Off; trail.receiveShadows = false;
            trail.alignment=LineAlignment.View;trail.textureMode=LineTextureMode.Stretch;trail.numCornerVertices=2;trail.numCapVertices=2;
            trail.widthCurve=new AnimationCurve(new Keyframe(0,1),new Keyframe(.3f,.72f),new Keyframe(1,0));
            trail.startColor = Color.white; trail.endColor = Color.white; // Unlit material uses a geometric taper, independent of vertex-color support.
            EnsureGroundMarker();
            effects = GetComponent<ContactEffectsPresentation>() ?? gameObject.AddComponent<ContactEffectsPresentation>();
            initialized = true; return true;
        }
        private void EnsureGroundMarker()
        {
            if (groundProperties == null) groundProperties = new MaterialPropertyBlock();
            if (ground != null && groundRenderer != null && disc != null && groundMaterial != null) return;
            // Recover only this component's decorative marker. Never replace the shared ball,
            // its snapshot or the simulator when a transient graphics reference is lost.
            if (ground == null)
            {
                ground = new GameObject("Visual ball depth marker",typeof(MeshFilter),typeof(MeshRenderer));
                ground.transform.SetParent(world.transform,false);
            }
            if (disc == null) disc = ContactEffectsPresentation.MakeDisc();
            if (groundMaterial == null) groundMaterial = ContactEffectsPresentation.MakeTransparentMaterial("Subtle ball depth marker");
            var filter = ground.GetComponent<MeshFilter>() ?? ground.AddComponent<MeshFilter>();
            filter.sharedMesh = disc;
            if (groundRenderer == null) groundRenderer = ground.GetComponent<MeshRenderer>() ?? ground.AddComponent<MeshRenderer>();
            groundRenderer.sharedMaterial = groundMaterial;
            groundRenderer.shadowCastingMode = ShadowCastingMode.Off; groundRenderer.receiveShadows = false;
        }
        private void LateUpdate()
        {
            if (!Initialize()) return;
            var frame = world.LastFrame;
            if (frame == null) { ground.SetActive(false); trail.emitting = false; trail.Clear(); effects.ClearVisible(); positioned = false; return; }
            world.ConfigureVisualBall(ball.GetComponent<EquipmentAssetView>().NominalBallRadiusM,settings.VisibilityAssist);
            var position = world.BallRoot.position;
            trailObject.transform.position=position;
            bool reset = frame.Snapshot.GameSessionId != session || frame.Snapshot.Rally.RallyId != rally ||
                frame.Snapshot.Serve.Phase == ServePhase.Ready || frame.Snapshot.Serve.Phase == ServePhase.Interrupted;
            if (reset || positioned && Vector3.Distance(previousBall,position)>4) trail.Clear();
            if (frame.Snapshot.GameSessionId != session) effects.ClearVisible(true);
            session = frame.Snapshot.GameSessionId; rally = frame.Snapshot.Rally.RallyId; previousBall = position; positioned = true;
            bool playing = frame.Snapshot.Phase == MatchPhase.Playing && frame.Snapshot.Serve.Phase != ServePhase.Interrupted;
            var velocity=frame.Snapshot.Ball.VelocityMps;
            bool moving=velocity.X*velocity.X+velocity.Y*velocity.Y+velocity.Z*velocity.Z>.0625f;
            trail.time = settings.TrailSeconds; trail.widthMultiplier = settings.TrailWidthM;
            trail.emitting = settings.BallTrail && playing && moving;
            if (!settings.BallTrail || !playing || !moving) trail.Clear();
            ground.SetActive(settings.GroundMarker && world.BallRoot.gameObject.activeInHierarchy);
            ground.transform.position = new Vector3(position.x,settings.GroundHeightM,position.z);
            float height = Mathf.Max(0,position.y-settings.GroundHeightM);
            ground.transform.localScale = Vector3.one * Mathf.Lerp(.095f,.17f,Mathf.Clamp01(height/5));
            groundProperties.SetColor("_BaseColor",new Color(.12f,.18f,.18f,.14f/(1+height*.3f)));
            groundRenderer.SetPropertyBlock(groundProperties);
            if (shell != null && shell.World == world && shell.Screen == ShellScreen.Match)
                effects.Submit(frame,shell.Mode,shell.HasConnectedProvider);
            else if (shell != null) effects.ClearVisible(); // A shell-free art review may submit explicitly labeled diagnostic events.
        }
        private void OnDisable()
        {
            if (ground != null) ground.SetActive(false);
            if (trail != null) { trail.emitting = false; trail.Clear(); }
            if (effects != null) effects.ClearVisible();
        }
        private void OnDestroy()
        {
            if (originalRenderers != null) for (int i = 0; i < originalRenderers.Length; i++)
                if (originalRenderers[i] != null) originalRenderers[i].enabled = originalEnabled[i];
            if (ball != null) Destroy(ball); if (ground != null) Destroy(ground); if (disc != null) Destroy(disc);
            if (trailObject != null) Destroy(trailObject);
            if (groundMaterial != null) Destroy(groundMaterial); if (trailMaterial != null) Destroy(trailMaterial);
            if (ownsSettings && settings != null) Destroy(settings);
        }
    }
}
