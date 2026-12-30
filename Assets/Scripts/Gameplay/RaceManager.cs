using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlushWorld.Audio;
using PlushWorld.Camera;
using PlushWorld.Core;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;
using PlushWorld.UI;
using PlushWorld.Vehicles;

namespace PlushWorld.Racing
{
    /// <summary>
    /// Full 2-lap Mario-Kart / Party-Animals race director for Map_PlushCircuit:
    ///   - Auto-spawns players already mounted on color-coded Plush_MiniBikes at Anchor_GridSpawn_01..08
    ///   - Locks dismount during the race
    ///   - Runs 3-2-1-VAI! countdown synced with the 3 emissive traffic lights on Race_StartFinish_Arch
    ///   - Enforces sequential checkpoint validation (Anchor_Checkpoint_00..10) for 2 clean laps
    ///   - Anti-stuck / fall-out respawn (Y < -10m, R key, or flipped > 2.5s) back to last valid checkpoint
    ///   - Renders PlushWorld cardboard/cartoon Racing HUD (Position, Lap, Timer, Speed/Boost, Results)
    ///   - Celebrates finish and automatically returns to LobbyArena.
    /// </summary>
    public class RaceManager : MonoBehaviour
    {
        public static RaceManager Instance { get; private set; }

        private static readonly Color[] PlayerBikeColors =
        {
            new Color(0.96f, 0.73f, 0.18f, 1f), // P1 Amarelo
            new Color(0.18f, 0.53f, 0.87f, 1f), // P2 Azul
            new Color(0.98f, 0.42f, 0.62f, 1f), // P3 Rosa
            new Color(0.22f, 0.76f, 0.45f, 1f), // P4 Verde
            new Color(0.98f, 0.54f, 0.17f, 1f), // P5 Laranja
            new Color(0.61f, 0.35f, 0.71f, 1f), // P6 Roxo
            new Color(0.91f, 0.28f, 0.24f, 1f), // P7 Vermelho
            new Color(0.14f, 0.78f, 0.84f, 1f), // P8 Ciano
        };

        public enum RaceState
        {
            Preparing,
            Countdown,
            Racing,
            Finished
        }

        public class RacerEntry
        {
            public int SlotIndex;
            public string DisplayName;
            public ActiveRagdollController Rider;
            public MiniBikeController Bike;
            public BikeRiderHandler RiderHandler;
            public bool IsLocal;
            public int CurrentLap = 1;
            public int HighestSequentialCheckpoint = 0; // 0..N-1 within current lap
            public int LastValidCheckpoint = 0;
            public bool Finished;
            public float FinishTime;
            public int FinishRank;
            public float UpsideDownTimer;
        }

        [Header("Track References (Auto-Wired by PlushCircuitSetupModule)")]
        [SerializeField] private GameObject miniBikePrefab;
        [SerializeField] private GameObject kartPrefab;
        [SerializeField] private GameObject fallbackGiraPrefab;
        [SerializeField] private Transform[] gridSpawns = new Transform[8];
        [SerializeField] private RaceCheckpoint[] checkpoints;
        [SerializeField] private Renderer startArchRenderer;
        [SerializeField] private TMP_FontAsset hudFont;
        [SerializeField] private Sprite panelCardboardSprite;
        [SerializeField] private Sprite panelCreamSprite;

        [Header("Race Rules")]
        [SerializeField, Min(1)] private int totalLaps = 2;
        [SerializeField, Min(1f)] private float countdownDuration = 3.5f;
        [SerializeField, Min(2f)] private float postFirstFinishWaitSeconds = 10f;
        [SerializeField, Min(1f)] private float resultsDisplaySeconds = 4.5f;
        [SerializeField] private float fallOutMinY = -10f;
        [SerializeField] private float upsideDownRespawnDelay = 2.5f;

        private readonly List<RacerEntry> _racers = new List<RacerEntry>();
        private readonly Dictionary<MiniBikeController, RacerEntry> _byBike = new Dictionary<MiniBikeController, RacerEntry>();
        private readonly Dictionary<ActiveRagdollController, RacerEntry> _byRider = new Dictionary<ActiveRagdollController, RacerEntry>();

        private Material _redLightMat;
        private Material _yellowLightMat;
        private Material _greenLightMat;

        private float _raceStartTime;
        private float _firstFinishTime = -1f;
        private bool _returnScheduled;
        private int _finishedCount;
        private float _bannerHideTime = -1f;

