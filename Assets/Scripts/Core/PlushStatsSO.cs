using UnityEngine;

namespace PlushWorld.Core
{
    /// <summary>
    /// Tuning parameters for an Active Ragdoll plushie character.
    /// Shared via ScriptableObject so each plushie archetype can customize weight, bounciness, and gait.
    /// </summary>
    [CreateAssetMenu(fileName = "NewPlushStats", menuName = "PlushWorld/Plush Stats")]
    public class PlushStatsSO : ScriptableObject
    {
        [Header("Locomotion (8-Direction Movement)")]
        [Min(0.5f)] public float walkSpeed = 4.6f;
        [Min(0.5f)] public float runSpeed = 7.4f;
        [Min(1f)] public float groundAcceleration = 34f;
        [Range(0f, 1f)] public float airControlMultiplier = 0.4f;
        [Min(1f)] public float turnSpeed = 10f;
        [Min(1f)] public float jumpImpulse = 4.8f;
        [Min(0.05f)] public float jumpSuspendStandingTime = 0.24f;
        [Min(0f)] public float coyoteTime = 0.14f;
        [Min(0f)] public float jumpBufferTime = 0.14f;

        [Header("Standing & Upright Balance")]
        [Min(0.05f)] public float targetHipHeight = 0.29f;
        [Min(0f)] public float hipHeightSpring = 520f;
        [Min(0f)] public float hipHeightDamper = 45f;
        [Min(0f)] public float uprightSpring = 2200f;
        [Min(0f)] public float uprightDamper = 160f;
        [Min(0.05f)] public float groundCheckRadius = 0.18f;
        [Min(0.05f)] public float groundCheckDistance = 0.40f;

        [Header("Upright Head/Chest Assist (Anti-Slouch)")]
        [Range(0f, 1.2f)] public float headUpwardAssist = 0.78f;
        [Range(0f, 1.0f)] public float chestUpwardAssist = 0.45f;
        [Min(0f)] public float headUprightTorque = 32f;

        [Header("Joint Slerp Drives")]
        [Min(0f)] public float spineSpring = 680f;
        [Min(0f)] public float spineDamper = 48f;
        [Min(0f)] public float neckHeadSpring = 540f;
        [Min(0f)] public float neckHeadDamper = 42f;
        [Min(0f)] public float armSpring = 220f;
        [Min(0f)] public float armDamper = 18f;
        [Min(0f)] public float legSpring = 440f;
        [Min(0f)] public float legDamper = 34f;
        [Min(0f)] public float tailSpring = 30f;
        [Min(0f)] public float tailDamper = 3.5f;

        [Header("Procedural Plush Gait")]
        [Range(0f, 80f)] public float idleArmDropAngle = 52f;
        [Min(0.5f)] public float strideFrequency = 2.6f;
        [Range(0f, 75f)] public float legSwingAngle = 42f;
        [Range(0f, 75f)] public float armSwingAngle = 35f;
        [Range(0f, 25f)] public float waddleRollAngle = 8f;

        [Header("Dodge Roll")]
        [Min(1f)] public float dodgeImpulse = 7.8f;
        [Min(0f)] public float dodgeUpwardHop = 2.6f;
        [Min(0f)] public float dodgeSpinTorque = 42f;
        [Min(0.15f)] public float dodgeDuration = 0.55f;
        [Min(0.2f)] public float dodgeCooldown = 1.15f;

        public void ApplyBalancedDefaults()
        {
            walkSpeed = 4.6f;
            runSpeed = 7.4f;
            groundAcceleration = 34f;
            airControlMultiplier = 0.4f;
            turnSpeed = 10f;
            jumpImpulse = 4.8f;
            jumpSuspendStandingTime = 0.24f;
            coyoteTime = 0.14f;
            jumpBufferTime = 0.14f;

            targetHipHeight = 0.29f;
            hipHeightSpring = 520f;
            hipHeightDamper = 45f;
            uprightSpring = 2200f;
            uprightDamper = 160f;
            groundCheckRadius = 0.18f;
            groundCheckDistance = 0.40f;

            headUpwardAssist = 0.78f;
            chestUpwardAssist = 0.45f;
            headUprightTorque = 32f;

            spineSpring = 680f;
            spineDamper = 48f;
            neckHeadSpring = 540f;
            neckHeadDamper = 42f;
            armSpring = 220f;
            armDamper = 18f;
            legSpring = 440f;
            legDamper = 34f;
            tailSpring = 30f;
            tailDamper = 3.5f;

            idleArmDropAngle = 52f;
            strideFrequency = 2.6f;
            legSwingAngle = 42f;
            armSwingAngle = 35f;
            waddleRollAngle = 8f;

            dodgeImpulse = 7.8f;
            dodgeUpwardHop = 2.6f;
            dodgeSpinTorque = 42f;
            dodgeDuration = 0.55f;
            dodgeCooldown = 1.15f;
        }
    }
}
