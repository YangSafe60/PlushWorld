using System;
using System.Collections.Generic;
using UnityEngine;
using PlushWorld.Audio;
using PlushWorld.Core;
using PlushWorld.Input;
using PlushWorld.Ragdoll;

namespace PlushWorld.Combat
{
    /// <summary>
    /// Executes physical Active Ragdoll attacks (left/right punch, kick, headbutt) with windup,
    /// active strike impulse + hitbox window, recovery, and per-attack cooldowns.
    /// </summary>
    [RequireComponent(typeof(ActiveRagdollController))]
    [RequireComponent(typeof(PlushInputHandler))]
    public class CombatSystem : MonoBehaviour
    {
        private enum AttackPhase
        {
            None,
            Windup,
            Active,
            Recovery
        }

        [Header("Attack Configurations")]
        [SerializeField] private AttackDataSO punchLeftData;
        [SerializeField] private AttackDataSO punchRightData;
        [SerializeField] private AttackDataSO kickData;
        [SerializeField] private AttackDataSO headbuttData;

        private ActiveRagdollController _ragdoll;
        private PlushInputHandler _input;
        private PlushLocomotion _locomotion;
        private GrabSystem _grab;

        private readonly Dictionary<BodyPartType, HitboxDetector> _detectors = new Dictionary<BodyPartType, HitboxDetector>();
        private readonly Dictionary<AttackType, float> _cooldownEndTimes = new Dictionary<AttackType, float>();
        private readonly HashSet<BodyPartType> _controlledParts = new HashSet<BodyPartType>();

        private AttackDataSO _currentAttack;
        private AttackPhase _currentPhase = AttackPhase.None;
        private float _phaseElapsed;
        private int _nextAttackInstanceId;
        private Vector3 _strikeDirection = Vector3.forward;

        public bool IsAttacking => _currentPhase != AttackPhase.None;
        public bool SuspendsHeadAssist =>
            _currentPhase == AttackPhase.Active &&
            _currentAttack != null &&
            _currentAttack.attackType == AttackType.Headbutt;

        public event Action<AttackHitInfo> OnAttackLanded;

        private void Awake()
        {
            _ragdoll = GetComponent<ActiveRagdollController>();
            _input = GetComponent<PlushInputHandler>();
            _locomotion = GetComponent<PlushLocomotion>();
            _grab = GetComponent<GrabSystem>();

            InitializeDetectors();
        }

        private void OnEnable()
        {
            if (_input != null)
            {
                _input.OnPunchLeftPressed += HandlePunchLeft;
                _input.OnPunchRightPressed += HandlePunchRight;
                _input.OnKickPressed += HandleKick;
                _input.OnHeadbuttPressed += HandleHeadbutt;
            }
        }

        private void OnDisable()
        {
            if (_input != null)
            {
                _input.OnPunchLeftPressed -= HandlePunchLeft;
                _input.OnPunchRightPressed -= HandlePunchRight;
                _input.OnKickPressed -= HandleKick;
                _input.OnHeadbuttPressed -= HandleHeadbutt;
            }

            CancelActiveAttack();
        }

        public void AssignAttackAssets(AttackDataSO punchL, AttackDataSO punchR, AttackDataSO kick, AttackDataSO headbutt)
        {
            punchLeftData = punchL;
            punchRightData = punchR;
            kickData = kick;
            headbuttData = headbutt;
        }

        public void ForceCancelAttack()
        {
            CancelActiveAttack();
        }

        public bool IsPartControlled(BodyPartType part)
        {
            return IsAttacking && _controlledParts.Contains(part);
        }

        private void InitializeDetectors()
        {
            _detectors.Clear();
            HitboxDetector[] found = GetComponentsInChildren<HitboxDetector>(true);
            foreach (HitboxDetector detector in found)
            {
                detector.Initialize(_ragdoll);
                RagdollBone bone = detector.GetComponent<RagdollBone>();
                if (bone != null)
                {
                    _detectors[bone.PartType] = detector;
                }
            }
        }