        // Runtime HUD references
        private Canvas _hudCanvas;
        private TMP_Text _positionText;
        private TMP_Text _lapText;
        private TMP_Text _timerText;
        private TMP_Text _speedText;
        private Image _boostFillImage;
        private TMP_Text _boostHintText;
        private GameObject _centerBannerRoot;
        private TMP_Text _centerBannerText;
        private GameObject _resultsRoot;
        private TMP_Text _resultsBodyText;
        private TMP_Text _resultsFooterText;

        public RaceState CurrentState { get; private set; } = RaceState.Preparing;
        public MiniBikeController LocalBike => LocalRacer?.Bike;
        public RacerEntry LocalRacer { get; private set; }
        public int TotalLaps => totalLaps;
        public int CheckpointCount => checkpoints != null ? checkpoints.Length : 0;
        public IReadOnlyList<RacerEntry> Racers => _racers;

        public void ConfigureTrackReferences(
            GameObject bikePrefab,
            GameObject soloFallbackPlayerPrefab,
            Transform[] spawnPoints,
            RaceCheckpoint[] orderedCheckpoints,
            Renderer archRenderer,
            TMP_FontAsset fontAsset,
            Sprite cardboardSprite,
            Sprite creamSprite,
            GameObject kartPref = null)
        {
            miniBikePrefab = bikePrefab;
            kartPrefab = kartPref;
            fallbackGiraPrefab = soloFallbackPlayerPrefab;
            gridSpawns = spawnPoints;
            checkpoints = orderedCheckpoints;
            startArchRenderer = archRenderer;
            hudFont = fontAsset;
            panelCardboardSprite = cardboardSprite;
            panelCreamSprite = creamSprite;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private IEnumerator Start()
        {
            ResolveTrafficLightMaterials();
            BuildRacingHud();
            SetTrafficLights(red: false, yellow: false, green: false);

            // Wait 2 frames so Netcode players or local scene initialization settles cleanly
            yield return null;
            yield return null;

            SpawnAndMountRacersOnGrid();
            yield return StartCoroutine(CountdownRoutine());
        }

        private void SpawnAndMountRacersOnGrid()
        {
            _racers.Clear();
            _byBike.Clear();
            _byRider.Clear();

            List<ActiveRagdollController> players = new List<ActiveRagdollController>(
                FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None));

            // Solo direct Play Mode fallback (if Map_PlushCircuit is tested directly without entering via Lobby)
            if (players.Count == 0 && fallbackGiraPrefab != null)
            {
                Vector3 fallbackPos = GetGridSpawnPosition(0);
                Quaternion fallbackRot = GetGridSpawnRotation(0);
                GameObject soloGo = Instantiate(fallbackGiraPrefab, fallbackPos, fallbackRot);
                soloGo.name = "SoloTest_Gira";
                ActiveRagdollController ragdoll = soloGo.GetComponent<ActiveRagdollController>();
                if (ragdoll != null) players.Add(ragdoll);
            }

            // Sort deterministically by NetworkPlushPlayer slot (or instance id)
            players.Sort((a, b) =>
            {
                int sa = a.TryGetComponent(out NetworkPlushPlayer na) ? na.PlayerSlot.Value : 0;
                int sb = b.TryGetComponent(out NetworkPlushPlayer nb) ? nb.PlayerSlot.Value : 0;
                return sa != sb ? sa.CompareTo(sb) : a.GetInstanceID().CompareTo(b.GetInstanceID());
            });

            for (int i = 0; i < players.Count; i++)
            {
                ActiveRagdollController rider = players[i];
                if (rider == null) continue;

                NetworkPlushPlayer netPlayer = rider.GetComponent<NetworkPlushPlayer>();
                int slot = netPlayer != null ? netPlayer.PlayerSlot.Value : i;
                string displayName = netPlayer != null
                    ? netPlayer.DisplayName
                    : SessionLaunchConfig.GetSavedPlayerName();

                bool isLocal = IsLocalPlayer(rider);
                Vector3 spawnPos = GetGridSpawnPosition(slot);
                Quaternion spawnRot = GetGridSpawnRotation(slot);

                int vehicleIdx = (netPlayer != null && netPlayer.IsSpawned)
                    ? netPlayer.VehicleIndex.Value
                    : OnlineSessionController.GetSavedVehicleIndex();
                bool useKart = vehicleIdx == 1 && kartPrefab != null;
                GameObject chosenPrefab = useKart ? kartPrefab : miniBikePrefab;

                if (chosenPrefab == null)
                {
                    Debug.LogError("[RaceManager] Vehicle prefab is null! Run PlushWorld > Setup Complete Game.");
                    continue;
                }

                GameObject bikeGo = Instantiate(chosenPrefab, spawnPos, spawnRot);
                bikeGo.name = useKart
                    ? $"RaceKart_P{slot + 1}_{displayName}"
                    : $"RaceBike_P{slot + 1}_{displayName}";

                MiniBikeController bike = bikeGo.GetComponent<MiniBikeController>();
                BikeRiderHandler riderHandler = bikeGo.GetComponent<BikeRiderHandler>();
                if (bike == null || riderHandler == null) continue;

                // Apply distinct per-player paint color & lock controls + disable dismount for race mode!
                bike.SetPaintColor(PlayerBikeColors[Mathf.Abs(slot) % PlayerBikeColors.Length]);
                bike.ControlsLocked = true;
                riderHandler.SetRaceMode(true);
                riderHandler.Mount(rider);

                RacerEntry entry = new RacerEntry
                {
                    SlotIndex = slot,
                    DisplayName = displayName,
                    Rider = rider,
                    Bike = bike,
                    RiderHandler = riderHandler,
                    IsLocal = isLocal,
                    CurrentLap = 1,
                    HighestSequentialCheckpoint = 0,
                    LastValidCheckpoint = 0,
                };

                _racers.Add(entry);
                _byBike[bike] = entry;
                _byRider[rider] = entry;

                if (isLocal || LocalRacer == null)
                {
                    LocalRacer = entry;
                    AttachRaceCameraToLocalBike(rider, bike, spawnRot.eulerAngles.y);
                }
            }

            UpdateHudValues();
        }

