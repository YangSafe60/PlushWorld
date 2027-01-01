using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlushWorld.Input;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;
using PlushWorld.Vehicles;

namespace PlushWorld.Camera
{
    /// <summary>
    /// Automatic 0..4 player Split-Screen camera manager for Phone Party Mode
    /// (`GameSessionConfig.IsPhonePartyMode == true`) across Lobby, Map_TheClawMachine,
    /// Map_BackyardNightmare, and Map_PlushCircuit:
    ///   - 0 players: 1 scenic panoramic camera Rect(0, 0, 1, 1)
    ///   - 1 player : 1 follow camera Rect(0, 0, 1, 1)
    ///   - 2 players: Top (0, 0.5, 1, 0.5) & Bottom (0, 0, 1, 0.5)
    ///   - 3 players: 2x2 grid (P1 TL, P2 TR, P3 BL, Panoramic Overview BR)
    ///   - 4 players: 2x2 equal grid (P1 TL, P2 TR, P3 BL, P4 BR)
    /// Guarantees strictly 1 active AudioListener and thin dark divider lines when >= 2 players.
    /// </summary>
    public class SplitScreenCameraManager : MonoBehaviour
    {
        public static SplitScreenCameraManager Instance { get; private set; }

        private readonly UnityEngine.Camera[] _extraCams = new UnityEngine.Camera[3];
        private readonly Vector3[] _camVel = new Vector3[4];
        private readonly Vector3[] _lookVel = new Vector3[4];
        private readonly Vector3[] _smoothPos = new Vector3[4];
        private readonly Vector3[] _smoothLook = new Vector3[4];
        private readonly float[] _smoothYaw = new float[4];
        private readonly float[] _yawVel = new float[4];
        private readonly bool[] _camInit = new bool[4];

        // Exclude Player layers (8..11) and IgnoreRaycast (2) when SphereCasting camera vs walls
        private const int CameraWallLayerMask = ~((1 << 2) | (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11));

        private Canvas _dividerCanvas;
        private GameObject _horizLine;
        private GameObject _vertLine;

        private bool _isPlayableScene;
        private bool _isLobbyScene;
        private bool _isRaceScene;
        private bool _isClawScene;
        private bool _isBackyardScene;

        public int ActiveViewportCount { get; private set; } = 1;

