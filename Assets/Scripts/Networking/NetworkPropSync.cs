using Unity.Netcode;
using UnityEngine;

namespace PlushWorld.Networking
{
    /// <summary>
    /// Synchronizes server-simulated grabbable physics props (e.g. crates) to non-server clients.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class NetworkPropSync : NetworkBehaviour
    {
        [SerializeField, Range(10f, 30f)] private float sendRateHz = 20f;
        [SerializeField, Min(5f)] private float interpolationSpeed = 20f;

        private Rigidbody _rb;
        private Vector3 _initialPos;
        private Quaternion _initialRot;

        private float _sendAccumulator;
        private bool _hasSnapshot;
        private Vector3 _targetPos;
        private Quaternion _targetRot;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _initialPos = transform.position;
            _initialRot = transform.rotation;
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer && _rb != null)
            {
                _rb.isKinematic = true;
            }
        }

        private bool IsNetworkActive =>
            IsSpawned && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        public void ResetToInitialTransform()
        {
            if (!IsServer) return;

            if (_rb != null && !_rb.isKinematic)
            {
#if UNITY_6000_0_OR_NEWER
                _rb.linearVelocity = Vector3.zero;
#else
                _rb.velocity = Vector3.zero;
#endif
                _rb.angularVelocity = Vector3.zero;
            }
            transform.SetPositionAndRotation(_initialPos, _initialRot);
            if (IsNetworkActive)
            {
                SyncPropRpc(_initialPos, _initialRot);
            }
        }

        private void FixedUpdate()
        {
            if (!IsNetworkActive || !IsServer) return;

            _sendAccumulator += Time.fixedDeltaTime;
            float interval = 1f / Mathf.Max(1f, sendRateHz);
            if (_sendAccumulator < interval) return;
            _sendAccumulator -= interval;

            SyncPropRpc(transform.position, transform.rotation);
        }

        private void Update()
        {
            if (!IsSpawned || IsServer || !_hasSnapshot) return;

            float t = Mathf.Clamp01(Time.deltaTime * interpolationSpeed);
            transform.position = Vector3.Lerp(transform.position, _targetPos, t);
            transform.rotation = Quaternion.Slerp(transform.rotation, _targetRot, t);
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        private void SyncPropRpc(Vector3 pos, Quaternion rot)
        {
            if (!_hasSnapshot)
            {
                transform.SetPositionAndRotation(pos, rot);
            }
            _targetPos = pos;
            _targetRot = rot;
            _hasSnapshot = true;
        }
    }
}