        private void AttachRaceCameraToLocalBike(ActiveRagdollController rider, MiniBikeController bike, float yaw)
        {
            ThirdPersonPlushCamera cam = null;
            if (UnityEngine.Camera.main != null)
            {
                cam = UnityEngine.Camera.main.GetComponent<ThirdPersonPlushCamera>();
                if (cam == null) cam = UnityEngine.Camera.main.gameObject.AddComponent<ThirdPersonPlushCamera>();
            }
            if (cam == null) cam = FindFirstObjectByType<ThirdPersonPlushCamera>();
            if (cam == null) return;

            int envLayer = LayerMask.NameToLayer("Environment");
            int envMask = (1 << 0) | (envLayer >= 0 ? (1 << envLayer) : 0);
            cam.ConfigureTarget(rider, rider.GetComponent<PlushWorld.Input.PlushInputHandler>(), new Rect(0f, 0f, 1f, 1f), envMask);
            cam.SetVehicleTarget(bike.transform, 1.55f, 1.25f);
            cam.SnapBehindYaw(yaw);
        }

        private IEnumerator CountdownRoutine()
        {
            CurrentState = RaceState.Countdown;
            float step = Mathf.Max(0.45f, (countdownDuration - 0.5f) / 3f);

            // 3 -> Red light ON
            SetTrafficLights(red: true, yellow: false, green: false);
            PlushBannerHUD.ShowBanner("3", null, PlushBannerType.Countdown, step + 0.12f);
            AudioManager.Instance?.PlayRaceCountdownBeep();
            yield return new WaitForSeconds(step);

            // 2 -> Red + Yellow lights ON
            SetTrafficLights(red: true, yellow: true, green: false);
            PlushBannerHUD.ShowBanner("2", null, PlushBannerType.Countdown, step + 0.12f);
            AudioManager.Instance?.PlayRaceCountdownBeep();
            yield return new WaitForSeconds(step);

            // 1 -> Yellow bright
            SetTrafficLights(red: true, yellow: true, green: false);
            PlushBannerHUD.ShowBanner("1", null, PlushBannerType.Countdown, step + 0.12f);
            AudioManager.Instance?.PlayRaceCountdownBeep();
            yield return new WaitForSeconds(step);

            // JÁ! -> Green light ON + unlock all vehicles!
            SetTrafficLights(red: false, yellow: false, green: true);
            PlushBannerHUD.ShowBanner("JÁ!", null, PlushBannerType.Victory, 1.05f);
            AudioManager.Instance?.PlayRaceGo();

            CurrentState = RaceState.Racing;
            _raceStartTime = Time.time;

            for (int i = 0; i < _racers.Count; i++)
            {
                if (_racers[i].Bike != null)
                {
                    _racers[i].Bike.ControlsLocked = false;
                }
            }
        }