        public static Rect GetViewportRect(int playerIndex, int totalPlayers)
        {
            if (totalPlayers <= 1) return new Rect(0f, 0f, 1f, 1f);
            if (totalPlayers == 2)
                return playerIndex == 0 ? new Rect(0f, 0.5f, 1f, 0.5f) : new Rect(0f, 0f, 1f, 0.5f);
            if (totalPlayers == 3)
            {
                if (playerIndex == 0) return new Rect(0f, 0.5f, 0.5f, 0.5f);
                if (playerIndex == 1) return new Rect(0.5f, 0.5f, 0.5f, 0.5f);
                return new Rect(0f, 0f, 1f, 0.5f);
            }
            // 4 players: 2x2 grid
            switch (playerIndex)
            {
                case 0: return new Rect(0f, 0.5f, 0.5f, 0.5f);
                case 1: return new Rect(0.5f, 0.5f, 0.5f, 0.5f);
                case 2: return new Rect(0f, 0f, 0.5f, 0.5f);
                default: return new Rect(0.5f, 0f, 0.5f, 0.5f);
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            EvaluateScene(SceneManager.GetActiveScene().name);
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            CleanupExtraCamerasAndDividers();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EvaluateScene(scene.name);
        }

        private void EvaluateScene(string sceneName)
        {
            bool party = GameSessionConfig.IsPhonePartyMode;
            _isLobbyScene = party && sceneName.IndexOf("Lobby", StringComparison.OrdinalIgnoreCase) >= 0;
            _isRaceScene = party && sceneName.IndexOf("PlushCircuit", StringComparison.OrdinalIgnoreCase) >= 0;
            _isClawScene = party && sceneName.IndexOf("ClawMachine", StringComparison.OrdinalIgnoreCase) >= 0;
            _isBackyardScene = party && sceneName.IndexOf("BackyardNightmare", StringComparison.OrdinalIgnoreCase) >= 0;
            _isPlayableScene = _isLobbyScene || _isRaceScene || _isClawScene || _isBackyardScene;

            for (int i = 0; i < 4; i++) _camInit[i] = false;

            if (!_isPlayableScene)
            {
                CleanupExtraCamerasAndDividers();
                UnityEngine.Camera main = UnityEngine.Camera.main;
                if (main != null) main.rect = new Rect(0f, 0f, 1f, 1f);
                ActiveViewportCount = 1;
                return;
            }

            UnityEngine.Camera mainCam = UnityEngine.Camera.main;
            if (mainCam != null)
            {
                ThirdPersonPlushCamera follow = mainCam.GetComponent<ThirdPersonPlushCamera>();
                if (follow != null) follow.enabled = false;
            }

            EnsureDividerCanvas();
        }

        private void LateUpdate()
        {
            if (!GameSessionConfig.IsPhonePartyMode || !_isPlayableScene) return;

            UnityEngine.Camera mainCam = UnityEngine.Camera.main;
            if (mainCam == null) return;

            ThirdPersonPlushCamera follow = mainCam.GetComponent<ThirdPersonPlushCamera>();
            if (follow != null && follow.enabled) follow.enabled = false;

            List<PhonePlayerInputProvider> players = PhoneControllerServer.Instance != null
                ? PhoneControllerServer.Instance.GetOrderedPhonePlayers()
                : new List<PhonePlayerInputProvider>();

            int count = Mathf.Min(players.Count, 4);

            if (count == 0)
            {
                // 0 players: 1 scenic panoramic camera full screen
                ActiveViewportCount = 1;
                mainCam.rect = new Rect(0f, 0f, 1f, 1f);
                SetExtraCamActive(0, false);
                SetExtraCamActive(1, false);
                SetExtraCamActive(2, false);
                UpdateDividers(0);
                DrivePanoramicCamera(mainCam, 0);
                return;
            }

            if (count == 1)
            {
                // 1 player: 1 smooth follow camera full screen
                ActiveViewportCount = 1;
                mainCam.rect = new Rect(0f, 0f, 1f, 1f);
                SetExtraCamActive(0, false);
                SetExtraCamActive(1, false);
                SetExtraCamActive(2, false);
                UpdateDividers(1);
                DrivePlayerCamera(mainCam, players[0], 0);
                return;
            }

            if (count == 2)
            {
                // 2 players: Top & Bottom equal halves
                ActiveViewportCount = 2;
                UnityEngine.Camera cam2 = GetOrCreateExtraCamera(0, mainCam);
                mainCam.rect = new Rect(0f, 0.5f, 1f, 0.5f);
                cam2.rect = new Rect(0f, 0f, 1f, 0.5f);
                SetExtraCamActive(0, true);
                SetExtraCamActive(1, false);
                SetExtraCamActive(2, false);
                UpdateDividers(2);
                DrivePlayerCamera(mainCam, players[0], 0);
                DrivePlayerCamera(cam2, players[1], 1);
                return;
            }

            if (count == 3)
            {
                // 3 players: Exact 3-way T-split (ZERO 4th quadrant!)
                //   P1 Top-Left  (0, 0.5, 0.5, 0.5)
                //   P2 Top-Right (0.5, 0.5, 0.5, 0.5)
                //   P3 Bottom    (0, 0, 1.0, 0.5)
                ActiveViewportCount = 3;
                UnityEngine.Camera c2 = GetOrCreateExtraCamera(0, mainCam);
                UnityEngine.Camera c3 = GetOrCreateExtraCamera(1, mainCam);

                mainCam.rect = new Rect(0f, 0.5f, 0.5f, 0.5f);
                c2.rect = new Rect(0.5f, 0.5f, 0.5f, 0.5f);
                c3.rect = new Rect(0f, 0f, 1.0f, 0.5f);

                SetExtraCamActive(0, true);
                SetExtraCamActive(1, true);
                SetExtraCamActive(2, false);
                UpdateDividers(3);

                DrivePlayerCamera(mainCam, players[0], 0);
                DrivePlayerCamera(c2, players[1], 1);
                DrivePlayerCamera(c3, players[2], 2);
                return;
            }

            // 4 players: 2x2 equal grid
            ActiveViewportCount = 4;
            UnityEngine.Camera cam2p = GetOrCreateExtraCamera(0, mainCam);
            UnityEngine.Camera cam3p = GetOrCreateExtraCamera(1, mainCam);
            UnityEngine.Camera cam4p = GetOrCreateExtraCamera(2, mainCam);

            mainCam.rect = new Rect(0f, 0.5f, 0.5f, 0.5f);   // P1 Top-Left
            cam2p.rect = new Rect(0.5f, 0.5f, 0.5f, 0.5f);   // P2 Top-Right
            cam3p.rect = new Rect(0f, 0f, 0.5f, 0.5f);       // P3 Bottom-Left
            cam4p.rect = new Rect(0.5f, 0f, 0.5f, 0.5f);     // P4 Bottom-Right

            SetExtraCamActive(0, true);
            SetExtraCamActive(1, true);
            SetExtraCamActive(2, true);
            UpdateDividers(4);

            DrivePlayerCamera(mainCam, players[0], 0);
            DrivePlayerCamera(cam2p, players[1], 1);
            DrivePlayerCamera(cam3p, players[2], 2);
            DrivePlayerCamera(cam4p, players[3], 3);
        }

        private void DrivePanoramicCamera(UnityEngine.Camera cam, int slotIdx)
        {
            Vector3 target;
            Vector3 pos;
            if (_isBackyardScene)
            {
                target = new Vector3(0f, 3.2f, 0f);
                pos = new Vector3(0f, 14.5f, 18.0f);
            }
            else if (_isClawScene)
            {
                target = new Vector3(0f, 1.2f, 0f);
                pos = new Vector3(0f, 11.5f, -14.0f);
            }
            else if (_isRaceScene)
            {
                target = new Vector3(0f, 2.0f, -70f);
                pos = new Vector3(0f, 16.0f, -92f);
            }
            else
            {
                target = new Vector3(0.5f, 1.3f, -2.0f);
                pos = new Vector3(-0.8f, 5.9f, 10.6f);
            }

            ApplySmoothCamera(cam, slotIdx, pos, target);
        }

        private void DrivePlayerCamera(UnityEngine.Camera cam, PhonePlayerInputProvider player, int slotIdx)
        {
            if (player == null)
            {
                DrivePanoramicCamera(cam, slotIdx);
                return;
            }

            ActiveRagdollController rag = player.GetComponent<ActiveRagdollController>();
            MiniBikeController mountedVehicle = FindMountedVehicleFor(rag);

            Vector3 pivotPos;
            Vector3 desiredLook;
            float targetYaw;
            float followDist;
            float followHeight;
            float yawSmoothTime;

            if (mountedVehicle != null)
            {
                // PC-style Mario-Kart chase camera strictly behind the MiniBike / Kart
                Vector3 fwd = Vector3.ProjectOnPlane(mountedVehicle.transform.forward, Vector3.up);
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                targetYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                pivotPos = mountedVehicle.transform.position + Vector3.up * 1.10f;
                desiredLook = pivotPos + fwd.normalized * 2.8f;
                followDist = 6.6f;
                followHeight = 3.1f;
                yawSmoothTime = 0.18f;
            }
            else
            {
                // PC-style 3rd-person camera smoothly aligned behind the plushie's back!
                Vector3 bodyPos = (rag != null && rag.HipsRb != null) ? rag.HipsRb.position : player.transform.position;
                pivotPos = bodyPos + Vector3.up * 0.85f;
                desiredLook = pivotPos;

                targetYaw = rag != null ? rag.CurrentFacingYaw : player.transform.eulerAngles.y;
                followDist = 5.4f;
                followHeight = 2.65f;
                yawSmoothTime = 0.38f; // Gentle yaw damping so quick turns never cause dizziness
            }

            if (!_camInit[slotIdx])
            {
                _smoothYaw[slotIdx] = targetYaw;
                _yawVel[slotIdx] = 0f;
            }
            else
            {
                _smoothYaw[slotIdx] = Mathf.SmoothDampAngle(_smoothYaw[slotIdx], targetYaw, ref _yawVel[slotIdx], yawSmoothTime, 360f, Time.deltaTime);
            }

            Quaternion yawRot = Quaternion.Euler(0f, _smoothYaw[slotIdx], 0f);
            Vector3 backDir = -(yawRot * Vector3.forward);
            Vector3 idealCamPos = pivotPos + backDir * followDist + Vector3.up * followHeight;

            // SphereCast wall-collision protection so split-screen cameras NEVER clip through factory walls or ceilings!
            Vector3 toCam = idealCamPos - pivotPos;
            float maxDist = toCam.magnitude;
            if (maxDist > 0.25f &&
                Physics.SphereCast(pivotPos, 0.32f, toCam / maxDist, out RaycastHit hit, maxDist, CameraWallLayerMask, QueryTriggerInteraction.Ignore))
            {
                float safeDist = Mathf.Max(1.1f, hit.distance - 0.18f);
                idealCamPos = pivotPos + (toCam / maxDist) * safeDist;
            }

            if (_isLobbyScene)
            {
                idealCamPos.x = Mathf.Clamp(idealCamPos.x, -15.2f, 15.2f);
                idealCamPos.y = Mathf.Clamp(idealCamPos.y, 1.4f, 7.2f);
                idealCamPos.z = Mathf.Clamp(idealCamPos.z, -13.2f, 13.2f);
            }

            ApplySmoothCamera(cam, slotIdx, idealCamPos, desiredLook);
        }

        private void ApplySmoothCamera(UnityEngine.Camera cam, int idx, Vector3 desiredPos, Vector3 desiredLook)
        {
            if (!_camInit[idx])
            {
                _smoothPos[idx] = desiredPos;
                _smoothLook[idx] = desiredLook;
                _camVel[idx] = Vector3.zero;
                _lookVel[idx] = Vector3.zero;
                _camInit[idx] = true;
            }
            else
            {
                float smoothT = _isRaceScene ? 0.14f : 0.24f;
                _smoothPos[idx] = Vector3.SmoothDamp(_smoothPos[idx], desiredPos, ref _camVel[idx], smoothT, 60f, Time.deltaTime);
                _smoothLook[idx] = Vector3.SmoothDamp(_smoothLook[idx], desiredLook, ref _lookVel[idx], smoothT, 60f, Time.deltaTime);
            }

            cam.transform.position = _smoothPos[idx];
            Vector3 dir = _smoothLook[idx] - _smoothPos[idx];
            if (dir.sqrMagnitude > 0.001f)
            {
                cam.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }

        private static MiniBikeController FindMountedVehicleFor(ActiveRagdollController rag)
        {
            if (rag == null) return null;
            foreach (BikeRiderHandler handler in FindObjectsByType<BikeRiderHandler>(FindObjectsSortMode.None))
            {
                if (handler != null && handler.IsMounted && handler.CurrentRider == rag)
                {
                    return handler.GetComponent<MiniBikeController>();
                }
            }
            return null;
        }

        private UnityEngine.Camera GetOrCreateExtraCamera(int extraIndex, UnityEngine.Camera template)
        {
            if (_extraCams[extraIndex] != null) return _extraCams[extraIndex];

            GameObject go = new GameObject($"SplitScreen_Cam_P{extraIndex + 2}");
            go.transform.SetParent(transform, false);
            UnityEngine.Camera c = go.AddComponent<UnityEngine.Camera>();
            c.fieldOfView = template.fieldOfView;
            c.nearClipPlane = Mathf.Max(0.30f, template.nearClipPlane);
            c.farClipPlane = template.farClipPlane;
            c.clearFlags = template.clearFlags;
            c.backgroundColor = template.backgroundColor;
            c.depth = template.depth + (extraIndex + 1) * 0.01f;

            // STRICT RULE: NEVER add an AudioListener to extra split-screen cameras (only Main Camera keeps AudioListener!)
            UniversalAdditionalCameraData urp = go.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;

            _extraCams[extraIndex] = c;
            return c;
        }

        private void SetExtraCamActive(int extraIndex, bool active)
        {
            if (_extraCams[extraIndex] != null && _extraCams[extraIndex].gameObject.activeSelf != active)
            {
                _extraCams[extraIndex].gameObject.SetActive(active);
            }
        }

        private void EnsureDividerCanvas()
        {
            if (_dividerCanvas != null) return;

            GameObject go = new GameObject("SplitScreen_DividerCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            _dividerCanvas = go.GetComponent<Canvas>();
            _dividerCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _dividerCanvas.sortingOrder = 35;

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            Color lineCol = new Color(0.10f, 0.07f, 0.05f, 0.92f);

            _horizLine = new GameObject("Divider_Horizontal", typeof(RectTransform), typeof(Image));
            _horizLine.transform.SetParent(go.transform, false);
            RectTransform hrt = _horizLine.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 0.5f);
            hrt.anchorMax = new Vector2(1f, 0.5f);
            hrt.sizeDelta = new Vector2(0f, 5f);
            Image hImg = _horizLine.GetComponent<Image>();
            hImg.color = lineCol;
            hImg.raycastTarget = false;

            _vertLine = new GameObject("Divider_Vertical", typeof(RectTransform), typeof(Image));
            _vertLine.transform.SetParent(go.transform, false);
            RectTransform vrt = _vertLine.GetComponent<RectTransform>();
            vrt.anchorMin = new Vector2(0.5f, 0f);
            vrt.anchorMax = new Vector2(0.5f, 1f);
            vrt.sizeDelta = new Vector2(5f, 0f);
            Image vImg = _vertLine.GetComponent<Image>();
            vImg.color = lineCol;
            vImg.raycastTarget = false;

            _horizLine.SetActive(false);
            _vertLine.SetActive(false);
        }

        private void UpdateDividers(int playerCount)
        {
            if (_horizLine != null) _horizLine.SetActive(playerCount >= 2);
            if (_vertLine != null)
            {
                bool showVert = playerCount >= 3;
                _vertLine.SetActive(showVert);
                if (showVert)
                {
                    RectTransform vrt = _vertLine.GetComponent<RectTransform>();
                    // 3P T-split: vertical divider only spans the top half (0.5..1.0); 4P: full height (0..1)
                    vrt.anchorMin = new Vector2(0.5f, playerCount == 3 ? 0.5f : 0f);
                    vrt.anchorMax = new Vector2(0.5f, 1f);
                    vrt.offsetMin = new Vector2(-2.5f, 0f);
                    vrt.offsetMax = new Vector2(2.5f, 0f);
                }
            }
        }

        private void CleanupExtraCamerasAndDividers()
        {
            for (int i = 0; i < _extraCams.Length; i++)
            {
                if (_extraCams[i] != null)
                {
                    Destroy(_extraCams[i].gameObject);
                    _extraCams[i] = null;
                }
            }
            if (_dividerCanvas != null)
            {
                Destroy(_dividerCanvas.gameObject);
                _dividerCanvas = null;
                _horizLine = null;
                _vertLine = null;
            }
        }
    }
}