        private void HandlePunchLeft() => TryStartAttack(punchLeftData);
        private void HandlePunchRight() => TryStartAttack(punchRightData);
        private void HandleKick() => TryStartAttack(kickData);
        private void HandleHeadbutt() => TryStartAttack(headbuttData);

        private void TryStartAttack(AttackDataSO attack)
        {
            if (attack == null || _ragdoll == null) return;
            if (_ragdoll.CurrentState != RagdollState.Active) return;
            if (IsAttacking) return;
            if (_locomotion != null && _locomotion.IsDodging) return;
            PlayerGrabController propGrab = GetComponent<PlayerGrabController>();
            if (propGrab != null && (propGrab.IsHoldingObject || propGrab.RecentlyThrew)) return;

            if (_grab != null)
            {
                if (attack.attackType == AttackType.PunchLeft && _grab.IsGrabbingLeft) return;
                if (attack.attackType == AttackType.PunchRight && _grab.IsGrabbingRight) return;
            }

            if (_cooldownEndTimes.TryGetValue(attack.attackType, out float readyAt) && Time.time < readyAt)
            {
                return;
            }

            _currentAttack = attack;
            _currentPhase = AttackPhase.Windup;
            _phaseElapsed = 0f;
            _strikeDirection = _ragdoll.ForwardDirection;
            _cooldownEndTimes[attack.attackType] = Time.time + attack.cooldown;

            UpdateControlledParts(attack.attackType);
        }

        private void UpdateControlledParts(AttackType type)
        {
            _controlledParts.Clear();
            switch (type)
            {
                case AttackType.PunchLeft:
                    _controlledParts.Add(BodyPartType.UpperArmL);
                    _controlledParts.Add(BodyPartType.LowerArmL);
                    _controlledParts.Add(BodyPartType.Chest);
                    break;
                case AttackType.PunchRight:
                    _controlledParts.Add(BodyPartType.UpperArmR);
                    _controlledParts.Add(BodyPartType.LowerArmR);
                    _controlledParts.Add(BodyPartType.Chest);
                    break;
                case AttackType.Kick:
                    _controlledParts.Add(BodyPartType.UpperLegR);
                    _controlledParts.Add(BodyPartType.LowerLegR);
                    _controlledParts.Add(BodyPartType.Spine);
                    _controlledParts.Add(BodyPartType.Chest);
                    break;
                case AttackType.Headbutt:
                    _controlledParts.Add(BodyPartType.Spine);
                    _controlledParts.Add(BodyPartType.Chest);
                    _controlledParts.Add(BodyPartType.Neck);
                    _controlledParts.Add(BodyPartType.Head);
                    break;
            }
        }

        private void FixedUpdate()
        {
            if (_currentPhase == AttackPhase.None || _currentAttack == null) return;

            if (_ragdoll.CurrentState != RagdollState.Active)
            {
                CancelActiveAttack();
                return;
            }

            _phaseElapsed += Time.fixedDeltaTime;

            switch (_currentPhase)
            {
                case AttackPhase.Windup:
                    DriveAttackPose(_currentAttack.attackType, AttackPhase.Windup);
                    if (_phaseElapsed >= _currentAttack.windupDuration)
                    {
                        EnterActiveStrikePhase();
                    }
                    break;

                case AttackPhase.Active:
                    DriveAttackPose(_currentAttack.attackType, AttackPhase.Active);
                    PerformActiveMeleeSweep();
                    if (_phaseElapsed >= _currentAttack.activeDuration)
                    {
                        EnterRecoveryPhase();
                    }
                    break;

                case AttackPhase.Recovery:
                    DriveAttackPose(_currentAttack.attackType, AttackPhase.Recovery);
                    if (_phaseElapsed >= _currentAttack.recoveryDuration)
                    {
                        FinishAttack();
                    }
                    break;
            }
        }