        private void Update()
        {
            if (_centerBannerRoot != null && _centerBannerRoot.activeSelf && _bannerHideTime > 0f && Time.time >= _bannerHideTime)
            {
                _centerBannerRoot.SetActive(false);
                _bannerHideTime = -1f;
            }

            if (CurrentState == RaceState.Racing)
            {
                UpdateAntiStuckAndManualRespawn();
                CheckAutoFinishTimeout();
            }

            UpdateHudValues();
        }

        private void UpdateAntiStuckAndManualRespawn()
        {
            bool manualRPressed = false;
            if (PlushWorld.Input.InputRebindManager.Instance != null && PlushWorld.Input.InputRebindManager.Instance.VehicleRespawnTrack != null)
            {
                manualRPressed = PlushWorld.Input.InputRebindManager.Instance.VehicleRespawnTrack.WasPressedThisFrame();
            }
            else
            {
                manualRPressed = Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
                if (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame)
                {
                    manualRPressed = true;
                }
            }

            for (int i = 0; i < _racers.Count; i++)
            {
                RacerEntry r = _racers[i];
                if (r.Finished || r.Bike == null) continue;

                bool fellOut = r.Bike.transform.position.y < fallOutMinY;
                float tilt = Vector3.Angle(r.Bike.transform.up, Vector3.up);
                if (tilt > 65f) r.UpsideDownTimer += Time.deltaTime;
                else r.UpsideDownTimer = 0f;

                bool stuckFlipped = r.UpsideDownTimer >= upsideDownRespawnDelay;
                bool wantsManual = r.IsLocal && manualRPressed;

                if (fellOut || stuckFlipped || wantsManual)
                {
                    r.UpsideDownTimer = 0f;
                    RespawnRacerAtLastCheckpoint(r);
                }
            }
        }

        public void RespawnRacerAtLastCheckpoint(RacerEntry racer)
        {
            if (racer == null || racer.Bike == null) return;

            Vector3 targetPos;
            Quaternion targetRot;

            if (checkpoints != null && checkpoints.Length > 0)
            {
                int idx = Mathf.Clamp(racer.LastValidCheckpoint, 0, checkpoints.Length - 1);
                RaceCheckpoint cp = checkpoints[idx];
                targetPos = cp != null ? cp.RespawnPosition : GetGridSpawnPosition(racer.SlotIndex);
                targetRot = cp != null ? cp.RespawnRotation : GetGridSpawnRotation(racer.SlotIndex);
            }
            else
            {
                targetPos = GetGridSpawnPosition(racer.SlotIndex);
                targetRot = GetGridSpawnRotation(racer.SlotIndex);
            }

            racer.Bike.ResetToCheckpoint(targetPos, targetRot);
        }

        public MiniBikeController GetBikeForRider(ActiveRagdollController rider)
        {
            if (rider != null && _byRider.TryGetValue(rider, out RacerEntry entry))
            {
                return entry.Bike;
            }
            return null;
        }

        public void NotifyCheckpointPassed(MiniBikeController bike, int cpIndex)
        {
            if (CurrentState != RaceState.Racing) return;
            if (bike == null || !_byBike.TryGetValue(bike, out RacerEntry racer)) return;
            if (racer.Finished) return;

            int totalCps = checkpoints != null ? checkpoints.Length : 0;
            if (totalCps <= 1) return;

            // Sequential forward checkpoint progression (allows skipping at most 1 missed trigger on big jumps)
            if (cpIndex > 0)
            {
                if (cpIndex > racer.HighestSequentialCheckpoint && cpIndex <= racer.HighestSequentialCheckpoint + 2)
                {
                    racer.HighestSequentialCheckpoint = cpIndex;
                    racer.LastValidCheckpoint = cpIndex;
                }
                return;
            }

            // Crossing Finish Line (cpIndex == 0): require passing at least 75% of track checkpoints sequentially (no reverse cheating!)
            int minRequiredCp = Mathf.Max(1, Mathf.FloorToInt((totalCps - 1) * 0.75f));
            if (racer.HighestSequentialCheckpoint < minRequiredCp)
            {
                return;
            }

            // Valid lap completed!
            racer.LastValidCheckpoint = 0;
            racer.HighestSequentialCheckpoint = 0;

            if (racer.CurrentLap < totalLaps)
            {
                racer.CurrentLap++;
                if (racer.IsLocal)
                {
                    PlushBannerHUD.ShowBanner("VOLTA FINAL!", null, PlushBannerType.FinalLap, 2.2f);
                    AudioManager.Instance?.PlayRaceLap();
                }
            }
            else
            {
                CompleteRacerFinish(racer);
            }
        }

