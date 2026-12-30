using Unity.Netcode;
using UnityEngine;
using PlushWorld.Combat;
using PlushWorld.Health;
using PlushWorld.Ragdoll;

namespace PlushWorld.Networking
{
    /// <summary>
    /// Server-authoritative Active Ragdoll pose replication.
    /// Server simulates PhysX and streams 30 Hz bone snapshots; clients switch Rigidbodies
    /// to kinematic and smoothly interpolate the 14 bones.
    /// </summary>
    [RequireComponent(typeof(ActiveRagdollController))]
    public class NetworkRagdollSync : NetworkBehaviour
    {
        [SerializeField, Range(10f, 60f)] private float sendRateHz = 30f;
        [SerializeField, Min(5f)] private float clientInterpolationSpeed = 24f;

        private static readonly BodyPartType[] ChildBoneOrder =
        {
            BodyPartType.Spine,
            BodyPartType.Chest,
            BodyPartType.Neck,
            BodyPartType.Head,
            BodyPartType.UpperArmL,
            BodyPartType.LowerArmL,
            BodyPartType.UpperArmR,
            BodyPartType.LowerArmR,
            BodyPartType.UpperLegL,
            BodyPartType.LowerLegL,
            BodyPartType.UpperLegR,
            BodyPartType.LowerLegR,
            BodyPartType.Tail
        };

        private ActiveRagdollController _ragdoll;
        private Transform _hipsTransform;
        private readonly Transform[] _childBones = new Transform[13];

        private float _sendAccumulator;
        private bool _hasSnapshot;
        private RagdollPoseSnapshot _targetSnapshot;

        private void Awake()
        {
            _ragdoll = GetComponent<ActiveRagdollController>();
            CacheBoneTransforms();
        }

        private void CacheBoneTransforms()
        {
            if (_ragdoll == null) return;

            if (_ragdoll.TryGetBone(BodyPartType.Hips, out RagdollBone hips))
            {
                _hipsTransform = hips.transform;
            }
            else if (_ragdoll.HipsRb != null)
            {
                _hipsTransform = _ragdoll.HipsRb.transform;
            }
            else
            {
                _hipsTransform = transform.Find("Gira_Armature/Hips");
            }

            for (int i = 0; i < ChildBoneOrder.Length; i++)
            {
                if (_ragdoll.TryGetBone(ChildBoneOrder[i], out RagdollBone bone))
                {
                    _childBones[i] = bone.transform;
                }
            }
        }

        public override void OnNetworkSpawn()
        {
            CacheBoneTransforms();

            if (!IsServer)
            {
                DisableLocalPhysicsSimulation();
            }
        }

        private void DisableLocalPhysicsSimulation()
        {
            if (TryGetComponent(out PlushLocomotion loco)) loco.enabled = false;
            if (TryGetComponent(out CombatSystem combat)) combat.enabled = false;
            if (TryGetComponent(out GrabSystem grab)) grab.enabled = false;
            if (TryGetComponent(out PlayerGrabController propGrab)) propGrab.enabled = false;
            if (TryGetComponent(out ActiveRagdollController ctrl)) ctrl.enabled = false;
            if (TryGetComponent(out HealthSystem health)) health.enabled = false;

            foreach (HitboxDetector detector in GetComponentsInChildren<HitboxDetector>(true))
            {
                detector.enabled = false;
            }

            foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>(true))
            {
                rb.isKinematic = true;
                rb.detectCollisions = false;
            }

            foreach (ConfigurableJoint joint in GetComponentsInChildren<ConfigurableJoint>(true))
            {
                Destroy(joint);
            }
        }

        private bool IsNetworkActive =>
            IsSpawned && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        public void ForceImmediateSnapshot()
        {
            if (!IsNetworkActive || !IsServer || _hipsTransform == null) return;
            SnapPoseRpc(BuildCurrentSnapshot());
        }

        private RagdollPoseSnapshot BuildCurrentSnapshot()
        {
            RagdollPoseSnapshot snapshot = new RagdollPoseSnapshot
            {
                hipsPos = _hipsTransform.position,
                hipsRot = _hipsTransform.rotation
            };

            for (int i = 0; i < _childBones.Length; i++)
            {
                Transform t = _childBones[i];
                snapshot.SetBoneRot(i, t != null ? t.localRotation : Quaternion.identity);
            }

            return snapshot;
        }

        private void ApplySnapshotImmediate(in RagdollPoseSnapshot snapshot)
        {
            if (_hipsTransform == null) return;

            _hipsTransform.SetPositionAndRotation(snapshot.hipsPos, snapshot.hipsRot);
            for (int i = 0; i < _childBones.Length; i++)
            {
                if (_childBones[i] != null)
                {
                    _childBones[i].localRotation = snapshot.GetBoneRot(i);
                }
            }
        }

        private void FixedUpdate()
        {
            if (!IsNetworkActive || !IsServer || _hipsTransform == null) return;

            _sendAccumulator += Time.fixedDeltaTime;
            float interval = 1f / Mathf.Max(1f, sendRateHz);
            if (_sendAccumulator < interval) return;
            _sendAccumulator -= interval;

            SendPoseSnapshotRpc(BuildCurrentSnapshot());
        }

        private void Update()
        {
            if (!IsSpawned || IsServer || !_hasSnapshot || _hipsTransform == null) return;

            float t = Mathf.Clamp01(Time.deltaTime * clientInterpolationSpeed);
            _hipsTransform.position = Vector3.Lerp(_hipsTransform.position, _targetSnapshot.hipsPos, t);
            _hipsTransform.rotation = Quaternion.Slerp(_hipsTransform.rotation, _targetSnapshot.hipsRot, t);

            for (int i = 0; i < _childBones.Length; i++)
            {
                Transform bone = _childBones[i];
                if (bone != null)
                {
                    bone.localRotation = Quaternion.Slerp(bone.localRotation, _targetSnapshot.GetBoneRot(i), t);
                }
            }
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        private void SendPoseSnapshotRpc(RagdollPoseSnapshot snapshot)
        {
            if (!_hasSnapshot)
            {
                ApplySnapshotImmediate(snapshot);
            }

            _targetSnapshot = snapshot;
            _hasSnapshot = true;
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Reliable)]
        private void SnapPoseRpc(RagdollPoseSnapshot snapshot)
        {
            ApplySnapshotImmediate(snapshot);
            _targetSnapshot = snapshot;
            _hasSnapshot = true;
        }
    }
}
