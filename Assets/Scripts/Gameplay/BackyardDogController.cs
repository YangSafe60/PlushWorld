using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using PlushWorld.Audio;
using PlushWorld.Camera;
using PlushWorld.Combat;
using PlushWorld.Lobby;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;

namespace PlushWorld.Maps
{
    public enum DogAttackType : byte
    {
        None = 0,
        SniffAndBite = 1,
        PawSlam = 2,
        BarkWind = 3
    }

    /// <summary>
    /// Server-authoritative AI state machine for the Giant Cartoon Dog in Map_BackyardNightmare.
    /// Synchronizes head/jaw/paw animation, target telegraphs, Sudden Death table tilting,
    /// and SFX/VFX across Host + all Clients (Online UGS Relay & LAN), and works cleanly in Solo Play Mode.
    ///
    /// Escalation:
    ///   - 0:00 - 0:30: Watching (eyes & head smoothly track players on the picnic table)
    ///   - 0:30 - 1:30: Random attack every 12-15s (prioritizing RubberBone bait if thrown)
    ///   - 1:30+      : Agitated Sudden Death! Attacks every 6-8s + PawSlam tilts Table_Tilt_Root (+/-6..9 deg)
    /// </summary>
    public class BackyardDogController : NetworkBehaviour
    {
        public static BackyardDogController Instance { get; private set; }

        [Header("Scene References (Auto-Wired by BackyardNightmareSetupModule)")]
        [SerializeField] private Transform dogHeadRoot;
        [SerializeField] private Transform dogHeadPivot;
        [SerializeField] private Transform dogEyeLeft;
        [SerializeField] private Transform dogEyeRight;
        [SerializeField] private Transform dogJawPivot;
        [SerializeField] private Transform anchorDogMouth;
        [SerializeField] private Transform dogPawRoot;
        [SerializeField] private Transform tableTiltRoot;

        [Header("Anchors")]
        [SerializeField] private Transform anchorWatchPos;
        [SerializeField] private Transform anchorLungeLeft;
        [SerializeField] private Transform anchorLungeCenter;
        [SerializeField] private Transform anchorLungeRight;

        [Header("Telegraph & Wind VFX (Auto-Created if Null)")]
        [SerializeField] private GameObject pawShadowIndicator;
        [SerializeField] private GameObject biteWarningIndicator;
        [SerializeField] private ParticleSystem barkWindParticles;

        [Header("Round Escalation Tuning")]
        [SerializeField] private float calmPhaseSeconds = 30f;
        [SerializeField] private float suddenDeathStartSeconds = 90f;
        [SerializeField] private Vector2 normalIntervalRange = new Vector2(12f, 15f);
        [SerializeField] private Vector2 suddenDeathIntervalRange = new Vector2(6f, 8f);

