using UnityEngine;
using UnityEngine.Rendering;

namespace MotionTennis.Presentation
{
    [DefaultExecutionOrder(25)]
    [DisallowMultipleComponent]
    public sealed class ContactEffectsPresentation : MonoBehaviour
    {
        private sealed class Slot
        {
            public GameObject Object; public MeshFilter Filter; public MeshRenderer Renderer;
            public readonly MaterialPropertyBlock Properties = new MaterialPropertyBlock();
            public bool Active; public double Started; public float Duration; public Vector3 Position; public bool Impact;
        }
        private readonly ContactEffectGate gate = new ContactEffectGate();
        private Slot[] slots;
        private Mesh disc, flash;
        private Material material;
        private EquipmentPresentationSettings settings;
        private bool ownsSettings;
        public int SpawnedCount { get; private set; }
        public int DroppedCount { get; private set; }
        public int ConsumedEvents => gate.AcceptedCount;
        public int PoolCapacity => slots?.Length ?? 0;
        private void Ensure()
        {
            if (slots != null) return;
            settings = EquipmentPresentationSettings.Load();
            if (settings == null) { settings = ScriptableObject.CreateInstance<EquipmentPresentationSettings>(); ownsSettings = true; }
            disc = MakeDisc(); flash = MakeFlash(); material = MakeTransparentMaterial("Motion Tennis pooled effects");
            slots = new Slot[Mathf.Clamp(settings.PoolSize,2,32)];
            for (int i = 0; i < slots.Length; i++)
            {
                var go = new GameObject("Pooled contact effect " + i,typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(transform,false); go.SetActive(false);
                var renderer = go.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
                slots[i] = new Slot { Object = go, Filter = go.GetComponent<MeshFilter>(), Renderer = renderer };
            }
        }
        public void Submit(PresentationFrame frame, SessionMode mode, bool hasRealProvider)
        {
            Ensure();
            if (frame == null || frame.Snapshot.Phase == MatchPhase.Paused) return;
            foreach (var effect in frame.ContactEffects)
            {
                if (!gate.TryAccept(frame,effect,mode,hasRealProvider)) continue;
                bool impact = effect.Kind == ContactEffectKind.RacketContact;
                if (impact ? !settings.ImpactFlash : !settings.BounceDust) continue;
                Slot free = null;
                foreach (var slot in slots) if (!slot.Active) { free = slot; break; }
                if (free == null) { DroppedCount++; continue; }
                free.Active = true; free.Started = Time.unscaledTimeAsDouble;
                free.Duration = impact ? settings.ImpactSeconds : settings.DustSeconds; free.Impact = impact;
                free.Position = CourtSpace.ToUnity(effect.PositionM);
                if (!impact) free.Position.y = settings.GroundHeightM + .006f;
                free.Filter.sharedMesh = impact ? flash : disc;
                free.Object.transform.position = free.Position; free.Object.transform.rotation = Quaternion.identity;
                free.Object.transform.localScale = Vector3.one * .04f; free.Object.SetActive(true); SpawnedCount++;
            }
        }
        public void ClearVisible(bool resetIdentities = false)
        {
            if (slots != null) foreach (var slot in slots) { slot.Active = false; if (slot.Object != null) slot.Object.SetActive(false); }
            if (resetIdentities) gate.Reset();
        }
        private void LateUpdate()
        {
            if (slots == null) return;
            foreach (var slot in slots)
            {
                if (!slot.Active) continue;
                float t = (float)((Time.unscaledTimeAsDouble - slot.Started) / Mathf.Max(.01f,slot.Duration));
                if (t >= 1) { slot.Active = false; slot.Object.SetActive(false); continue; }
                float radius = slot.Impact ? Mathf.Lerp(.11f,.24f,t) : Mathf.Lerp(.04f,.09f,t);
                slot.Object.transform.localScale = Vector3.one * radius;
                slot.Object.transform.position = slot.Position + Vector3.up * (slot.Impact ? 0 : .04f*t);
                if(slot.Impact)slot.Object.transform.rotation=Quaternion.AngleAxis(75*t,Vector3.up);
                var color = slot.Impact ? new Color(1,.98f,.70f,.80f*(1-t)) : new Color(.65f,.59f,.47f,.20f*(1-t));
                slot.Properties.SetColor("_BaseColor",color); slot.Renderer.SetPropertyBlock(slot.Properties);
            }
        }
        public static Material MakeTransparentMaterial(string label)
        {
            var template = Resources.Load<Material>("MotionTennis/Equipment/SoftEffect");
            var value = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            value.name = label; value.renderQueue = (int)RenderQueue.Transparent;
            value.SetFloat("_Surface",1); value.SetFloat("_Blend",0); value.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            value.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha); value.SetFloat("_ZWrite",0); value.SetFloat("_Cull",(float)CullMode.Off);
            value.SetFloat("_SrcBlendAlpha",(float)BlendMode.One); value.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            value.SetOverrideTag("RenderType","Transparent"); value.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            value.SetTexture("_BaseMap",Resources.Load<Texture2D>("MotionTennis/Equipment/SoftDisc"));
            return value;
        }
        public static Mesh MakeDisc()
        {
            const int count = 24; var vertices = new Vector3[count+1]; var uv = new Vector2[count+1]; var triangles = new int[count*3];
            uv[0] = new Vector2(.5f,.5f);
            for (int i = 0; i < count; i++)
            {
                float a = i*Mathf.PI*2/count; vertices[i+1] = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                uv[i+1] = new Vector2(.5f+.5f*Mathf.Cos(a),.5f+.5f*Mathf.Sin(a));
                triangles[i*3] = 0; triangles[i*3+1] = (i+1)%count+1; triangles[i*3+2] = i+1;
            }
            var mesh = new Mesh { name = "Shared soft disc", vertices = vertices, uv = uv, triangles = triangles }; mesh.RecalculateNormals(); return mesh;
        }
        private static Mesh MakeFlash()
        {
            var vertices = new Vector3[27]; var uv = new Vector2[27]; var triangles = new int[72];
            for (int plane = 0; plane < 3; plane++)
            {
                int offset = plane*9; uv[offset] = new Vector2(.5f,.5f);
                for (int i = 0; i < 8; i++)
                {
                    float a = i*Mathf.PI/4, r = i%2 == 0 ? 1 : .25f; float x = Mathf.Cos(a)*r, y = Mathf.Sin(a)*r;
                    vertices[offset+i+1] = plane == 0 ? new Vector3(x,y,0) : plane == 1 ? new Vector3(x,0,y) : new Vector3(0,x,y);
                    uv[offset+i+1] = new Vector2(.5f+x*.5f,.5f+y*.5f);
                    int t = plane*24+i*3; triangles[t] = offset; triangles[t+1] = offset+i+1; triangles[t+2] = offset+(i+1)%8+1;
                }
            }
            var mesh = new Mesh { name = "Small three-plane impact", vertices = vertices, uv = uv, triangles = triangles }; mesh.RecalculateNormals(); return mesh;
        }
        private void OnDisable() => ClearVisible();
        private void OnDestroy()
        {
            if (slots != null) foreach (var slot in slots) if (slot.Object != null) Destroy(slot.Object);
            if (disc != null) Destroy(disc); if (flash != null) Destroy(flash); if (material != null) Destroy(material);
            if (ownsSettings && settings != null) Destroy(settings);
        }
    }
}