        private void EnterActiveStrikePhase()
        {
            _currentPhase = AttackPhase.Active;
            _phaseElapsed = 0f;
            _nextAttackInstanceId++;
            _strikeDirection = _ragdoll.ForwardDirection;

            BodyPartType strikePart = GetStrikingPart(_currentAttack.attackType);
            if (_detectors.TryGetValue(strikePart, out HitboxDetector detector))
            {
                detector.BeginActiveWindow(_currentAttack, _nextAttackInstanceId, _strikeDirection, HandleHitDetected);
            }

            ApplyStrikeImpulse(_currentAttack);
            if (_ragdoll != null && _ragdoll.HipsRb != null)
            {
                AudioManager.Instance?.PlayPunchSwing(_ragdoll.HipsRb.position);
            }
        }

        private readonly Collider[] _sweepBuffer = new Collider[24];

        private void PerformActiveMeleeSweep()
        {
            if (_currentAttack == null || _ragdoll == null || _ragdoll.HipsRb == null) return;
            BodyPartType strikePart = GetStrikingPart(_currentAttack.attackType);
            if (!_detectors.TryGetValue(strikePart, out HitboxDetector detector) || detector == null) return;

            Vector3 probePos = detector.transform.position + _strikeDirection * 0.28f;
            float radius = _currentAttack.attackType == AttackType.Headbutt ? 0.62f : 0.54f;

            int count = Physics.OverlapSphereNonAlloc(probePos, radius, _sweepBuffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = _sweepBuffer[i];
                if (col == null) continue;
                if (_ragdoll.ContainsOwnCollider(col) || col.transform.root == transform.root) continue;

                // Only sweep other players or dynamic Rigidbodies (never static walls/floors)
                ActiveRagdollController otherRag = col.GetComponentInParent<ActiveRagdollController>();
                Rigidbody otherRb = col.attachedRigidbody;
                if (otherRag == null && (otherRb == null || otherRb.isKinematic)) continue;

                Vector3 hitPt = col.ClosestPoint(probePos);
                detector.TryDeliverStrikeHit(col, otherRb, hitPt, -_strikeDirection, _currentAttack.minImpactSpeed + 2.5f);
            }
        }

        private void EnterRecoveryPhase()
        {
            _currentPhase = AttackPhase.Recovery;
            _phaseElapsed = 0f;
            DisableAllDetectors();
        }

        private void FinishAttack()
        {
            _currentPhase = AttackPhase.None;
            _currentAttack = null;
            _controlledParts.Clear();
            DisableAllDetectors();
        }

        private void CancelActiveAttack()
        {
            FinishAttack();
        }

        private void DisableAllDetectors()
        {
            foreach (HitboxDetector detector in _detectors.Values)
            {
                if (detector != null) detector.EndActiveWindow();
            }
        }

        private void HandleHitDetected(AttackHitInfo hitInfo)
        {
            AudioManager.Instance?.PlayPunchHit(hitInfo.hitPoint);
            PlushWorld.Input.InputRebindManager.Instance?.TriggerRumble(0.25f, 0.45f, 0.12f);
            OnAttackLanded?.Invoke(hitInfo);
        }

        private void ApplyStrikeImpulse(AttackDataSO attack)
        {
            BodyPartType strikePart = GetStrikingPart(attack.attackType);
            Vector3 forward = _strikeDirection;

            if (_ragdoll.TryGetBone(strikePart, out RagdollBone limbBone) && limbBone.Rb != null)
            {
                Vector3 limbDir = attack.attackType == AttackType.Kick
                    ? (forward + Vector3.up * 0.35f).normalized
                    : (forward + Vector3.up * 0.08f).normalized;

                limbBone.Rb.AddForce(limbDir * attack.limbImpulse, ForceMode.VelocityChange);
            }

            if (attack.bodyLungeImpulse > 0f)
            {
                if (attack.attackType == AttackType.Headbutt)
                {
                    if (_ragdoll.TryGetBone(BodyPartType.Chest, out RagdollBone chest) && chest.Rb != null)
                    {
                        chest.Rb.AddForce((forward + Vector3.up * 0.1f) * attack.bodyLungeImpulse, ForceMode.VelocityChange);
                    }
                    if (_ragdoll.HipsRb != null)
                    {
                        _ragdoll.HipsRb.AddForce(forward * (attack.bodyLungeImpulse * 0.55f), ForceMode.VelocityChange);
                    }
                }
                else if (_ragdoll.HipsRb != null)
                {
                    _ragdoll.HipsRb.AddForce(forward * attack.bodyLungeImpulse, ForceMode.VelocityChange);
                }
            }
        }