        private void CompleteRacerFinish(RacerEntry racer)
        {
            if (racer.Finished) return;

            racer.Finished = true;
            racer.FinishTime = Mathf.Max(0f, Time.time - _raceStartTime);
            _finishedCount++;
            racer.FinishRank = _finishedCount;

            if (_firstFinishTime < 0f)
            {
                _firstFinishTime = Time.time;
            }

            if (racer.Bike != null)
            {
                racer.Bike.ControlsLocked = true;
            }

            if (racer.IsLocal)
            {
                PlushBannerHUD.ShowBanner($"{racer.FinishRank}.º LUGAR!", "CORRIDA TERMINADA!", PlushBannerType.Victory, 2.5f);
                AudioManager.Instance?.PlayRaceFinish();
                ThirdPersonPlushCamera cam = UnityEngine.Camera.main != null
                    ? UnityEngine.Camera.main.GetComponent<ThirdPersonPlushCamera>()
                    : FindFirstObjectByType<ThirdPersonPlushCamera>();
                if (cam != null && racer.Bike != null)
                {
                    cam.SetDynamicBoostFov(false);
                    cam.SetCelebrationOrbit(racer.Bike.transform);
                }
            }

            if (_finishedCount >= _racers.Count && !_returnScheduled)
            {
                StartCoroutine(ShowResultsAndReturnToLobbyRoutine());
            }
        }

        private void CheckAutoFinishTimeout()
        {
            if (_firstFinishTime < 0f || _returnScheduled) return;
            if (Time.time - _firstFinishTime >= postFirstFinishWaitSeconds)
            {
                // Auto-classify remaining racers by progress
                List<RacerEntry> sorted = GetSortedStandings();
                for (int i = 0; i < sorted.Count; i++)
                {
                    if (!sorted[i].Finished)
                    {
                        sorted[i].Finished = true;
                        sorted[i].FinishTime = Time.time - _raceStartTime;
                        _finishedCount++;
                        sorted[i].FinishRank = _finishedCount;
                        if (sorted[i].Bike != null) sorted[i].Bike.ControlsLocked = true;
                    }
                }
                StartCoroutine(ShowResultsAndReturnToLobbyRoutine());
            }
        }

        private IEnumerator ShowResultsAndReturnToLobbyRoutine()
        {
            if (_returnScheduled) yield break;
            _returnScheduled = true;
            CurrentState = RaceState.Finished;

            ShowResultsPanel();

            float remain = resultsDisplaySeconds;
            while (remain > 0f)
            {
                if (_resultsFooterText != null)
                {
                    _resultsFooterText.text = $"A voltar ao Lobby em {Mathf.CeilToInt(remain)}s...";
                }
                remain -= Time.deltaTime;
                yield return null;
            }

            // Dismount riders cleanly before scene change so player objects survive scene load cleanly
            for (int i = 0; i < _racers.Count; i++)
            {
                if (_racers[i].RiderHandler != null && _racers[i].RiderHandler.IsMounted)
                {
                    _racers[i].RiderHandler.Dismount();
                }
            }

            if (OnlineSessionController.Instance != null &&
                NetworkManager.Singleton != null &&
                NetworkManager.Singleton.IsListening)
            {
                // Only Host/Server loads the Lobby scene via NetworkSceneManager so all connected clients transition in sync!
                if (NetworkManager.Singleton.IsServer)
                {
                    OnlineSessionController.Instance.ReturnToLobby();
                }
            }
            else
            {
                SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
            }
        }

        public List<RacerEntry> GetSortedStandings()
        {
            List<RacerEntry> list = new List<RacerEntry>(_racers);
            list.Sort((a, b) =>
            {
                if (a.Finished && b.Finished) return a.FinishRank.CompareTo(b.FinishRank);
                if (a.Finished != b.Finished) return a.Finished ? -1 : 1;
                return ComputeProgressScore(b).CompareTo(ComputeProgressScore(a));
            });
            return list;
        }