        // Network-synced visual state for Clients
        public readonly NetworkVariable<byte> NetAttackType = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<Vector3> NetHeadPos = new NetworkVariable<Vector3>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<Quaternion> NetHeadRot = new NetworkVariable<Quaternion>(
            Quaternion.identity, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<float> NetJawAngle = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<Vector3> NetHeadScale = new NetworkVariable<Vector3>(
            Vector3.one, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<Vector3> NetPawPos = new NetworkVariable<Vector3>(
            new Vector3(0f, 16f, 8f), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<Quaternion> NetPawRot = new NetworkVariable<Quaternion>(
            Quaternion.identity, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<bool> NetPawVisible = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<Quaternion> NetTableTilt = new NetworkVariable<Quaternion>(
            Quaternion.identity, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<Vector3> NetHeadPivotLocalPos = new NetworkVariable<Vector3>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<Quaternion> NetHeadPivotLocalRot = new NetworkVariable<Quaternion>(
            Quaternion.identity, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private float _roundStartTime;
        private float _nextAttackTime;
        private bool _attackInProgress;
        private bool _roundHalted;
        private OnlineMatchManager _matchManager;
        private bool _hasBoneBait;
        private Vector3 _boneBaitPos;
        private float _boneBaitExpireTime;
        private bool _forceNoseHitRescue;

        private float _tableTopY = 3.0f;
        private float _minHeadY = 4.35f;
        private float _minPawY = 3.15f;
        private float _tableNorthEdgeZ = -6.0f;

        private Vector3 _headPivotBaseLocalPos;
        private Quaternion _headPivotBaseLocalRot;
        private Quaternion _eyeLeftBaseLocalRot;
        private Quaternion _eyeRightBaseLocalRot;
        private Quaternion _jawBaseRot;
        private Vector3 _tableBaseEuler;
        private Quaternion _currentTableTiltTarget = Quaternion.identity;
        private float _tableTiltRecoverAt = -10f;
        private Vector3 _pawHiddenPos = new Vector3(0f, 12.5f, -10f);

        public DogAttackType CurrentAttack => (DogAttackType)NetAttackType.Value;
        public bool IsSuddenDeath => (Time.time - _roundStartTime) >= suddenDeathStartSeconds;
        public bool HasActiveBoneBait => _hasBoneBait && Time.time < _boneBaitExpireTime;
        public Vector3 LastBoneBaitPos => _boneBaitPos;
        public float TableTopY => _tableTopY;
        public float MinHeadY => _minHeadY;
        public float MinPawY => _minPawY;

        public void ConfigureReferences(
            Transform headRoot,
            Transform pawRoot,
            Transform tiltRoot,
            Transform watchAnchor,
            Transform lungeL,
            Transform lungeC,
            Transform lungeR)
        {
            dogHeadRoot = headRoot;
            dogPawRoot = pawRoot;
            tableTiltRoot = tiltRoot;
            anchorWatchPos = watchAnchor;
            anchorLungeLeft = lungeL;
            anchorLungeCenter = lungeC;
            anchorLungeRight = lungeR;
            AutoResolveDogSubParts();
        }

        private void Awake()
        {
            Instance = this;
            AutoResolveDogSubParts();
            EnsureVisualIndicators();
        }

        private void OnDestroy()
        {
            if (_matchManager != null)
            {
                _matchManager.OnRoundEnded -= StopAllAttacksForRoundEnd;
            }
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            _roundStartTime = Time.time;
            _nextAttackTime = Time.time + calmPhaseSeconds;

            ComputeSafeTableHeights();

            if (dogHeadPivot != null)
            {
                _headPivotBaseLocalPos = dogHeadPivot.localPosition;
                _headPivotBaseLocalRot = dogHeadPivot.localRotation;
            }
            if (dogEyeLeft != null) _eyeLeftBaseLocalRot = dogEyeLeft.localRotation;
            if (dogEyeRight != null) _eyeRightBaseLocalRot = dogEyeRight.localRotation;
            if (dogJawPivot != null) _jawBaseRot = dogJawPivot.localRotation;
            if (tableTiltRoot != null) _tableBaseEuler = tableTiltRoot.localEulerAngles;

            if (dogHeadRoot != null && anchorWatchPos != null)
            {
                Vector3 groundedWatch = new Vector3(anchorWatchPos.position.x, 0f, anchorWatchPos.position.z);
                dogHeadRoot.position = groundedWatch;
                Vector3 toCenter = Vector3.ProjectOnPlane(Vector3.zero - groundedWatch, Vector3.up);
                dogHeadRoot.rotation = toCenter.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCenter.normalized, Vector3.up) : Quaternion.identity;
            }
            if (dogPawRoot != null)
            {
                dogPawRoot.position = _pawHiddenPos;
                dogPawRoot.gameObject.SetActive(false);
            }

            _matchManager = FindFirstObjectByType<OnlineMatchManager>();
            if (_matchManager != null)
            {
                _matchManager.OnRoundEnded += StopAllAttacksForRoundEnd;
            }
        }

        public void StopAllAttacksForRoundEnd()
        {
            _roundHalted = true;
            _attackInProgress = false;
            StopAllCoroutines();
            if (pawShadowIndicator != null) pawShadowIndicator.SetActive(false);
            if (biteWarningIndicator != null) biteWarningIndicator.SetActive(false);
            if (barkWindParticles != null && barkWindParticles.isPlaying)
                barkWindParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void ComputeSafeTableHeights()
        {
            _tableTopY = 3.0f;
            _tableNorthEdgeZ = -6.0f;
            if (tableTiltRoot != null)
            {
                Transform mainTable = FindDescendant(tableTiltRoot, "PicnicTable_Main");
                Renderer r = mainTable != null ? mainTable.GetComponentInChildren<Renderer>(true) : null;
                if (r != null)
                {
                    _tableTopY = r.bounds.max.y;
                    _tableNorthEdgeZ = r.bounds.min.z;
                }
            }
            _minHeadY = _tableTopY + 1.35f;
            _minPawY = _tableTopY + 0.15f;
            _pawHiddenPos = new Vector3(0f, _tableTopY + 9.5f, _tableNorthEdgeZ - 4.0f);
        }

        public void RegisterBoneBait(Vector3 worldPos)
        {
            _hasBoneBait = true;
            _boneBaitPos = worldPos;
            _boneBaitExpireTime = Time.time + 18f;
        }

        /// <summary>
        /// Called when a thrown projectile hits the Dog's head/snout.
        /// Immediately rescues any player currently held in Anchor_DogMouth and forces retreat.
        /// </summary>
        public void NotifyNoseHitByProjectile(Vector3 hitPos)
        {
            _forceNoseHitRescue = true;
            NotifyDogEvent(6, hitPos, false);
        }

        /// <summary>
        /// Allows immediate programmatic triggering of any of the 3 attacks (useful for Play Mode verification).
        /// </summary>
        public void ForceTriggerAttack(DogAttackType attackType, bool simulateSuddenDeath = false)
        {
            if (!IsServerAuthoritative()) return;
            if (simulateSuddenDeath)
            {
                _roundStartTime = Time.time - (suddenDeathStartSeconds + 5f);
            }
            if (_attackInProgress) StopAllCoroutines();
            StartCoroutine(RunAttackRoutine(attackType));
        }

        private void Update()
        {
            if (IsServerAuthoritative())
            {
                ServerTick();
            }
            else
            {
                ClientApplySyncedTransforms();
            }

            UpdateEyeTracking();
            UpdateTelegraphPulse();
        }

        private void ServerTick()
        {
            if (_roundHalted || (_matchManager != null && _matchManager.IsSpawned && _matchManager.IsRoundOver.Value))
            {
                if (!_roundHalted) StopAllAttacksForRoundEnd();
                return;
            }
            // Smoothly recover Table_Tilt_Root back to level after Sudden Death paw slam
            if (tableTiltRoot != null)
            {
                if (Time.time >= _tableTiltRecoverAt)
                {
                    _currentTableTiltTarget = Quaternion.Euler(_tableBaseEuler);
                }
                tableTiltRoot.localRotation = Quaternion.Slerp(
                    tableTiltRoot.localRotation,
                    _currentTableTiltTarget,
                    Time.deltaTime * 4.5f);
                WriteNetTableTilt(tableTiltRoot.localRotation);
            }

            if (!_attackInProgress)
            {
                // Watching state: gentle breathing bob & smoothly look toward active players on the tabletop
                UpdateWatchingHeadPose();

                if (Time.time >= _nextAttackTime)
                {
                    DogAttackType next = ChooseNextAttack();
                    StartCoroutine(RunAttackRoutine(next));
                }
            }

            SyncServerTransformsToNetVars();
        }

        private void UpdateWatchingHeadPose()
        {
            if (dogHeadRoot == null || anchorWatchPos == null) return;

            // Grounded torso stands firmly on the grass (Y = 0) behind the North bench!
            Vector3 watchPos = new Vector3(anchorWatchPos.position.x, 0f, anchorWatchPos.position.z);
            dogHeadRoot.position = Vector3.Lerp(dogHeadRoot.position, watchPos, Time.deltaTime * 3.0f);
            dogHeadRoot.localScale = Vector3.Lerp(dogHeadRoot.localScale, Vector3.one, Time.deltaTime * 5f);

            Vector3 lookTarget = GetPrimaryTargetPositionOnTable();
            Vector3 flatDir = Vector3.ProjectOnPlane(lookTarget - dogHeadRoot.position, Vector3.up);
            if (flatDir.sqrMagnitude > 0.1f)
            {
                Quaternion targetRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
                dogHeadRoot.rotation = Quaternion.Slerp(dogHeadRoot.rotation, targetRot, Time.deltaTime * 2.4f);
            }

            // NEVER alter Dog_Head_Pivot.localPosition — only gentle expressive rotation (<= ±25°)!
            if (dogHeadPivot != null)
            {
                dogHeadPivot.localPosition = _headPivotBaseLocalPos;
                float breathPitch = Mathf.Sin(Time.time * 2.1f) * 3.5f;
                Quaternion targetHeadRot = _headPivotBaseLocalRot * Quaternion.Euler(breathPitch, 0f, 0f);
                dogHeadPivot.localRotation = Quaternion.Slerp(dogHeadPivot.localRotation, targetHeadRot, Time.deltaTime * 4f);
            }

            SetJawOpenAngle(Mathf.Lerp(2f, 10f, 0.5f + 0.5f * Mathf.Sin(Time.time * 3.5f)));
        }

        private DogAttackType ChooseNextAttack()
        {
            if (HasActiveBoneBait)
            {
                return Random.value < 0.72f ? DogAttackType.SniffAndBite : DogAttackType.PawSlam;
            }
            int pick = Random.Range(0, 3);
            return pick == 0 ? DogAttackType.SniffAndBite : (pick == 1 ? DogAttackType.PawSlam : DogAttackType.BarkWind);
        }

        private IEnumerator RunAttackRoutine(DogAttackType attack)
        {
            _attackInProgress = true;
            WriteNetAttack((byte)attack);

            switch (attack)
            {
                case DogAttackType.SniffAndBite:
                    yield return StartCoroutine(AttackSniffAndBiteRoutine());
                    break;
                case DogAttackType.PawSlam:
                    yield return StartCoroutine(AttackPawSlamRoutine());
                    break;
                case DogAttackType.BarkWind:
                    yield return StartCoroutine(AttackBarkWindRoutine());
                    break;
            }

            WriteNetAttack((byte)DogAttackType.None);
            _attackInProgress = false;

            Vector2 interval = IsSuddenDeath ? suddenDeathIntervalRange : normalIntervalRange;
            _nextAttackTime = Time.time + Random.Range(interval.x, interval.y);
        }

        // ===================================================================
        // ATTACK A: SNIFF + BITE (WHOLE BODY MOVES & LEANS AS ONE UNIT — HEAD NEVER DETACHES!)
        //   - Dog_Head_Pivot.localPosition stays LOCKED to _headPivotBaseLocalPos (only rotates <= ±25°!)
        //   - Picks closest reachable edge (North, East, or West), slides whole grounded body to edge,
        //     leans entire torso+neck+head forward OVER the tabletop (jaw strictly >= tableTopY + 0.15m!),
        //     lunges with the whole body, and retreats with the whole body back to Anchor_DogWatchPos.
        // ===================================================================
        private IEnumerator AttackSniffAndBiteRoutine()
        {
            Vector3 rawTarget = HasActiveBoneBait ? _boneBaitPos : GetPrimaryTargetPositionOnTable();
            if (HasActiveBoneBait) _hasBoneBait = false;

            // Choose closest reachable edge (North Z=-6, West X=-12, East X=+12) & compute grounded edge stance + clamped tabletop target
            Vector3 standPos;
            Vector3 lungeBodyPos;
            Vector3 targetOnTable;

            float distNorth = Mathf.Abs(rawTarget.z - _tableNorthEdgeZ);
            float distWest = Mathf.Abs(rawTarget.x - (-12.0f));
            float distEast = Mathf.Abs(rawTarget.x - 12.0f);

            if (distWest < distNorth && distWest <= distEast && rawTarget.x < -7.0f)
            {
                float cz = Mathf.Clamp(rawTarget.z, -3.5f, 3.5f);
                standPos = new Vector3(-15.2f, 0f, cz);
                lungeBodyPos = new Vector3(-14.2f, 0f, cz);
                targetOnTable = new Vector3(-8.8f, _tableTopY + 0.05f, cz);
            }
            else if (distEast < distNorth && distEast < distWest && rawTarget.x > 7.0f)
            {
                float cz = Mathf.Clamp(rawTarget.z, -3.5f, 3.5f);
                standPos = new Vector3(15.2f, 0f, cz);
                lungeBodyPos = new Vector3(14.2f, 0f, cz);
                targetOnTable = new Vector3(8.8f, _tableTopY + 0.05f, cz);
            }
            else
            {
                float cx = Mathf.Clamp(rawTarget.x, -7.8f, 7.8f);
                standPos = new Vector3(cx, 0f, _tableNorthEdgeZ - 3.6f);
                lungeBodyPos = new Vector3(cx, 0f, _tableNorthEdgeZ - 2.6f);
                targetOnTable = new Vector3(cx, _tableTopY + 0.05f, _tableNorthEdgeZ + 2.8f);
            }

            Vector3 flatToTarget = Vector3.ProjectOnPlane(targetOnTable - standPos, Vector3.up);
            Quaternion uprightFaceRot = flatToTarget.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(flatToTarget.normalized, Vector3.up)
                : Quaternion.identity;
            Quaternion sniffLeanRot = uprightFaceRot * Quaternion.Euler(14f, 0f, 0f);
            Quaternion lungeLeanRot = uprightFaceRot * Quaternion.Euler(26f, 0f, 0f);

            // Guarantee Dog_Head_Pivot stays 100% locked to the neck!
            if (dogHeadPivot != null) dogHeadPivot.localPosition = _headPivotBaseLocalPos;

            // PHASE 1: Slide entire grounded Dog smoothly to the chosen table edge (0.50s)
            Vector3 startPos = dogHeadRoot != null ? dogHeadRoot.position : standPos;
            Quaternion startRot = dogHeadRoot != null ? dogHeadRoot.rotation : uprightFaceRot;
            for (float p1 = 0f; p1 < 0.50f; p1 += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, p1 / 0.50f);
                if (dogHeadRoot != null)
                {
                    dogHeadRoot.position = Vector3.Lerp(startPos, standPos, u);
                    dogHeadRoot.rotation = Quaternion.Slerp(startRot, uprightFaceRot, u);
                }
                if (dogHeadPivot != null)
                {
                    dogHeadPivot.localPosition = _headPivotBaseLocalPos;
                    dogHeadPivot.localRotation = Quaternion.Slerp(dogHeadPivot.localRotation, _headPivotBaseLocalRot, Time.deltaTime * 6f);
                }
                yield return null;
            }

            // PHASE 2: Telegraph (1.8s) — Whole body leans over the table edge while head sniffs (±12° rotation only!)
            NotifyDogEvent(1, targetOnTable, true);
            float t = 0f;
            while (t < 1.8f)
            {
                t += Time.deltaTime;
                if (dogHeadRoot != null)
                {
                    dogHeadRoot.position = Vector3.Lerp(dogHeadRoot.position, standPos, Time.deltaTime * 6f);
                    dogHeadRoot.rotation = Quaternion.Slerp(dogHeadRoot.rotation, sniffLeanRot, Time.deltaTime * 5f);
                }
                if (dogHeadPivot != null)
                {
                    dogHeadPivot.localPosition = _headPivotBaseLocalPos;
                    float sniffNod = Mathf.Sin(t * 14f) * 8f;
                    dogHeadPivot.localRotation = _headPivotBaseLocalRot * Quaternion.Euler(sniffNod, 0f, 0f);
                }
                SetJawOpenAngle(Mathf.Lerp(8f, 34f, t / 1.8f));
                yield return null;
            }

            // PHASE 3: Whole-Body Over-the-Table Lunge + Chomp (0.26s) — Head stays 100% attached to neck!
            Vector3 lungeStartPos = dogHeadRoot != null ? dogHeadRoot.position : standPos;
            Quaternion lungeStartRot = dogHeadRoot != null ? dogHeadRoot.rotation : sniffLeanRot;
            float lungeDur = 0.26f;
            for (float lt = 0f; lt < lungeDur; lt += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, lt / lungeDur);
                if (dogHeadRoot != null)
                {
                    dogHeadRoot.position = Vector3.Lerp(lungeStartPos, lungeBodyPos, u);
                    dogHeadRoot.rotation = Quaternion.Slerp(lungeStartRot, lungeLeanRot, u);
                }
                if (dogHeadPivot != null)
                {
                    dogHeadPivot.localPosition = _headPivotBaseLocalPos;
                    dogHeadPivot.localRotation = Quaternion.Slerp(dogHeadPivot.localRotation, _headPivotBaseLocalRot * Quaternion.Euler(10f, 0f, 0f), u);
                }
                SetJawOpenAngle(Mathf.Lerp(34f, 4f, u));
                yield return null;
            }

            NotifyDogEvent(2, targetOnTable, false); // Chomp SFX + hide indicator

            // Check if any player is caught near Anchor_DogMouth!
            Vector3 mouthPos = anchorDogMouth != null ? anchorDogMouth.position : targetOnTable + Vector3.up * 0.65f;
            ActiveRagdollController caughtPlayer = FindClosestPlayerWithin(mouthPos, 2.4f);
            float struggleProgress = 0f;
            bool escaped = false;

            // Hold caught player in Anchor_DogMouth for 1.0s
            _forceNoseHitRescue = false;
            if (caughtPlayer != null)
            {
                NotifyDogEvent(6, mouthPos, false);
                float holdTime = 0f;
                while (holdTime < 1.0f && caughtPlayer != null)
                {
                    holdTime += Time.deltaTime;
                    if (dogHeadPivot != null) dogHeadPivot.localPosition = _headPivotBaseLocalPos;
                    Vector3 curMouth = anchorDogMouth != null ? anchorDogMouth.position : mouthPos;
                    if (caughtPlayer.HipsRb != null)
                    {
                        caughtPlayer.HipsRb.position = Vector3.Lerp(caughtPlayer.HipsRb.position, curMouth, Time.deltaTime * 22f);
#if UNITY_6000_0_OR_NEWER
                        caughtPlayer.HipsRb.linearVelocity = Vector3.zero;
#else
                        caughtPlayer.HipsRb.velocity = Vector3.zero;
#endif
                    }

                    var inputH = caughtPlayer.GetComponent<PlushWorld.Input.PlushInputHandler>();
                    if (inputH != null && inputH.MoveInput.sqrMagnitude > 0.5f)
                    {
                        struggleProgress += Time.deltaTime * 0.85f;
                    }
                    if (_forceNoseHitRescue || IsFastRescuePropNearby(curMouth, 1.55f) || struggleProgress >= 1.05f)
                    {
                        _forceNoseHitRescue = false;
                        escaped = true;
                        if (caughtPlayer.HipsRb != null)
                        {
                            caughtPlayer.HipsRb.AddForce(Vector3.up * 4.8f + flatToTarget.normalized * 4.0f, ForceMode.VelocityChange);
                        }
                        break;
                    }
                    yield return null;
                }
            }

            // PHASE 4: Un-lean whole body upright first, then retreat whole body smoothly back to Anchor_DogWatchPos!
            Vector3 watchGrounded = anchorWatchPos != null
                ? new Vector3(anchorWatchPos.position.x, 0f, anchorWatchPos.position.z)
                : new Vector3(0f, 0f, _tableNorthEdgeZ - 6.6f);
            Vector3 retStartPos = dogHeadRoot != null ? dogHeadRoot.position : lungeBodyPos;
            Quaternion retStartRot = dogHeadRoot != null ? dogHeadRoot.rotation : lungeLeanRot;

            for (float rt = 0f; rt < 0.85f; rt += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, rt / 0.85f);
                if (dogHeadRoot != null)
                {
                    dogHeadRoot.position = Vector3.Lerp(retStartPos, watchGrounded, u);
                    dogHeadRoot.rotation = Quaternion.Slerp(retStartRot, uprightFaceRot, Mathf.Clamp01(u * 1.6f));
                }
                if (dogHeadPivot != null)
                {
                    dogHeadPivot.localPosition = _headPivotBaseLocalPos;
                    dogHeadPivot.localRotation = Quaternion.Slerp(dogHeadPivot.localRotation, _headPivotBaseLocalRot, Time.deltaTime * 6f);
                }
                if (caughtPlayer != null && !escaped && caughtPlayer.HipsRb != null && anchorDogMouth != null)
                {
                    caughtPlayer.HipsRb.position = anchorDogMouth.position;
                }
                yield return null;
            }

            if (caughtPlayer != null && !escaped)
            {
                NetworkPlushPlayer netP = caughtPlayer.GetComponent<NetworkPlushPlayer>();
                if (netP != null)
                {
                    OnlineMatchManager matchMgr = FindFirstObjectByType<OnlineMatchManager>();
                    matchMgr?.EliminatePlayer(netP);
                }
            }
        }

        // ===================================================================
        // ATTACK B: PAW SLAM (Strictly Top-Down from tableTopY + 8.0m -> tableTopY + 0.05m!)
        // ===================================================================
        private IEnumerator AttackPawSlamRoutine()
        {
            Vector3 targetOnTable = HasActiveBoneBait
                ? new Vector3(Mathf.Clamp(_boneBaitPos.x, -8.4f, 8.4f), _tableTopY + 0.03f, Mathf.Clamp(_boneBaitPos.z, -4.6f, 4.6f))
                : GetPrimaryTargetPositionOnTable();
            if (HasActiveBoneBait) _hasBoneBait = false;

            // Strictly top-down entry & exit so the paw NEVER clips through the wood!
            Vector3 entryTopPos = new Vector3(targetOnTable.x, _tableTopY + 8.5f, targetOnTable.z);
            Vector3 hoverPos = new Vector3(targetOnTable.x, _tableTopY + 6.4f, targetOnTable.z);
            Vector3 slamPos = new Vector3(targetOnTable.x, Mathf.Max(_minPawY, _tableTopY + 0.05f), targetOnTable.z);

            // 1. Telegraph (1.5s): short bark + pulsing dark-red shadow disc on tabletop
            NotifyDogEvent(3, targetOnTable, true);
            if (dogPawRoot != null)
            {
                dogPawRoot.gameObject.SetActive(true);
                dogPawRoot.position = entryTopPos;
                dogPawRoot.rotation = Quaternion.Euler(0f, Random.Range(-16f, 16f), 0f);
                WriteNetPawVisible(true);
            }

            float t = 0f;
            while (t < 1.5f)
            {
                t += Time.deltaTime;
                if (dogPawRoot != null)
                {
                    dogPawRoot.position = Vector3.Lerp(dogPawRoot.position, hoverPos, Time.deltaTime * 4.5f);
                }
                yield return null;
            }

            // 2. Fast Vertical Slam Down onto tabletop (clamped strictly >= _minPawY)
            float slamDur = 0.16f;
            Vector3 dropStart = dogPawRoot != null ? dogPawRoot.position : hoverPos;
            for (float st = 0f; st < slamDur; st += Time.deltaTime)
            {
                float u = (st / slamDur) * (st / slamDur);
                if (dogPawRoot != null)
                {
                    Vector3 p = Vector3.Lerp(dropStart, slamPos, u);
                    p.y = Mathf.Max(p.y, _minPawY);
                    dogPawRoot.position = p;
                }
                yield return null;
            }
            if (dogPawRoot != null) dogPawRoot.position = slamPos;

            // 3. Radial Shockwave + Squeak + Sudden Death Table Tilt!
            NotifyDogEvent(4, targetOnTable, false);
            ApplyPawShockwave(targetOnTable);

            if (IsSuddenDeath && tableTiltRoot != null)
            {
                float tiltZ = Mathf.Clamp(-targetOnTable.x * 1.15f, -9f, 9f);
                float tiltX = Mathf.Clamp(targetOnTable.z * 1.8f, -7.5f, 7.5f);
                if (Mathf.Abs(tiltZ) < 6f) tiltZ = (Random.value > 0.5f ? 1f : -1f) * Random.Range(6.5f, 8.8f);
                _currentTableTiltTarget = Quaternion.Euler(_tableBaseEuler + new Vector3(tiltX, 0f, tiltZ));
                _tableTiltRecoverAt = Time.time + 2.2f;
            }

            // Brief pause on tabletop, then lift straight UP cleanly!
            yield return new WaitForSeconds(0.65f);

            Vector3 liftExitPos = new Vector3(targetOnTable.x, _tableTopY + 9.5f, targetOnTable.z);
            for (float lt = 0f; lt < 0.65f; lt += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, lt / 0.65f);
                if (dogPawRoot != null) dogPawRoot.position = Vector3.Lerp(slamPos, liftExitPos, u);
                yield return null;
            }
            if (dogPawRoot != null) dogPawRoot.gameObject.SetActive(false);
            WriteNetPawVisible(false);
        }

        private void ApplyPawShockwave(Vector3 center)
        {
            const float radius = 4.6f;
            const float baseImpulse = 12.5f;

            // Launch players (jumping reduces force by 50%!)
            ActiveRagdollController[] players = FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None);
            foreach (ActiveRagdollController p in players)
            {
                if (p == null || p.HipsRb == null) continue;
                float dist = Vector3.Distance(p.HipsRb.position, center);
                if (dist > radius) continue;

                float falloff = Mathf.Clamp01(1f - dist / radius);
                PlushLocomotion loco = p.GetComponent<PlushLocomotion>();
                bool airborneJump = loco != null && !loco.IsGrounded;
                float mult = airborneJump ? 0.5f : 1.0f;

                Vector3 pushDir = (p.HipsRb.position - center);
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 0.01f) pushDir = Vector3.back;
                pushDir.Normalize();

                Vector3 impulse = (pushDir * 0.85f + Vector3.up * 0.65f).normalized * (baseImpulse * falloff * mult);
                p.HipsRb.AddForce(impulse, ForceMode.VelocityChange);

                if (dist < 2.2f)
                {
                    NotifyDogEvent(6, p.HipsRb.position, false); // Plush squeak on direct hit!
                }
            }

            // Scatter physics props dramatically
            Collider[] hits = Physics.OverlapSphere(center, radius);
            HashSet<Rigidbody> pushed = new HashSet<Rigidbody>();
            foreach (Collider c in hits)
            {
                if (c == null || c.attachedRigidbody == null || c.attachedRigidbody.isKinematic) continue;
                if (c.GetComponentInParent<ActiveRagdollController>() != null) continue;
                if (!pushed.Add(c.attachedRigidbody)) continue;
                c.attachedRigidbody.AddExplosionForce(380f, center, radius, 1.4f, ForceMode.Impulse);
            }
        }

