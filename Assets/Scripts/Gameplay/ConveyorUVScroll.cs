using UnityEngine;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Scrolls a conveyor belt material's UV offset smoothly in sync with the belt speed.
    /// Supports multi-material meshes by targeting a specific material slot index.
    /// </summary>
    public class ConveyorUVScroll : MonoBehaviour
    {
        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private int materialSlotIndex = 0;
        [SerializeField] private Vector2 uvScrollDirection = new Vector2(0f, 1f);
        [SerializeField] private float beltSpeed = 2.2f;
        [SerializeField] private float uvUnitsPerMeter = 0.55f;

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        private Material _runtimeMat;
        private Vector2 _uvOffset;

        public void Configure(Renderer rend, int slotIndex, Vector2 scrollDir, float speed, float unitsPerMeter = 0.55f)
        {
            targetRenderer = rend;
            materialSlotIndex = Mathf.Max(0, slotIndex);
            uvScrollDirection = scrollDir.sqrMagnitude > 1e-4f ? scrollDir.normalized : Vector2.up;
            beltSpeed = speed;
            uvUnitsPerMeter = unitsPerMeter;
        }

        private void Start()
        {
            if (targetRenderer == null)
            {
                targetRenderer = GetComponent<Renderer>();
            }
            if (targetRenderer == null) return;

            Material[] mats = targetRenderer.materials;
            if (mats != null && materialSlotIndex >= 0 && materialSlotIndex < mats.Length)
            {
                _runtimeMat = mats[materialSlotIndex];
            }
        }

        private void OnDestroy()
        {
            if (_runtimeMat != null)
            {
                Destroy(_runtimeMat);
                _runtimeMat = null;
            }
        }

        private void Update()
        {
            if (_runtimeMat == null) return;

            float delta = beltSpeed * uvUnitsPerMeter * Time.deltaTime;
            _uvOffset += uvScrollDirection * delta;
            _uvOffset.x %= 1f;
            _uvOffset.y %= 1f;

            if (_runtimeMat.HasProperty(BaseMapId)) _runtimeMat.SetTextureOffset(BaseMapId, _uvOffset);
            if (_runtimeMat.HasProperty(MainTexId)) _runtimeMat.SetTextureOffset(MainTexId, _uvOffset);
        }
    }
}
