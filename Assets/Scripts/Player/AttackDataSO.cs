using UnityEngine;

namespace PlushWorld.Core
{
    public enum AttackType
    {
        PunchLeft,
        PunchRight,
        Kick,
        Headbutt
    }

    /// <summary>
    /// Configurable parameters for a single physical plushie attack (timings, impulses, knockback, and damage %).
    /// </summary>
    [CreateAssetMenu(fileName = "NewAttackData", menuName = "PlushWorld/Attack Data")]
    public class AttackDataSO : ScriptableObject
    {
        public AttackType attackType = AttackType.PunchLeft;

        [Header("Damage & Hit Protection (Phase 3 Ready)")]
        [Range(0f, 100f)] public float damagePercent = 10f;
        [Min(0.1f)] public float minImpactSpeed = 1.6f;
        [Min(0.05f)] public float hitInvulnerabilityDuration = 0.35f;

        [Header("Phase Timings (Seconds)")]
        [Min(0.02f)] public float windupDuration = 0.09f;
        [Min(0.05f)] public float activeDuration = 0.18f;
        [Min(0.05f)] public float recoveryDuration = 0.16f;
        [Min(0.05f)] public float cooldown = 0.42f;

        [Header("Physics Impulses")]
        [Min(0f)] public float limbImpulse = 14f;
        [Min(0f)] public float bodyLungeImpulse = 2.4f;
        [Min(0f)] public float knockbackImpulse = 16f;
        [Min(0f)] public float upwardKnockback = 4.5f;

        public void ConfigureDefaults(AttackType type)
        {
            attackType = type;
            switch (type)
            {
                case AttackType.PunchLeft:
                case AttackType.PunchRight:
                    damagePercent = 10f;
                    minImpactSpeed = 1.4f;
                    hitInvulnerabilityDuration = 0.35f;
                    windupDuration = 0.08f;
                    activeDuration = 0.18f;
                    recoveryDuration = 0.15f;
                    cooldown = 0.38f;
                    limbImpulse = 15f;
                    bodyLungeImpulse = 2.2f;
                    knockbackImpulse = 14f;
                    upwardKnockback = 4.0f;
                    break;

                case AttackType.Kick:
                    damagePercent = 15f;
                    minImpactSpeed = 1.6f;
                    hitInvulnerabilityDuration = 0.40f;
                    windupDuration = 0.11f;
                    activeDuration = 0.22f;
                    recoveryDuration = 0.20f;
                    cooldown = 0.55f;
                    limbImpulse = 17f;
                    bodyLungeImpulse = 2.8f;
                    knockbackImpulse = 20f;
                    upwardKnockback = 6.5f;
                    break;

                case AttackType.Headbutt:
                    damagePercent = 20f;
                    minImpactSpeed = 1.8f;
                    hitInvulnerabilityDuration = 0.45f;
                    windupDuration = 0.13f;
                    activeDuration = 0.20f;
                    recoveryDuration = 0.24f;
                    cooldown = 0.72f;
                    limbImpulse = 16f;
                    bodyLungeImpulse = 5.0f;
                    knockbackImpulse = 24f;
                    upwardKnockback = 7.5f;
                    break;
            }
        }
    }
}