        private float ComputeProgressScore(RacerEntry r)
        {
            int totalCps = checkpoints != null ? checkpoints.Length : 1;
            float baseScore = r.CurrentLap * 10000f + r.HighestSequentialCheckpoint * 100f;

            if (checkpoints != null && totalCps > 1 && r.Bike != null)
            {
                int nextIdx = (r.HighestSequentialCheckpoint + 1) % totalCps;
                RaceCheckpoint nextCp = checkpoints[nextIdx];
                if (nextCp != null)
                {
                    float dist = Vector3.Distance(r.Bike.transform.position, nextCp.transform.position);
                    baseScore += Mathf.Clamp(95f - dist, 0f, 95f);
                }
            }
            return baseScore;
        }

        private Vector3 GetGridSpawnPosition(int slot)
        {
            if (gridSpawns != null && gridSpawns.Length > 0)
            {
                Transform t = gridSpawns[Mathf.Abs(slot) % gridSpawns.Length];
                if (t != null) return t.position + Vector3.up * 0.08f;
            }
            return new Vector3(0f, 0.2f, 0f);
        }

        private Quaternion GetGridSpawnRotation(int slot)
        {
            if (gridSpawns != null && gridSpawns.Length > 0)
            {
                Transform t = gridSpawns[Mathf.Abs(slot) % gridSpawns.Length];
                if (t != null) return Quaternion.Euler(0f, t.eulerAngles.y, 0f);
            }
            return Quaternion.identity;
        }

        private static bool IsLocalPlayer(ActiveRagdollController ragdoll)
        {
            NetworkBehaviour nb = ragdoll.GetComponent<NetworkBehaviour>();
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && nb != null)
            {
                return nb.IsOwner;
            }
            return true;
        }

        // -------------------------------------------------------------------
        // Traffic Light Emissives on Race_StartFinish_Arch
        // -------------------------------------------------------------------