        // ===================================================================
        // ATTACK C: BARK / WIND (Telegraph 1.0s Inhale -> 2.5s Wind Gust Cone)
        // ===================================================================
        private IEnumerator AttackBarkWindRoutine()
        {
            Vector3 watchGrounded = anchorWatchPos != null
                ? new Vector3(anchorWatchPos.position.x, 0f, anchorWatchPos.position.z)
                : new Vector3(0f, 0f, _tableNorthEdgeZ - 6.6f);
            Vector3 windDir = Vector3.ProjectOnPlane(Vector3.zero - watchGrounded, Vector3.up);
            if (windDir.sqrMagnitude < 0.01f) windDir = Vector3.forward;
            windDir.Normalize();
            Vector3 mouthBlastOrigin = new Vector3(watchGrounded.x, _tableTopY + 1.55f, _tableNorthEdgeZ - 1.2f);
            if (barkWindParticles != null)
            {
                barkWindParticles.transform.position = mouthBlastOrigin;
                barkWindParticles.transform.rotation = Quaternion.LookRotation(windDir, Vector3.up);
            }

            // 1. Telegraph (1.0s): Grounded torso behind North edge, head/muzzle above tableTopY + 1.55m, inhales!
            NotifyDogEvent(5, mouthBlastOrigin, true);
            float t = 0f;
            while (t < 1.0f)
            {
                t += Time.deltaTime;
                if (dogHeadRoot != null)
                {
                    dogHeadRoot.position = Vector3.Lerp(dogHeadRoot.position, watchGrounded, Time.deltaTime * 5f);
                    dogHeadRoot.rotation = Quaternion.Slerp(dogHeadRoot.rotation, Quaternion.LookRotation(windDir, Vector3.up), Time.deltaTime * 6f);
                    float swell = Mathf.Lerp(1.0f, 1.08f, t / 1.0f);
                    dogHeadRoot.localScale = Vector3.one * swell;
                }
                if (dogHeadPivot != null)
                {
                    dogHeadPivot.localPosition = _headPivotBaseLocalPos;
                    dogHeadPivot.localRotation = Quaternion.Slerp(dogHeadPivot.localRotation, _headPivotBaseLocalRot * Quaternion.Euler(-10f, 0f, 0f), Time.deltaTime * 5f);
                }
                SetJawOpenAngle(Mathf.Lerp(4f, 10f, t));
                yield return null;
            }

            // 2. Active Wind Cone (2.5s): Jaw wide open, wind streaks across the full 24x12m tabletop!
            NotifyDogEvent(7, mouthBlastOrigin, true);
            float windTimer = 0f;
            while (windTimer < 2.5f)
            {
                windTimer += Time.fixedDeltaTime;
                if (dogHeadRoot != null)
                {
                    dogHeadRoot.localScale = Vector3.one * (1.02f + Mathf.Sin(windTimer * 28f) * 0.025f);
                }
                SetJawOpenAngle(34f + Mathf.Sin(windTimer * 24f) * 5f);

                ApplyBarkWindForces(windDir);
                yield return new WaitForFixedUpdate();
            }

            // 3. Calm down
            NotifyDogEvent(7, mouthBlastOrigin, false);
            if (dogHeadRoot != null) dogHeadRoot.localScale = Vector3.one;
            SetJawOpenAngle(0f);
        }