        private void DriveAttackPose(AttackType type, AttackPhase phase)
        {
            switch (type)
            {
                case AttackType.PunchLeft:
                    if (phase == AttackPhase.Windup)
                    {
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.Euler(0f, -18f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmL, Quaternion.Euler(0f, -35f, 15f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmL, Quaternion.Euler(0f, 65f, 0f));
                    }
                    else if (phase == AttackPhase.Active)
                    {
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.Euler(8f, 26f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmL, Quaternion.Euler(0f, 88f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmL, Quaternion.Euler(0f, 8f, 0f));
                    }
                    else
                    {
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.identity);
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmL, Quaternion.Euler(0f, 0f, 52f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmL, Quaternion.Euler(-12f, 0f, 12f));
                    }
                    break;

                case AttackType.PunchRight:
                    if (phase == AttackPhase.Windup)
                    {
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.Euler(0f, 18f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmR, Quaternion.Euler(0f, 35f, -15f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmR, Quaternion.Euler(0f, -65f, 0f));
                    }
                    else if (phase == AttackPhase.Active)
                    {
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.Euler(8f, -26f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmR, Quaternion.Euler(0f, -88f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmR, Quaternion.Euler(0f, -8f, 0f));
                    }
                    else
                    {
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.identity);
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmR, Quaternion.Euler(0f, 0f, -52f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmR, Quaternion.Euler(-12f, 0f, -12f));
                    }
                    break;

                case AttackType.Kick:
                    if (phase == AttackPhase.Windup)
                    {
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Spine, Quaternion.Euler(-6f, 0f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.Euler(-8f, 0f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperLegR, Quaternion.Euler(35f, 0f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerLegR, Quaternion.Euler(65f, 0f, 0f));
                    }
                    else if (phase == AttackPhase.Active)
                    {
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Spine, Quaternion.Euler(-12f, 0f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.Euler(-16f, 0f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperLegR, Quaternion.Euler(-85f, 0f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerLegR, Quaternion.Euler(-8f, 0f, 0f));
                    }
                    else
                    {
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Spine, Quaternion.identity);
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.identity);
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperLegR, Quaternion.identity);
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerLegR, Quaternion.identity);
                    }
                    break;

                case AttackType.Headbutt:
                    if (phase == AttackPhase.Windup)
                    {
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Spine, Quaternion.Euler(-14f, 0f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.Euler(-16f, 0f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Neck, Quaternion.Euler(-24f, 0f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Head, Quaternion.Euler(-28f, 0f, 0f));
                    }
                    else if (phase == AttackPhase.Active)
                    {
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Spine, Quaternion.Euler(26f, 0f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.Euler(32f, 0f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Neck, Quaternion.Euler(42f, 0f, 0f));
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Head, Quaternion.Euler(48f, 0f, 0f));
                    }
                    else
                    {
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Spine, Quaternion.identity);
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.identity);
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Neck, Quaternion.identity);
                        _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Head, Quaternion.identity);
                    }
                    break;
            }
        }

        private static BodyPartType GetStrikingPart(AttackType type)
        {
            return type switch
            {
                AttackType.PunchLeft => BodyPartType.LowerArmL,
                AttackType.PunchRight => BodyPartType.LowerArmR,
                AttackType.Kick => BodyPartType.LowerLegR,
                AttackType.Headbutt => BodyPartType.Head,
                _ => BodyPartType.LowerArmL
            };
        }
    }
}
