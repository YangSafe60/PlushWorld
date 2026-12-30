using System;
using UnityEngine;

namespace PlushWorld.Ragdoll
{
    /// <summary>
    /// Lightweight, collider-free secondary bone spring-damper animation for floppy bunny ears,
    /// elephant fan ears & trunk, and dino tail tips. Drives pure visual follow-through in LateUpdate
    /// so secondary parts bounce organically without snagging on walls or affecting core ragdoll physics.
    /// </summary>
    public class PlushSecondaryBoneJiggle : MonoBehaviour
    {
        [Serializable]
        public class SecondaryBoneSpec
        {
            public Transform bone;
            [Range(2f, 40f)] public float stiffness = 14f;
            [Range(1f, 18f)] public float damping = 5.5f;
            [Range(0.2f, 6f)] public float inertiaGain = 2.0f;
            [Range(4f, 38f)] public float maxAngleDegrees = 24f;
        }

        [SerializeField] private SecondaryBoneSpec[] secondaryBones = Array.Empty<SecondaryBoneSpec>();

        private struct RuntimeState
        {
            public Quaternion restLocalRot;
            public Vector3 prevWorldPos;
            public Vector3 angularOffset; // local euler spring state (deg)
            public Vector3 angularVel;
            public bool initialized;
        }

        private RuntimeState[] _states;

        public void Configure(SecondaryBoneSpec[] specs)
        {
            secondaryBones = specs ?? Array.Empty<SecondaryBoneSpec>();
            InitializeStates();
        }

        private void Awake()
        {
            InitializeStates();
        }

        private void OnEnable()
        {
            InitializeStates();
        }

        private void InitializeStates()
        {
            if (secondaryBones == null)
            {
                _states = Array.Empty<RuntimeState>();
                return;
            }

            _states = new RuntimeState[secondaryBones.Length];
            for (int i = 0; i < secondaryBones.Length; i++)
            {
                Transform b = secondaryBones[i]?.bone;
                if (b == null) continue;
                _states[i] = new RuntimeState
                {
                    restLocalRot = b.localRotation,
                    prevWorldPos = b.position,
                    angularOffset = Vector3.zero,
                    angularVel = Vector3.zero,
                    initialized = true
                };
            }
        }

        private void LateUpdate()
        {
            if (secondaryBones == null || _states == null || _states.Length != secondaryBones.Length) return;

            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.033f);
            for (int i = 0; i < secondaryBones.Length; i++)
            {
                SecondaryBoneSpec spec = secondaryBones[i];
                if (spec == null || spec.bone == null || !_states[i].initialized) continue;

                Transform bone = spec.bone;
                Transform parent = bone.parent;
                if (parent == null) continue;

                Vector3 worldPos = bone.position;
                Vector3 worldVel = (worldPos - _states[i].prevWorldPos) / dt;
                _states[i].prevWorldPos = worldPos;

                // Convert parent motion into bone-parent local space to drive opposite trailing inertia
                Vector3 localVel = parent.InverseTransformDirection(worldVel);
                localVel = Vector3.ClampMagnitude(localVel, 8f);

                // Spring-damper ODE toward rest pose with velocity-induced trailing sway
                Vector3 targetLagDeg = new Vector3(
                    Mathf.Clamp(-localVel.y * spec.inertiaGain * 6.5f - localVel.z * spec.inertiaGain * 4.5f, -spec.maxAngleDegrees, spec.maxAngleDegrees),
                    Mathf.Clamp(localVel.x * spec.inertiaGain * 3.5f, -spec.maxAngleDegrees * 0.7f, spec.maxAngleDegrees * 0.7f),
                    Mathf.Clamp(localVel.x * spec.inertiaGain * 6.0f, -spec.maxAngleDegrees, spec.maxAngleDegrees)
                );

                Vector3 acc = (targetLagDeg - _states[i].angularOffset) * (spec.stiffness * 6f)
                              - _states[i].angularVel * spec.damping;
                _states[i].angularVel += acc * dt;
                _states[i].angularOffset += _states[i].angularVel * dt;
                _states[i].angularOffset = Vector3.ClampMagnitude(_states[i].angularOffset, spec.maxAngleDegrees);

                bone.localRotation = _states[i].restLocalRot * Quaternion.Euler(_states[i].angularOffset);
            }
        }
    }
}
