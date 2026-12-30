using System;
using System.Collections.Generic;
using UnityEngine;
using PlushWorld.Combat;
using PlushWorld.Input;
using PlushWorld.Ragdoll;

namespace PlushWorld.Health
{
    /// <summary>
    /// Manages Gang Beasts / Party Animals style hidden health (0-100%), progressive knockouts
    /// every accumulated damage threshold, escalating unconscious duration, button-mash wake-up boost,
    /// and automatic recovery back into Active Ragdoll state.
    /// </summary>
    [RequireComponent(typeof(ActiveRagdollController))]
    public class HealthSystem : MonoBehaviour
    {
        [Header("Identity & HUD")]
        [SerializeField] private string displayName = "Gira";
        [SerializeField] private Color uiColor = new Color(0.96f, 0.78f, 0.28f, 1f);

        [Header("Health & Hit Protection")]
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0.05f)] private float defaultInvulnerabilityDuration = 0.35f;
        [SerializeField, Min(0f)] private float staggerDamageThreshold = 15f;
        [SerializeField, Min(0.05f)] private float staggerDuration = 0.35f;

        [Header("Knockout & Wake-Up Loop (Gang Beasts Style)")]
        [SerializeField, Min(5f)] private float knockoutThresholdPercent = 30f;
        [SerializeField, Min(0.5f)] private float baseKnockoutDuration = 2.5f;
        [SerializeField, Min(0f)] private float knockoutEscalationPerKO = 1.0f;
        [SerializeField, Min(1f)] private float maxKnockoutDuration = 6.0f;
        [SerializeField, Min(0f)] private float wakeUpInvulnerability = 0.85f;
        [SerializeField, Min(0f)] private float wakeUpMashBoost = 0.12f;

        private ActiveRagdollController _ragdoll;
        private PlushInputHandler _input;
        private readonly Dictionary<int, int> _lastHitAttackIdByAttacker = new Dictionary<int, int>();

        private float _invulnerableUntil = -10f;
        private float _staggerUntil = -10f;
        private float _wakeUpAt = -1f;
        private float _damageSinceLastKO;
        private bool _damageEnabled = true;
        private bool _quickLobbyWakeup;

        public string DisplayName => displayName;
        public Color UiColor => uiColor;
        public float MaxHealth => maxHealth;
        public float CurrentHealth { get; private set; }
        public float HealthNormalized => maxHealth > 0f ? Mathf.Clamp01(CurrentHealth / maxHealth) : 0f;
        public bool IsKnockedOut { get; private set; }
        public bool IsInvulnerable => Time.time < _invulnerableUntil;
        public int KnockoutCount { get; private set; }

        public event Action<float, float> OnHealthChanged;
        public event Action<AttackHitInfo, float> OnDamaged;
        public event Action OnKnockedOut;
        public event Action OnRevived;

        private void Awake()
        {
            _ragdoll = GetComponent<ActiveRagdollController>();
            _input = GetComponent<PlushInputHandler>();
            CurrentHealth = maxHealth;
            IsKnockedOut = false;
        }

        private void OnEnable()
        {
            if (_input != null)
            {
                _input.OnJumpPressed += HandleMashInput;
            }
        }

        private void OnDisable()
        {
            if (_input != null)
            {
                _input.OnJumpPressed -= HandleMashInput;
            }
        }

        public void ConfigureIdentity(string fighterName, Color color)
        {
            displayName = fighterName;
            uiColor = color;
        }

        public void SetDamageEnabled(bool enabled)
        {
            _damageEnabled = enabled;
            if (!enabled && IsKnockedOut)
            {
                Revive();
            }
        }

        public void SetQuickLobbyWakeup(bool enabled)
        {
            _quickLobbyWakeup = enabled;
        }

        private void HandleMashInput()
        {
            if (IsKnockedOut && _wakeUpAt > Time.time && wakeUpMashBoost > 0f)
            {
                _wakeUpAt -= wakeUpMashBoost;
            }
        }

        private void Update()
        {
            if (_ragdoll == null) return;

            if (!IsKnockedOut && _ragdoll.CurrentState == RagdollState.Staggered && Time.time >= _staggerUntil)
            {
                _ragdoll.SetState(RagdollState.Active);
            }

            if (IsKnockedOut && _wakeUpAt > 0f && Time.time >= _wakeUpAt)
            {
                WakeUp();
            }
        }

        public bool TryApplyDamage(AttackHitInfo hitInfo)
        {
            if (!_damageEnabled || IsKnockedOut || hitInfo.attackData == null) return false;
            if (hitInfo.attackerRoot == gameObject) return false;
            if (Time.time < _invulnerableUntil) return false;

            if (hitInfo.attackerRoot != null && hitInfo.attackInstanceId > 0)
            {
                int attackerId = hitInfo.attackerRoot.GetInstanceID();
                if (_lastHitAttackIdByAttacker.TryGetValue(attackerId, out int lastAttackId) &&
                    lastAttackId == hitInfo.attackInstanceId)
                {
                    return false;
                }
                _lastHitAttackIdByAttacker[attackerId] = hitInfo.attackInstanceId;
            }

            float damage = Mathf.Max(0f, hitInfo.attackData.damagePercent);
            if (damage <= 0f) return false;

            CurrentHealth = Mathf.Clamp(CurrentHealth - damage, 0f, maxHealth);
            _damageSinceLastKO += damage;

            float iFrameDuration = Mathf.Max(defaultInvulnerabilityDuration, hitInfo.attackData.hitInvulnerabilityDuration);
            _invulnerableUntil = Time.time + iFrameDuration;

            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            OnDamaged?.Invoke(hitInfo, damage);

            if (_damageSinceLastKO >= knockoutThresholdPercent || CurrentHealth <= 0f)
            {
                TriggerKnockOut();
            }
            else if (damage >= staggerDamageThreshold && _ragdoll != null)
            {
                _staggerUntil = Time.time + staggerDuration;
                _ragdoll.SetState(RagdollState.Staggered);
            }

            return true;
        }

        public void ApplyEnvironmentalDamage(float damagePercent, float forcedKnockoutDuration = 0f)
        {
            if (!_damageEnabled || damagePercent <= 0f) return;

            CurrentHealth = Mathf.Clamp(CurrentHealth - damagePercent, 0f, maxHealth);
            _damageSinceLastKO += damagePercent;
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

            if (forcedKnockoutDuration > 0f)
            {
                IsKnockedOut = true;
                _damageSinceLastKO = 0f;
                _staggerUntil = -10f;
                KnockoutCount++;
                _wakeUpAt = Time.time + forcedKnockoutDuration;

                if (_ragdoll != null)
                {
                    _ragdoll.SetState(RagdollState.KnockedOut);
                }
                OnKnockedOut?.Invoke();
            }
            else if (_damageSinceLastKO >= knockoutThresholdPercent || CurrentHealth <= 0f)
            {
                TriggerKnockOut();
            }
        }

        public void WakeUp()
        {
            IsKnockedOut = false;
            _wakeUpAt = -1f;
            _staggerUntil = -10f;

            if (CurrentHealth <= 0f)
            {
                CurrentHealth = maxHealth;
            }

            _invulnerableUntil = Time.time + wakeUpInvulnerability;

            if (_ragdoll != null)
            {
                _ragdoll.SetState(RagdollState.Active);
            }

            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            OnRevived?.Invoke();
        }

        public void Revive()
        {
            KnockoutCount = 0;
            _damageSinceLastKO = 0f;
            CurrentHealth = maxHealth;
            _lastHitAttackIdByAttacker.Clear();
            WakeUp();
            _invulnerableUntil = 0f;
        }

        private void TriggerKnockOut()
        {
            IsKnockedOut = true;
            _damageSinceLastKO = 0f;
            _staggerUntil = -10f;
            KnockoutCount++;

            float duration = _quickLobbyWakeup
                ? 1.5f
                : Mathf.Min(maxKnockoutDuration, baseKnockoutDuration + (KnockoutCount - 1) * knockoutEscalationPerKO);
            _wakeUpAt = Time.time + duration;

            if (_ragdoll != null)
            {
                _ragdoll.SetState(RagdollState.KnockedOut);
            }

            OnKnockedOut?.Invoke();
        }
    }
}
