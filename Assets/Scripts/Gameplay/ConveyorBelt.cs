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
        [SerializeField, Min(0.1f)] private float beltSpeed = 1.45f;
        [SerializeField, Min(0.5f)] private float pushAcceleration = 18f;

        [Header("Curved Belt Arc Mode")]
        [SerializeField] private bool isCurvedBelt = false;
        [SerializeField] private Vector3 curveCenterWorld = Vector3.zero;
        [SerializeField, Min(0.2f)] private float curveTargetRadius = 1.5f;
        [SerializeField] private bool curveClockwise = true;
        [SerializeField, Min(0f)] private float curveCenteringAcceleration = 6.5f;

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
            isCurvedBelt = false;
            localBeltDirection = localDir.sqrMagnitude > 1e-4f ? localDir.normalized : Vector3.right;
            beltSpeed = speed;
            beltRenderer = targetRenderer;
            uvScrollDirection = scrollDir;
        }

        public void ConfigureCurve(Vector3 worldArcCenter, float targetRadius, bool clockwise, float speed)
        {
            isCurvedBelt = true;
            curveCenterWorld = worldArcCenter;
            curveTargetRadius = Mathf.Max(0.2f, targetRadius);
            curveClockwise = clockwise;
            beltSpeed = speed;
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

            // Stop pushing any plushie or cardboard box while a player is lifting/carrying it
            if (rb.TryGetComponent(out GrabbableObject grabbable) && grabbable.IsCurrentlyGrabbed) return;

            Vector3 worldDir;
            Vector3 centeringForce = Vector3.zero;

            if (isCurvedBelt)
            {
                Vector3 radial = rb.worldCenterOfMass - curveCenterWorld;
                radial.y = 0f;
                float dist = radial.magnitude;
                if (dist > 0.05f)
                {
                    Vector3 radialDir = radial / dist;
                    // Unity uses a left-handed cross product (+X right, +Y up, +Z forward):
                    // Looking down from +Y, Cross(up, radial) points CLOCKWISE, and Cross(radial, up) points CCW!
                    worldDir = curveClockwise
                        ? Vector3.Cross(Vector3.up, radialDir).normalized
                        : Vector3.Cross(radialDir, Vector3.up).normalized;

                    // Gently guide props toward centerline radius so they smoothly hug the 90-deg curve
                    float radiusErr = curveTargetRadius - dist;
                    centeringForce = radialDir * Mathf.Clamp(radiusErr * curveCenteringAcceleration, -8f, 8f);
                }
                else
                {
                    worldDir = transform.TransformDirection(localBeltDirection).normalized;
                }
            }
            else
            {
                worldDir = transform.TransformDirection(localBeltDirection).normalized;
            }

#if UNITY_6000_0_OR_NEWER
            float currentAlong = Vector3.Dot(rb.linearVelocity, worldDir);
#else
            float currentAlong = Vector3.Dot(rb.velocity, worldDir);
#endif
            if (currentAlong < beltSpeed)
            {
                float neededAccel = (beltSpeed - currentAlong) / Mathf.Max(Time.fixedDeltaTime, 0.001f);
                float accel = Mathf.Min(pushAcceleration, neededAccel);
                rb.AddForce(worldDir * accel + centeringForce, ForceMode.Acceleration);
            }
            else if (centeringForce.sqrMagnitude > 0.01f)
            {
                rb.AddForce(centeringForce, ForceMode.Acceleration);
            }
        }
    }
}