        private void ResolveTrafficLightMaterials()
        {
            if (startArchRenderer == null)
            {
                GameObject arch = GameObject.Find("Race_StartFinish_Arch");
                if (arch != null) startArchRenderer = arch.GetComponentInChildren<Renderer>();
            }
            if (startArchRenderer == null) return;

            Material[] mats = startArchRenderer.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string n = mats[i].name;
                if (n.Contains("Mat_GlowRed")) _redLightMat = mats[i];
                else if (n.Contains("Mat_Boost_YellowGlow")) _yellowLightMat = mats[i];
                else if (n.Contains("Mat_GlowGreen")) _greenLightMat = mats[i];
            }
        }

        private void SetTrafficLights(bool red, bool yellow, bool green)
        {
            ApplyLampState(_redLightMat, red, new Color(1.0f, 0.16f, 0.14f, 1f));
            ApplyLampState(_yellowLightMat, yellow, new Color(1.0f, 0.84f, 0.16f, 1f));
            ApplyLampState(_greenLightMat, green, new Color(0.18f, 0.96f, 0.34f, 1f));
        }

        private static void ApplyLampState(Material mat, bool lit, Color color)
        {
            if (mat == null) return;
            if (lit)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * 4.5f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color * 0.22f);
            }
        }

        // -------------------------------------------------------------------
        // PlushWorld Cartoon Racing HUD (uGUI Canvas)
        // -------------------------------------------------------------------

        private void BuildRacingHud()
        {
            GameObject canvasGo = new GameObject("PlushCircuit_RaceHUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _hudCanvas = canvasGo.GetComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Color cardboardBg = new Color(0.78f, 0.61f, 0.43f, 0.96f);
            Color creamBg = new Color(0.98f, 0.95f, 0.88f, 0.96f);
            Color darkBrown = new Color(0.24f, 0.15f, 0.08f, 1f);

            // 1. TOP-LEFT: Position + Lap Card (clear below NetworkLobbyUI top bar!)
            RectTransform tlPanel = CreateHudPanel(canvasGo.transform, "HUD_PositionLap",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -74f), new Vector2(320f, 146f), panelCardboardSprite, cardboardBg);

            RectTransform tlInner = CreateHudPanel(tlPanel, "Inner",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-26f, -26f), panelCreamSprite, creamBg);

            _positionText = CreateHudText(tlInner, "PosText", "1.º / 1", 48, new Color(0.86f, 0.34f, 0.18f, 1f),
                new Vector2(0f, 0.38f), new Vector2(1f, 0.96f), TextAlignmentOptions.Center);
            _lapText = CreateHudText(tlInner, "LapText", "VOLTA 1 / 2", 26, darkBrown,
                new Vector2(0f, 0.06f), new Vector2(1f, 0.42f), TextAlignmentOptions.Center);

            // 2. TOP-RIGHT: Race Timer Card (clear below NetworkLobbyUI scoreboard!)
            RectTransform trPanel = CreateHudPanel(canvasGo.transform, "HUD_Timer",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-28f, -74f), new Vector2(276f, 96f), panelCardboardSprite, cardboardBg);

            RectTransform trInner = CreateHudPanel(trPanel, "Inner",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-24f, -24f), panelCreamSprite, creamBg);

            _timerText = CreateHudText(trInner, "TimerText", "00:00.00", 38, darkBrown,
                Vector2.zero, Vector2.one, TextAlignmentOptions.Center);

            // 3. BOTTOM-RIGHT: Speed + Boost Charge Bar Card (clear above bottom hint bar!)
            RectTransform brPanel = CreateHudPanel(canvasGo.transform, "HUD_SpeedBoost",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-28f, 74f), new Vector2(330f, 146f), panelCardboardSprite, cardboardBg);

            RectTransform brInner = CreateHudPanel(brPanel, "Inner",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-24f, -24f), panelCreamSprite, creamBg);

            _speedText = CreateHudText(brInner, "SpeedText", "0 KM/H", 36, darkBrown,
                new Vector2(0f, 0.50f), new Vector2(1f, 0.96f), TextAlignmentOptions.Center);

            // Boost Bar Track + Fill
            GameObject barBgGo = new GameObject("BoostBar_Bg", typeof(RectTransform), typeof(Image));
            barBgGo.transform.SetParent(brInner, false);
            RectTransform barBgRt = barBgGo.GetComponent<RectTransform>();
            barBgRt.anchorMin = new Vector2(0.08f, 0.28f);
            barBgRt.anchorMax = new Vector2(0.92f, 0.48f);
            barBgRt.offsetMin = Vector2.zero;
            barBgRt.offsetMax = Vector2.zero;
            barBgGo.GetComponent<Image>().color = new Color(0.22f, 0.24f, 0.30f, 0.9f);

            GameObject barFillGo = new GameObject("BoostBar_Fill", typeof(RectTransform), typeof(Image));
            barFillGo.transform.SetParent(barBgGo.transform, false);
            RectTransform barFillRt = barFillGo.GetComponent<RectTransform>();
            barFillRt.anchorMin = Vector2.zero;
            barFillRt.anchorMax = Vector2.one;
            barFillRt.offsetMin = new Vector2(3f, 3f);
            barFillRt.offsetMax = new Vector2(-3f, -3f);
            _boostFillImage = barFillGo.GetComponent<Image>();
            _boostFillImage.type = Image.Type.Filled;
            _boostFillImage.fillMethod = Image.FillMethod.Horizontal;
            _boostFillImage.fillAmount = 0f;
            _boostFillImage.color = MiniBikeController.DriftColorCharging;

            _boostHintText = CreateHudText(brInner, "BoostHint", "DRIFT", 17, new Color(0.32f, 0.22f, 0.14f, 1f),
                new Vector2(0f, 0.06f), new Vector2(1f, 0.26f), TextAlignmentOptions.Center);

            // 4. CENTER BANNER: Handled cleanly by unified PlushBannerHUD (zero dark background boxes!)
            _centerBannerRoot = null;
            _centerBannerText = null;

            // 5. RESULTS OVERLAY CARD
            RectTransform resRt = CreateHudPanel(canvasGo.transform, "HUD_Results",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(640f, 430f), panelCardboardSprite, cardboardBg);
            _resultsRoot = resRt.gameObject;

            RectTransform resInner = CreateHudPanel(resRt, "Inner",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-24f, -24f), panelCreamSprite, creamBg);

            CreateHudText(resInner, "Title", "RESULTADOS DA CORRIDA", 38, new Color(0.86f, 0.34f, 0.18f, 1f),
                new Vector2(0f, 0.80f), new Vector2(1f, 0.96f), TextAlignmentOptions.Center);

            _resultsBodyText = CreateHudText(resInner, "Standings", "", 28, darkBrown,
                new Vector2(0.08f, 0.18f), new Vector2(0.92f, 0.78f), TextAlignmentOptions.TopLeft);

            _resultsFooterText = CreateHudText(resInner, "Footer", "A voltar ao Lobby...", 24, new Color(0.18f, 0.45f, 0.65f, 1f),
                new Vector2(0f, 0.04f), new Vector2(1f, 0.16f), TextAlignmentOptions.Center);

            _resultsRoot.SetActive(false);
        }

        private void ShowCenterBanner(string text, Color color, float duration)
        {
            PlushBannerHUD.ShowBanner(text, null, PlushBannerType.Countdown, duration);
        }

        private void ShowResultsPanel()
        {
            if (_resultsRoot == null || _resultsBodyText == null) return;
            List<RacerEntry> standings = GetSortedStandings();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < standings.Count; i++)
            {
                RacerEntry r = standings[i];
                sb.AppendLine($"{i + 1}.º  {r.DisplayName}   —   {FormatRaceTime(r.FinishTime)}");
            }
            _resultsBodyText.text = sb.ToString();
            _resultsRoot.SetActive(true);
        }

        private void UpdateHudValues()
        {
            if (LocalRacer == null) return;

            List<RacerEntry> standings = GetSortedStandings();
            int rank = Mathf.Max(1, standings.IndexOf(LocalRacer) + 1);
            int total = Mathf.Max(1, standings.Count);

            if (_positionText != null) _positionText.text = $"{rank}.º / {total}";
            if (_lapText != null) _lapText.text = $"VOLTA {Mathf.Min(LocalRacer.CurrentLap, totalLaps)} / {totalLaps}";

            if (_timerText != null)
            {
                float elapsed = CurrentState == RaceState.Racing
                    ? Mathf.Max(0f, Time.time - _raceStartTime)
                    : (LocalRacer.Finished ? LocalRacer.FinishTime : 0f);
                _timerText.text = FormatRaceTime(elapsed);
            }

            if (LocalRacer.Bike != null)
            {
                MiniBikeController bike = LocalRacer.Bike;
                if (_speedText != null)
                {
                    _speedText.text = $"{Mathf.RoundToInt(bike.SpeedKmh)} KM/H";
                }
                if (_boostFillImage != null)
                {
                    if (bike.IsBoosting)
                    {
                        _boostFillImage.fillAmount = 1f;
                        int bTier = bike.ActiveBoostTier;
                        _boostFillImage.color = bTier > 0
                            ? MiniBikeController.GetDriftTierColor(bTier)
                            : new Color(0.18f, 0.90f, 1.0f, 1f);
                        if (_boostHintText != null)
                        {
                            _boostHintText.text = bTier >= 3 ? "ULTRA MINI-TURBO!"
                                : (bTier == 2 ? "SUPER MINI-TURBO!"
                                : (bTier == 1 ? "MINI-TURBO!" : "TURBO!"));
                        }
                    }
                    else if (bike.IsDrifting)
                    {
                        _boostFillImage.fillAmount = bike.DriftChargeNormalized;
                        _boostFillImage.color = MiniBikeController.GetDriftTierColor(bike.DriftTier);
                        if (_boostHintText != null)
                        {
                            _boostHintText.text = bike.DriftTier >= 3 ? "ULTRA!"
                                : (bike.DriftTier == 2 ? "SUPER!"
                                : (bike.DriftTier == 1 ? "MINI-TURBO!" : "DRIFT..."));
                        }
                    }
                    else
                    {
                        _boostFillImage.fillAmount = 0f;
                        _boostFillImage.color = MiniBikeController.DriftColorCharging;
                        if (_boostHintText != null)
                        {
                            _boostHintText.text = "DRIFT";
                        }
                    }
                }
            }
        }

        private static string FormatRaceTime(float seconds)
        {
            int mins = Mathf.FloorToInt(seconds / 60f);
            float secs = seconds - mins * 60f;
            return $"{mins:00}:{secs:00.00}";
        }

        private static RectTransform CreateHudPanel(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            Sprite sprite,
            Color tint)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            Image img = go.GetComponent<Image>();
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            else
            {
                img.color = tint;
            }
            img.raycastTarget = false;
            return rt;
        }

        private TMP_Text CreateHudText(
            Transform parent,
            string name,
            string text,
            float fontSize,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = new Vector2(10f, 4f);
            rt.offsetMax = new Vector2(-10f, -4f);

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (hudFont != null) tmp.font = hudFont;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
