using UnityEngine;

namespace PlushWorld.Core
{
    /// <summary>
    /// Helper extensions for driving ConfigurableJoint target rotations cleanly in joint space.
    /// </summary>
    public static class ConfigurableJointExtensions
    {
        /// <summary>
        /// Sets the joint's targetRotation to match a desired local rotation relative to startLocalRotation.
        /// </summary>
        public static void SetTargetRotationLocal(
            this ConfigurableJoint joint,
            Quaternion targetLocalRotation,
            Quaternion startLocalRotation)
        {
            if (joint == null) return;

            if (joint.configuredInWorldSpace)
            {
                Debug.LogWarning($"SetTargetRotationLocal called on world-space joint '{joint.name}'. Use SetTargetRotationWorld instead.", joint);
            }

            SetTargetRotationInternal(joint, targetLocalRotation, startLocalRotation, Space.Self);
        }

        /// <summary>
        /// Sets the joint's targetRotation to match a desired world rotation relative to startWorldRotation.
        /// Intended for root upright/stabilizer joints configured in world space.
        /// </summary>
        public static void SetTargetRotationWorld(
            this ConfigurableJoint joint,
            Quaternion targetWorldRotation,
            Quaternion startWorldRotation)
        {
            if (joint == null) return;

            if (!joint.configuredInWorldSpace)
            {
                Debug.LogWarning($"SetTargetRotationWorld called on local-space joint '{joint.name}'. Use SetTargetRotationLocal instead.", joint);
            }

            SetTargetRotationInternal(joint, targetWorldRotation, startWorldRotation, Space.World);
        }

        private static void SetTargetRotationInternal(
            ConfigurableJoint joint,
            Quaternion targetRotation,
            Quaternion startRotation,
            Space space)
        {
            Vector3 right = joint.axis.sqrMagnitude > 1e-6f ? joint.axis.normalized : Vector3.right;
            Vector3 forward = Vector3.Cross(right, joint.secondaryAxis);
            if (forward.sqrMagnitude < 1e-6f)
            {
                forward = Vector3.forward;
            }
            else
            {
                forward.Normalize();
            }

            Vector3 up = Vector3.Cross(forward, right).normalized;
            Quaternion worldToJointSpace = Quaternion.LookRotation(forward, up);

            Quaternion resultRotation = Quaternion.Inverse(worldToJointSpace);
            if (space == Space.World)
            {
                resultRotation *= startRotation * Quaternion.Inverse(targetRotation);
            }
            else
            {
                resultRotation *= Quaternion.Inverse(targetRotation) * startRotation;
            }

            resultRotation *= worldToJointSpace;
            joint.targetRotation = resultRotation;
        }
    }
}