        private void ApplyBarkWindForces(Vector3 windDir)
        {
            // Push loose players across the 24m x 12m tabletop; players holding cover/heavy objects resist!
            ActiveRagdollController[] players = FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None);
            foreach (ActiveRagdollController p in players)
            {
                if (p == null || p.HipsRb == null) continue;
                Vector3 pos = p.HipsRb.position;
                if (pos.y < 1.5f || Mathf.Abs(pos.x) > 12.8f || Mathf.Abs(pos.z) > 9.5f) continue;

                GrabSystem grabSys = p.GetComponent<GrabSystem>();
                PlayerGrabController propGrab = p.GetComponent<PlayerGrabController>();
                bool holdingAnchor = (grabSys != null && grabSys.HasGrabbedTarget)
                                  || (propGrab != null && propGrab.IsHoldingObject && propGrab.HeldObject != null && propGrab.HeldObject.WeightCategory == WeightCategory.Heavy);

                float windForce = holdingAnchor ? 14f : 58f;
                p.HipsRb.AddForce(windDir * windForce, ForceMode.Force);
            }

            // Push light & medium props across the tabletop
            GrabbableObject[] props = FindObjectsByType<GrabbableObject>(FindObjectsSortMode.None);
            foreach (GrabbableObject g in props)
            {
                if (g == null || g.Rb == null || g.Rb.isKinematic) continue;
                if (g.WeightCategory == WeightCategory.Heavy) continue;
                float mult = g.WeightCategory == WeightCategory.Light ? 28f : 18f;
                g.Rb.AddForce(windDir * mult, ForceMode.Force);
            }
        }

