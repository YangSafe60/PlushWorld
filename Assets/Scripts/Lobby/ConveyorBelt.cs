using Unity.Netcode;
using UnityEngine;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Industrial conveyor belt that scrolls its surface texture visually on all clients
    /// and smoothly pushes Rigidbodies along the belt direction on the Server/Host.
    /// </summary>
    public class ConveyorBelt : MonoBehaviour
    {
        [Header("Belt Physics")]
        [SerializeField] private Vector3 localBeltDirection = Vector3.right;
        [SerializeField, Min(0.1f)] private float beltSpeed = 2.2f;
        [SerializeField, Min(0.5f)] private float pushAcceleration = 16f;

        [Header("Visual Scroll")]
        [SerializeField] private Renderer beltRenderer;
        [SerializeField] private Vector2 uvScrollDirection = new Vector2(0f, 1f);
        [SerializeField] private float uvScrollSpeed = 0.55f;

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        private Material _runtimeMat;
        private Vector2 _uvOffset;

        private bool CanSimulatePhysics =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        public void Configure(Vector3 localDir, float speed, Renderer targetRenderer, Vector2 scrollDir)
        {
            localBeltDirection = localDir.sqrMagnitude > 1e-4f ? localDir.normalized : Vector3.right;
            beltSpeed = speed;
            beltRenderer = targetRenderer;
            uvScrollDirection = scrollDir;
        }

        private void Start()
        {
            if (beltRenderer != null)
            {
                _runtimeMat = beltRenderer.material;
            }
        }

        private void OnDestroy()
        {
            if (_runtimeMat != null)
            {
                Destroy(_runtimeMat);
            }
        }

        private void Update()
        {
            if (_runtimeMat == null) return;

            _uvOffset += uvScrollDirection * (uvScrollSpeed * Time.deltaTime);
            _uvOffset.x %= 1f;
            _uvOffset.y %= 1f;

            if (_runtimeMat.HasProperty(BaseMapId)) _runtimeMat.SetTextureOffset(BaseMapId, _uvOffset);
            if (_runtimeMat.HasProperty(MainTexId)) _runtimeMat.SetTextureOffset(MainTexId, _uvOffset);
        }

        private void OnTriggerStay(Collider other)
        {
            if (!CanSimulatePhysics) return;

            Rigidbody rb = other.attachedRigidbody;
            if (rb == null || rb.isKinematic) return;

            Vector3 worldDir = transform.TransformDirection(localBeltDirection).normalized;
#if UNITY_6000_0_OR_NEWER
            float currentAlong = Vector3.Dot(rb.linearVelocity, worldDir);
#else
            float currentAlong = Vector3.Dot(rb.velocity, worldDir);
#endif
            if (currentAlong < beltSpeed)
            {
                float neededAccel = (beltSpeed - currentAlong) / Mathf.Max(Time.fixedDeltaTime, 0.001f);
                float accel = Mathf.Min(pushAcceleration, neededAccel);
                rb.AddForce(worldDir * accel, ForceMode.Acceleration);
            }
        }
    }
}