        // ===================================================================
        // NETWORK EVENTS, TELEGRAPHS, EYE TRACKING & HELPERS
        // ===================================================================

        private void NotifyDogEvent(byte evtCode, Vector3 pos, bool flag)
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && IsSpawned)
            {
                DogEventClientRpc(evtCode, pos, flag);
            }
            else
            {
                HandleLocalDogEvent(evtCode, pos, flag);
            }
        }

        [ClientRpc]
        private void DogEventClientRpc(byte evtCode, Vector3 pos, bool flag)
        {
            HandleLocalDogEvent(evtCode, pos, flag);
        }

        private void HandleLocalDogEvent(byte evtCode, Vector3 pos, bool flag)
        {
            switch (evtCode)
            {
                case 1: // Sniff Telegraph
                    AudioManager.Instance?.PlayDogSniff(pos);
                    if (biteWarningIndicator != null)
                    {
                        biteWarningIndicator.transform.position = new Vector3(pos.x, 3.04f, pos.z);
                        biteWarningIndicator.SetActive(flag);
                    }
                    ShakeLocalCamera(0.08f, 0.4f);
                    break;
                case 2: // Bite Chomp
                    AudioManager.Instance?.PlayDogChomp(pos);
                    if (biteWarningIndicator != null) biteWarningIndicator.SetActive(false);
                    ShakeLocalCamera(0.14f, 0.25f);
                    break;
                case 3: // Paw Slam Telegraph
                    AudioManager.Instance?.PlayDogBarkShort(pos);
                    if (pawShadowIndicator != null)
                    {
                        pawShadowIndicator.transform.position = new Vector3(pos.x, 3.04f, pos.z);
                        pawShadowIndicator.SetActive(flag);
                    }
                    break;
                case 4: // Paw Slam Impact
                    AudioManager.Instance?.PlayDogPawSlam(pos);
                    if (pawShadowIndicator != null) pawShadowIndicator.SetActive(false);
                    ShakeLocalCamera(0.24f, 0.35f);
                    break;
                case 5: // Bark Wind Telegraph
                    AudioManager.Instance?.PlayDogGrowlBarkWind(pos);
                    break;
                case 6: // Plush Squeak
                    AudioManager.Instance?.PlayPlushSqueak(pos);
                    break;
                case 7: // Bark Wind Particles toggle
                    if (barkWindParticles != null)
                    {
                        if (flag && !barkWindParticles.isPlaying) barkWindParticles.Play();
                        else if (!flag && barkWindParticles.isPlaying) barkWindParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }
                    if (flag) ShakeLocalCamera(0.07f, 2.2f);
                    break;
            }
        }

        private void ShakeLocalCamera(float amp, float dur)
        {
            ThirdPersonPlushCamera cam = FindFirstObjectByType<ThirdPersonPlushCamera>();
            cam?.AddShake(amp, dur);
        }

        private void UpdateEyeTracking()
        {
            if (dogEyeLeft == null && dogEyeRight == null) return;
            Vector3 target = GetPrimaryTargetPositionOnTable();
            TrackSingleEye(dogEyeLeft, _eyeLeftBaseLocalRot, target);
            TrackSingleEye(dogEyeRight, _eyeRightBaseLocalRot, target);
        }

        private static void TrackSingleEye(Transform eye, Quaternion baseRot, Vector3 worldTarget)
        {
            if (eye == null || eye.parent == null) return;
            Vector3 localDir = eye.parent.InverseTransformPoint(worldTarget) - eye.localPosition;
            if (localDir.sqrMagnitude < 0.01f) return;
            // Subtle clamped gaze offset (±16 deg) relative to aligned rest pose so pupils never hide under brows!
            float yaw = Mathf.Clamp(Mathf.Atan2(localDir.x, -localDir.y) * Mathf.Rad2Deg, -16f, 16f);
            float pitch = Mathf.Clamp(Mathf.Atan2(localDir.z, Mathf.Max(0.5f, -localDir.y)) * Mathf.Rad2Deg, -12f, 8f);
            Quaternion targetRot = baseRot * Quaternion.Euler(pitch, 0f, -yaw);
            eye.localRotation = Quaternion.Slerp(eye.localRotation, targetRot, Time.deltaTime * 6f);
        }

        private void UpdateTelegraphPulse()
        {
            float pulse = 1.0f + Mathf.Sin(Time.time * 12f) * 0.12f;
            if (pawShadowIndicator != null && pawShadowIndicator.activeSelf)
            {
                pawShadowIndicator.transform.localScale = new Vector3(3.4f * pulse, 0.02f, 3.4f * pulse);
            }
            if (biteWarningIndicator != null && biteWarningIndicator.activeSelf)
            {
                biteWarningIndicator.transform.localScale = new Vector3(3.8f * pulse, 0.02f, 3.8f * pulse);
            }
        }

        private void SetJawOpenAngle(float degrees)
        {
            if (dogJawPivot == null) return;
            dogJawPivot.localRotation = _jawBaseRot * Quaternion.AngleAxis(degrees, Vector3.right);
            if (IsServerAuthoritative() && IsNetworkReady())
            {
                NetJawAngle.Value = degrees;
            }
        }

        private void SyncServerTransformsToNetVars()
        {
            if (!IsNetworkReady()) return;
            if (dogHeadRoot != null)
            {
                NetHeadPos.Value = dogHeadRoot.position;
                NetHeadRot.Value = dogHeadRoot.rotation;
                NetHeadScale.Value = dogHeadRoot.localScale;
            }
            if (dogHeadPivot != null)
            {
                NetHeadPivotLocalPos.Value = dogHeadPivot.localPosition;
                NetHeadPivotLocalRot.Value = dogHeadPivot.localRotation;
            }
            if (dogPawRoot != null)
            {
                NetPawPos.Value = dogPawRoot.position;
                NetPawRot.Value = dogPawRoot.rotation;
            }
        }

        private void ClientApplySyncedTransforms()
        {
            if (!IsNetworkReady()) return;
            if (dogHeadRoot != null)
            {
                dogHeadRoot.position = Vector3.Lerp(dogHeadRoot.position, NetHeadPos.Value, Time.deltaTime * 16f);
                dogHeadRoot.rotation = Quaternion.Slerp(dogHeadRoot.rotation, NetHeadRot.Value, Time.deltaTime * 16f);
                dogHeadRoot.localScale = Vector3.Lerp(dogHeadRoot.localScale, NetHeadScale.Value, Time.deltaTime * 14f);
            }
            if (dogHeadPivot != null)
            {
                dogHeadPivot.localPosition = Vector3.Lerp(dogHeadPivot.localPosition, NetHeadPivotLocalPos.Value, Time.deltaTime * 16f);
                dogHeadPivot.localRotation = Quaternion.Slerp(dogHeadPivot.localRotation, NetHeadPivotLocalRot.Value, Time.deltaTime * 16f);
            }
            if (dogJawPivot != null)
            {
                dogJawPivot.localRotation = _jawBaseRot * Quaternion.AngleAxis(NetJawAngle.Value, Vector3.right);
            }
            if (dogPawRoot != null)
            {
                if (dogPawRoot.gameObject.activeSelf != NetPawVisible.Value)
                {
                    dogPawRoot.gameObject.SetActive(NetPawVisible.Value);
                }
                dogPawRoot.position = Vector3.Lerp(dogPawRoot.position, NetPawPos.Value, Time.deltaTime * 18f);
                dogPawRoot.rotation = Quaternion.Slerp(dogPawRoot.rotation, NetPawRot.Value, Time.deltaTime * 18f);
            }
            if (tableTiltRoot != null)
            {
                tableTiltRoot.localRotation = Quaternion.Slerp(tableTiltRoot.localRotation, NetTableTilt.Value, Time.deltaTime * 12f);
            }
        }

        private Vector3 GetPrimaryTargetPositionOnTable()
        {
            ActiveRagdollController[] players = FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None);
            foreach (ActiveRagdollController p in players)
            {
                if (p == null || p.HipsRb == null) continue;
                Vector3 hp = p.HipsRb.position;
                if (hp.y > 2.2f && Mathf.Abs(hp.x) < 11.2f && Mathf.Abs(hp.z) < 5.8f)
                {
                    return new Vector3(hp.x, _tableTopY + 0.05f, hp.z);
                }
            }
            return new Vector3(Random.Range(-6.0f, 6.0f), _tableTopY + 0.05f, Random.Range(-3.2f, 3.2f));
        }

        private Transform PickClosestLungeAnchor(Vector3 target)
        {
            Transform[] arr = { anchorLungeLeft, anchorLungeCenter, anchorLungeRight };
            Transform best = anchorLungeCenter;
            float bestDist = float.MaxValue;
            foreach (Transform a in arr)
            {
                if (a == null) continue;
                float d = Vector3.Distance(a.position, target);
                if (d < bestDist) { bestDist = d; best = a; }
            }
            return best;
        }

        private ActiveRagdollController FindClosestPlayerWithin(Vector3 point, float maxRadius)
        {
            ActiveRagdollController best = null;
            float bestSq = maxRadius * maxRadius;
            foreach (ActiveRagdollController p in FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None))
            {
                if (p == null || p.HipsRb == null) continue;
                float sq = (p.HipsRb.position - point).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = p; }
            }
            return best;
        }

        private bool IsFastRescuePropNearby(Vector3 point, float radius)
        {
            foreach (GrabbableObject g in FindObjectsByType<GrabbableObject>(FindObjectsSortMode.None))
            {
                if (g == null || g.Rb == null) continue;
                if (Vector3.Distance(g.transform.position, point) > radius) continue;
#if UNITY_6000_0_OR_NEWER
                if (g.Rb.linearVelocity.magnitude > 3.2f) return true;
#else
                if (g.Rb.velocity.magnitude > 3.2f) return true;
#endif
            }
            return false;
        }

        private void AutoResolveDogSubParts()
        {
            if (dogHeadRoot != null)
            {
                if (dogHeadPivot == null) dogHeadPivot = FindDescendant(dogHeadRoot, "Dog_Head_Pivot");
                if (dogEyeLeft == null) dogEyeLeft = FindDescendant(dogHeadRoot, "Dog_Eye_L");
                if (dogEyeRight == null) dogEyeRight = FindDescendant(dogHeadRoot, "Dog_Eye_R");
                if (dogJawPivot == null) dogJawPivot = FindDescendant(dogHeadRoot, "Dog_Jaw_Pivot");
                if (anchorDogMouth == null) anchorDogMouth = FindDescendant(dogHeadRoot, "Anchor_DogMouth");
            }
        }

        private void EnsureVisualIndicators()
        {
            if (pawShadowIndicator == null)
            {
                pawShadowIndicator = CreateTelegraphDisc("PawSlam_ShadowDisc", new Color(0.85f, 0.14f, 0.14f, 0.58f));
            }
            if (biteWarningIndicator == null)
            {
                biteWarningIndicator = CreateTelegraphDisc("SniffBite_WarningDisc", new Color(1.0f, 0.52f, 0.12f, 0.52f));
            }
            if (barkWindParticles == null)
            {
                GameObject wgo = new GameObject("BarkWind_Particles");
                wgo.transform.SetParent(transform, false);
                wgo.transform.position = anchorWatchPos != null ? anchorWatchPos.position + Vector3.down * 0.4f : new Vector3(0f, 4.0f, 8.5f);
                wgo.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                barkWindParticles = wgo.AddComponent<ParticleSystem>();
                barkWindParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = barkWindParticles.main;
                main.loop = true;
                main.playOnAwake = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.05f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(14f, 20f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.45f);
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(1f, 1f, 1f, 0.65f),
                    new Color(0.85f, 0.94f, 1f, 0.45f));
                main.maxParticles = 140;

                var emission = barkWindParticles.emission;
                emission.rateOverTime = 75f;

                var shape = barkWindParticles.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 26f;
                shape.radius = 1.6f;

                ParticleSystemRenderer psr = wgo.GetComponent<ParticleSystemRenderer>();
                psr.renderMode = ParticleSystemRenderMode.Stretch;
                psr.lengthScale = 4.5f;
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
                if (sh != null)
                {
                    Material m = new Material(sh);
                    m.SetColor("_BaseColor", new Color(0.95f, 0.98f, 1f, 0.55f));
                    psr.sharedMaterial = m;
                }
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private GameObject CreateTelegraphDisc(string name, Color col)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(3.4f, 0.02f, 3.4f);
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);

            Renderer r = go.GetComponent<Renderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (sh != null)
            {
                Material m = new Material(sh);
                m.SetColor("_BaseColor", col);
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3000;
                r.sharedMaterial = m;
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go;
        }

        private static Transform FindDescendant(Transform root, string targetName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == targetName) return t;
            }
            return null;
        }

        private bool IsServerAuthoritative()
        {
            return NetworkManager.Singleton == null
                || !NetworkManager.Singleton.IsListening
                || IsServer;
        }

        private bool IsNetworkReady()
        {
            return NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && IsSpawned;
        }

        private void WriteNetAttack(byte val) { if (IsNetworkReady()) NetAttackType.Value = val; }
        private void WriteNetPawVisible(bool vis) { if (IsNetworkReady()) NetPawVisible.Value = vis; }
        private void WriteNetTableTilt(Quaternion q) { if (IsNetworkReady()) NetTableTilt.Value = q; }
    }
}
