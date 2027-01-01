using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using PlushWorld.Camera;
using PlushWorld.Core;
using PlushWorld.Input;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;
using PlushWorld.UI;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Floor trigger zone in front of the Industrial Wardrobe lockers in LobbyArena.
    /// Opens the PlushWorld Vestiário menu displaying all 5 playable animals
    /// (Gira, Bento, Dino, Pipoca, Tico) plus color tint swatches, and swaps the player's
    /// character cleanly both online (synced across all clients & persisting into Map_TheClawMachine)
    /// and offline in single-player Play Mode.
    /// </summary>
    public class LobbyWardrobeZone : MonoBehaviour
    {
        private static readonly Color[] SwatchColors =
        {
            new Color(0.98f, 0.82f, 0.28f, 1f),
            new Color(0.45f, 0.78f, 0.98f, 1f),
            new Color(0.48f, 0.90f, 0.62f, 1f),
            new Color(0.98f, 0.58f, 0.76f, 1f),
            new Color(0.98f, 0.66f, 0.36f, 1f),
            new Color(0.72f, 0.56f, 0.98f, 1f),
            new Color(0.38f, 0.88f, 0.86f, 1f),
            new Color(0.96f, 0.46f, 0.46f, 1f)
        };

        private static readonly string[] SwatchNames =
        {
            "Original", "Azul Céu", "Menta", "Rosa", "Pêssego", "Lavanda", "Ciano", "Coral"
        };

        [Header("UI Assets")]
        [SerializeField] private Sprite cardboardFrameSprite;
        [SerializeField] private Sprite creamPanelSprite;
        [SerializeField] private Sprite buttonSprite;
        [SerializeField] private Sprite giraPortraitSprite;
        [SerializeField] private TMP_FontAsset tmpFont;
        [SerializeField] private float reopenCooldown = 1.0f;

        private GameObject _overlayCanvas;
        private TMP_Text _selectedCharacterLabel;
        private TMP_Text _selectedSkinLabel;
        private TMP_Text _selectedVehicleLabel;
        private Image _btnMiniBikeImg;
        private Image _btnKartImg;
        private readonly List<Image> _characterCardBorders = new List<Image>();

        private NetworkPlushPlayer _activeLocalPlayer;
        private ActiveRagdollController _activeLocalRagdoll;
        private bool _isOpen;
        private bool _playerInsideZone;
        private bool _mustExitBeforeReopen;
        private float _cooldownUntil;

        public static bool IsAnyOpen { get; private set; }
        public static int LastClosedFrame { get; private set; } = -1;

        public bool IsMenuOpen => _isOpen;
        public int AvailableCharacterCount
        {
            get
            {
                PlushCharacterCatalog catalog = PlushCharacterCatalog.LoadDefault();
                return catalog != null && catalog.Count > 0 ? catalog.Count : NetworkPlushPlayer.AvailableCharacters.Length;
            }
        }

        public void ConfigureAssets(
            Sprite frameSpr,
            Sprite creamSpr,
            Sprite btnSpr,
            Sprite giraPortrait,
            TMP_FontAsset fontAsset)
        {
            cardboardFrameSprite = frameSpr;
            creamPanelSprite = creamSpr;
            buttonSprite = btnSpr;
            giraPortraitSprite = giraPortrait;
            tmpFont = fontAsset;
        }

        private void Start()
        {
            if (GameSessionConfig.IsPhonePartyMode)
            {
                Collider col = GetComponent<Collider>();
                if (col != null) col.enabled = false;
            }
        }

        private void Update()
        {
            if (!_isOpen) return;

            bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool bBtn = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
            if (esc || bBtn)
            {
                CloseWardrobeMenu();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (GameSessionConfig.IsPhonePartyMode) return;
            if (other.GetComponentInParent<PhonePlayerInputProvider>() != null) return;

            NetworkPlushPlayer player = other.GetComponentInParent<NetworkPlushPlayer>();
            ActiveRagdollController ragdoll = other.GetComponentInParent<ActiveRagdollController>();
            if (player == null && ragdoll == null) return;
            if (player != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && !player.IsOwner) return;

            _playerInsideZone = true;
            if (_isOpen || _mustExitBeforeReopen || Time.unscaledTime < _cooldownUntil) return;

            _activeLocalPlayer = player;
            _activeLocalRagdoll = ragdoll;
            OpenWardrobeMenu();
        }

        private void OnTriggerExit(Collider other)
        {
            NetworkPlushPlayer player = other.GetComponentInParent<NetworkPlushPlayer>();
            ActiveRagdollController ragdoll = other.GetComponentInParent<ActiveRagdollController>();
            if (player == null && ragdoll == null) return;
            if (player != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && !player.IsOwner) return;

            _playerInsideZone = false;
            _mustExitBeforeReopen = false;
        }

        /// <summary>
        /// Programmatic entry point (also useful for testing) to open the Vestiário for a player.
        /// </summary>
        public void OpenWardrobeForPlayer(NetworkPlushPlayer netPlayer, ActiveRagdollController localRagdoll = null)
        {
            if (GameSessionConfig.IsPhonePartyMode) return;
            _activeLocalPlayer = netPlayer;
            _activeLocalRagdoll = localRagdoll != null ? localRagdoll : (netPlayer != null ? netPlayer.GetComponent<ActiveRagdollController>() : null);
            OpenWardrobeMenu();
        }

        private void OpenWardrobeMenu()
        {
            if (GameSessionConfig.IsPhonePartyMode) return;
            EnsureOverlayBuilt();
            if (_overlayCanvas == null) return;

            _isOpen = true;
            IsAnyOpen = true;
            _overlayCanvas.SetActive(true);
            PlushInputHandler.BlockMouseGameplayInput = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            RefreshLocalPlayerReference();

            int currentChar = _activeLocalPlayer != null
                ? Mathf.Clamp(_activeLocalPlayer.CharacterIndex.Value, 0, Mathf.Max(0, AvailableCharacterCount - 1))
                : Mathf.Clamp(OnlineSessionController.LocalCharacterIndex, 0, Mathf.Max(0, AvailableCharacterCount - 1));
            int currentCol = _activeLocalPlayer != null
                ? Mathf.Clamp(_activeLocalPlayer.ColorIndex.Value, 0, SwatchNames.Length - 1)
                : Mathf.Clamp(OnlineSessionController.LocalColorIndex, 0, SwatchNames.Length - 1);
            int currentVeh = _activeLocalPlayer != null
                ? Mathf.Clamp(_activeLocalPlayer.VehicleIndex.Value, 0, 1)
                : OnlineSessionController.GetSavedVehicleIndex();

            UpdateCharacterSelectionVisuals(currentChar);
            UpdateSelectedSkinLabel(currentCol);
            UpdateSelectedVehicleVisuals(currentVeh);
        }

        public void CloseWardrobeMenu()
        {
            _isOpen = false;
            IsAnyOpen = false;
            LastClosedFrame = Time.frameCount;
            if (_overlayCanvas != null) _overlayCanvas.SetActive(false);

            _mustExitBeforeReopen = _playerInsideZone;
            _cooldownUntil = Time.unscaledTime + reopenCooldown;
            PlushInputHandler.BlockMouseGameplayInput = false;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void SelectCharacter(int idx)
        {
            PlushCharacterCatalog catalog = PlushCharacterCatalog.LoadDefault();
            int count = catalog != null && catalog.Count > 0 ? catalog.Count : NetworkPlushPlayer.AvailableCharacters.Length;
            if (count <= 0) return;

            idx = ((idx % count) + count) % count;
            OnlineSessionController.LocalCharacterIndex = idx;
            UpdateCharacterSelectionVisuals(idx);

            RefreshLocalPlayerReference();

            // 1. Online Multiplayer / Host path: server swaps PlayerObject cleanly & syncs to ALL clients!
            if (_activeLocalPlayer != null &&
                NetworkManager.Singleton != null &&
                NetworkManager.Singleton.IsListening &&
                _activeLocalPlayer.IsSpawned)
            {
                _activeLocalPlayer.SetCharacterIndexRpc(idx);
                RefreshLocalPlayerReference();
                return;
            }

            // 2. Offline / Local Play Mode path: swap local ActiveRagdollController prefab in-place
            if (catalog != null && _activeLocalRagdoll != null)
            {
                PlushCharacterCatalog.CharacterEntry entry = catalog.GetEntry(idx);
                if (entry != null && entry.localPrefab != null)
                {
                    SwapOfflineLocalCharacter(entry.localPrefab);
                }
            }
        }

        private void SwapOfflineLocalCharacter(GameObject localPrefab)
        {
            Vector3 spawnPos = _activeLocalRagdoll.transform.position;
            float spawnYaw = _activeLocalRagdoll.CurrentFacingYaw;
            if (_activeLocalRagdoll.HipsRb != null)
            {
                Vector3 hp = _activeLocalRagdoll.HipsRb.position;
                spawnPos = new Vector3(hp.x, Mathf.Max(0.10f, hp.y - 0.20f), hp.z);
            }

            GameObject oldGo = _activeLocalRagdoll.gameObject;
            Destroy(oldGo);

            GameObject newGo = Instantiate(localPrefab, spawnPos, Quaternion.Euler(0f, spawnYaw, 0f));
            _activeLocalRagdoll = newGo.GetComponent<ActiveRagdollController>();
            _activeLocalPlayer = newGo.GetComponent<NetworkPlushPlayer>();

            // Rebind ThirdPersonPlushCamera onto the newly spawned plushie
            ThirdPersonPlushCamera cam = FindFirstObjectByType<ThirdPersonPlushCamera>();
            if (cam != null && _activeLocalRagdoll != null)
            {
                int envLayer = LayerMask.NameToLayer("Environment");
                int envMask = (1 << 0) | (envLayer >= 0 ? (1 << envLayer) : 0);
                cam.ConfigureTarget(_activeLocalRagdoll, newGo.GetComponent<PlushInputHandler>(), new Rect(0f, 0f, 1f, 1f), envMask);
                cam.SnapBehindYaw(spawnYaw);

                if (newGo.TryGetComponent(out PlushLocomotion loco))
                {
                    loco.SetCameraTransform(cam.transform);
                }
            }
        }

        private void SelectColor(int idx)
        {
            idx = Mathf.Clamp(idx, 0, SwatchNames.Length - 1);
            OnlineSessionController.LocalColorIndex = idx;
            UpdateSelectedSkinLabel(idx);

            RefreshLocalPlayerReference();
            if (_activeLocalPlayer != null)
            {
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && _activeLocalPlayer.IsSpawned)
                {
                    _activeLocalPlayer.SetColorIndexRpc(idx);
                }
                else
                {
                    _activeLocalPlayer.ServerCycleColor(0);
                }
            }
        }

        private void RefreshLocalPlayerReference()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening &&
                NetworkManager.Singleton.LocalClient != null &&
                NetworkManager.Singleton.LocalClient.PlayerObject != null)
            {
                NetworkPlushPlayer lp = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlushPlayer>();
                if (lp != null)
                {
                    _activeLocalPlayer = lp;
                    _activeLocalRagdoll = lp.GetComponent<ActiveRagdollController>();
                }
            }
        }

        private void UpdateCharacterSelectionVisuals(int idx)
        {
            PlushCharacterCatalog catalog = PlushCharacterCatalog.LoadDefault();
            string label = idx >= 0 && idx < NetworkPlushPlayer.AvailableCharacters.Length
                ? NetworkPlushPlayer.AvailableCharacters[idx]
                : "Gira (Girafa)";
            if (catalog != null && catalog.Count > 0)
            {
                PlushCharacterCatalog.CharacterEntry e = catalog.GetEntry(idx);
                if (e != null) label = e.FullLabel;
            }

            if (_selectedCharacterLabel != null)
            {
                _selectedCharacterLabel.text = $"Peluche Selecionado: {label}";
            }

            for (int i = 0; i < _characterCardBorders.Count; i++)
            {
                if (_characterCardBorders[i] == null) continue;
                bool selected = i == idx;
                _characterCardBorders[i].color = selected
                    ? new Color(1.00f, 0.80f, 0.16f, 1f)
                    : new Color(0.84f, 0.78f, 0.68f, 1f);
            }
        }

        private void UpdateSelectedSkinLabel(int idx)
        {
            if (_selectedSkinLabel != null)
            {
                _selectedSkinLabel.text = $"Cor / Tonalidade: {SwatchNames[Mathf.Clamp(idx, 0, SwatchNames.Length - 1)]}";
            }
        }

        public void SelectVehicle(int vehicleIdx)
        {
            int clamped = Mathf.Clamp(vehicleIdx, 0, 1);
            OnlineSessionController.SaveVehicleIndex(clamped);
            UpdateSelectedVehicleVisuals(clamped);

            RefreshLocalPlayerReference();
            if (_activeLocalPlayer != null &&
                NetworkManager.Singleton != null &&
                NetworkManager.Singleton.IsListening &&
                _activeLocalPlayer.IsSpawned)
            {
                _activeLocalPlayer.SetVehicleIndexRpc(clamped);
            }
        }

        private void UpdateSelectedVehicleVisuals(int vehicleIdx)
        {
            int clamped = Mathf.Clamp(vehicleIdx, 0, 1);
            if (_selectedVehicleLabel != null)
            {
                _selectedVehicleLabel.text = clamped == 1 ? "VEÍCULO: KART" : "VEÍCULO: MOTA";
            }

            Color activeCol = new Color(0.96f, 0.72f, 0.16f, 1f);
            Color idleCol = new Color(0.76f, 0.68f, 0.58f, 1f);
            if (_btnMiniBikeImg != null) _btnMiniBikeImg.color = clamped == 0 ? activeCol : idleCol;
            if (_btnKartImg != null) _btnKartImg.color = clamped == 1 ? activeCol : idleCol;
        }

        private void EnsureOverlayBuilt()
        {
            if (_overlayCanvas != null) return;

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem_Wardrobe");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            PlushCharacterCatalog catalog = PlushCharacterCatalog.LoadDefault();
            int charCount = catalog != null && catalog.Count > 0 ? catalog.Count : NetworkPlushPlayer.AvailableCharacters.Length;

            _overlayCanvas = new GameObject("Canvas_LobbyPeluchesMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = _overlayCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = _overlayCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Subtle dim backdrop
            GameObject dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            dim.transform.SetParent(_overlayCanvas.transform, false);
            RectTransform drt = dim.GetComponent<RectTransform>();
            drt.anchorMin = Vector2.zero;
            drt.anchorMax = Vector2.one;
            drt.offsetMin = Vector2.zero;
            drt.offsetMax = Vector2.zero;
            dim.GetComponent<Image>().color = new Color(0.10f, 0.08f, 0.06f, 0.58f);

            // Outer Cardboard Frame + Inner Cream Stitched Panel (generous size for 5 animal cards!)
            GameObject frame = new GameObject("WardrobePanel", typeof(RectTransform), typeof(Image));
            frame.transform.SetParent(_overlayCanvas.transform, false);
            RectTransform frt = frame.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0.5f, 0.5f);
            frt.anchorMax = new Vector2(0.5f, 0.5f);
            frt.sizeDelta = new Vector2(1240f, 760f);
            Image fImg = frame.GetComponent<Image>();
            fImg.sprite = cardboardFrameSprite != null ? cardboardFrameSprite : creamPanelSprite;
            fImg.type = fImg.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            fImg.color = fImg.sprite != null ? Color.white : new Color(0.71f, 0.54f, 0.36f, 1f);

            GameObject inner = new GameObject("InnerCream", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(frame.transform, false);
            RectTransform irt = inner.GetComponent<RectTransform>();
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(18f, 18f);
            irt.offsetMax = new Vector2(-18f, -18f);
            Image iImg = inner.GetComponent<Image>();
            iImg.sprite = creamPanelSprite;
            iImg.type = creamPanelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            iImg.color = creamPanelSprite != null ? Color.white : new Color(0.96f, 0.94f, 0.89f, 1f);

            CreateTmp(inner.transform, "Title", "VESTIÁRIO — ESCOLHER PELUCHE", 36f, new Color(0.35f, 0.20f, 0.10f, 1f), TextAlignmentOptions.Top, new Vector2(0f, 0f), new Vector2(0f, -20f));
            _selectedCharacterLabel = CreateTmp(inner.transform, "SelectedChar", "Peluche Selecionado: Gira (Girafa)", 22f, new Color(0.45f, 0.26f, 0.12f, 1f), TextAlignmentOptions.Top, new Vector2(0f, 0f), new Vector2(0f, -72f));

            // Row of 5 Playable Character Cards (Gira, Bento, Dino, Pipoca, Tico)
            GameObject charsRow = new GameObject("CharacterCardsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            charsRow.transform.SetParent(inner.transform, false);
            RectTransform crRt = charsRow.GetComponent<RectTransform>();
            crRt.anchorMin = new Vector2(0f, 1f);
            crRt.anchorMax = new Vector2(1f, 1f);
            crRt.pivot = new Vector2(0.5f, 1f);
            crRt.anchoredPosition = new Vector2(0f, -112f);
            crRt.sizeDelta = new Vector2(-72f, 305f);

            HorizontalLayoutGroup hlg = charsRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _characterCardBorders.Clear();
            for (int i = 0; i < charCount; i++)
            {
                int idx = i;
                PlushCharacterCatalog.CharacterEntry entry = catalog != null && catalog.Count > 0 ? catalog.GetEntry(i) : null;
                string charName = entry != null ? entry.displayName : NetworkPlushPlayer.AvailableCharacters[i];
                string species = entry != null ? entry.speciesLabel : "";
                Color accent = entry != null ? entry.cardAccentColor : new Color(0.96f, 0.82f, 0.34f, 1f);
                Sprite portrait = entry != null && entry.portraitSprite != null ? entry.portraitSprite : (i == 0 ? giraPortraitSprite : null);

                GameObject cardGo = new GameObject($"Card_{charName}", typeof(RectTransform), typeof(Image), typeof(Button));
                cardGo.transform.SetParent(charsRow.transform, false);
                Image borderImg = cardGo.GetComponent<Image>();
                borderImg.sprite = buttonSprite;
                borderImg.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
                borderImg.color = new Color(0.84f, 0.78f, 0.68f, 1f);
                _characterCardBorders.Add(borderImg);

                // Inner colored backdrop
                GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                fillGo.transform.SetParent(cardGo.transform, false);
                RectTransform fillRt = fillGo.GetComponent<RectTransform>();
                fillRt.anchorMin = Vector2.zero;
                fillRt.anchorMax = Vector2.one;
                fillRt.offsetMin = new Vector2(8f, 8f);
                fillRt.offsetMax = new Vector2(-8f, -8f);
                Image fillImg = fillGo.GetComponent<Image>();
                fillImg.sprite = buttonSprite;
                fillImg.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
                fillImg.color = accent;
                fillImg.raycastTarget = false;

                if (portrait != null)
                {
                    GameObject pGo = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
                    pGo.transform.SetParent(fillGo.transform, false);
                    RectTransform prt = pGo.GetComponent<RectTransform>();
                    prt.anchorMin = new Vector2(0.5f, 1f);
                    prt.anchorMax = new Vector2(0.5f, 1f);
                    prt.pivot = new Vector2(0.5f, 1f);
                    prt.anchoredPosition = new Vector2(0f, -14f);
                    prt.sizeDelta = new Vector2(180f, 180f);
                    Image pImg = pGo.GetComponent<Image>();
                    pImg.sprite = portrait;
                    pImg.preserveAspect = true;
                    pImg.raycastTarget = false;
                }

                CreateTmp(fillGo.transform, "Name", charName, 24f, new Color(0.24f, 0.14f, 0.08f, 1f), TextAlignmentOptions.Bottom, new Vector2(6f, 42f), new Vector2(-6f, -6f));
                if (!string.IsNullOrEmpty(species))
                {
                    CreateTmp(fillGo.transform, "Species", species, 16f, new Color(0.36f, 0.24f, 0.14f, 1f), TextAlignmentOptions.Bottom, new Vector2(6f, 16f), new Vector2(-6f, -6f));
                }

                Button cBtn = cardGo.GetComponent<Button>();
                cBtn.onClick.AddListener(() => SelectCharacter(idx));
                cardGo.AddComponent<MenuButtonEffects>().ConfigureReferences(borderImg, null, null, null);
            }

            // Color / Skin Tint Swatches Strip below character cards
            _selectedSkinLabel = CreateTmp(inner.transform, "SelectedSkin", "Cor / Tonalidade: Original", 20f, new Color(0.42f, 0.26f, 0.14f, 1f), TextAlignmentOptions.TopLeft, new Vector2(40f, 0f), new Vector2(-40f, -438f));

            GameObject gridGo = new GameObject("ColorGrid", typeof(RectTransform), typeof(GridLayoutGroup));
            gridGo.transform.SetParent(inner.transform, false);
            RectTransform swrt = gridGo.GetComponent<RectTransform>();
            swrt.anchorMin = new Vector2(0f, 0f);
            swrt.anchorMax = new Vector2(1f, 0f);
            swrt.pivot = new Vector2(0.5f, 0f);
            swrt.anchoredPosition = new Vector2(0f, 108f);
            swrt.sizeDelta = new Vector2(-80f, 136f);
            GridLayoutGroup grid = gridGo.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(268f, 58f);
            grid.spacing = new Vector2(14f, 12f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;

            for (int i = 0; i < SwatchColors.Length; i++)
            {
                int idx = i;
                GameObject sw = new GameObject($"Color_{SwatchNames[i]}", typeof(RectTransform), typeof(Image), typeof(Button));
                sw.transform.SetParent(gridGo.transform, false);
                Image sImg = sw.GetComponent<Image>();
                sImg.sprite = buttonSprite;
                sImg.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
                sImg.color = SwatchColors[i];
                Button sBtn = sw.GetComponent<Button>();
                sBtn.onClick.AddListener(() => SelectColor(idx));
                sw.AddComponent<MenuButtonEffects>().ConfigureReferences(sImg, null, null, null);
                CreateTmp(sw.transform, "Lbl", SwatchNames[i], 19f, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero);
            }

            // Race Vehicle Selector Row (bottom-left alongside Confirm button)
            GameObject vehRow = new GameObject("VehicleSelectorRow", typeof(RectTransform));
            vehRow.transform.SetParent(inner.transform, false);
            RectTransform vrt = vehRow.GetComponent<RectTransform>();
            vrt.anchorMin = new Vector2(0f, 0f);
            vrt.anchorMax = new Vector2(0f, 0f);
            vrt.pivot = new Vector2(0f, 0f);
            vrt.anchoredPosition = new Vector2(40f, 24f);
            vrt.sizeDelta = new Vector2(720f, 62f);

            _selectedVehicleLabel = CreateTmp(vehRow.transform, "VehLbl", "VEÍCULO: MOTA", 20f, new Color(0.35f, 0.20f, 0.10f, 1f), TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0f), new Vector2(-470f, 0f));

            GameObject btnBikeGo = new GameObject("Btn_Vehicle_MiniBike", typeof(RectTransform), typeof(Image), typeof(Button));
            btnBikeGo.transform.SetParent(vehRow.transform, false);
            RectTransform brt = btnBikeGo.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0.5f);
            brt.anchorMax = new Vector2(0f, 0.5f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.anchoredPosition = new Vector2(230f, 0f);
            brt.sizeDelta = new Vector2(185f, 56f);
            _btnMiniBikeImg = btnBikeGo.GetComponent<Image>();
            _btnMiniBikeImg.sprite = buttonSprite;
            _btnMiniBikeImg.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            _btnMiniBikeImg.color = new Color(0.96f, 0.72f, 0.16f, 1f);
            btnBikeGo.GetComponent<Button>().onClick.AddListener(() => SelectVehicle(0));
            btnBikeGo.AddComponent<MenuButtonEffects>().ConfigureReferences(_btnMiniBikeImg, null, null, null);
            CreateTmp(btnBikeGo.transform, "Lbl", "MOTA", 20f, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero);

            GameObject btnKartGo = new GameObject("Btn_Vehicle_Kart", typeof(RectTransform), typeof(Image), typeof(Button));
            btnKartGo.transform.SetParent(vehRow.transform, false);
            RectTransform krt = btnKartGo.GetComponent<RectTransform>();
            krt.anchorMin = new Vector2(0f, 0.5f);
            krt.anchorMax = new Vector2(0f, 0.5f);
            krt.pivot = new Vector2(0f, 0.5f);
            krt.anchoredPosition = new Vector2(430f, 0f);
            krt.sizeDelta = new Vector2(185f, 56f);
            _btnKartImg = btnKartGo.GetComponent<Image>();
            _btnKartImg.sprite = buttonSprite;
            _btnKartImg.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            _btnKartImg.color = new Color(0.76f, 0.68f, 0.58f, 1f);
            btnKartGo.GetComponent<Button>().onClick.AddListener(() => SelectVehicle(1));
            btnKartGo.AddComponent<MenuButtonEffects>().ConfigureReferences(_btnKartImg, null, null, null);
            CreateTmp(btnKartGo.transform, "Lbl", "KART", 20f, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero);

            // Confirm & Close Button
            GameObject confirmGo = new GameObject("Btn_Confirm", typeof(RectTransform), typeof(Image), typeof(Button));
            confirmGo.transform.SetParent(inner.transform, false);
            RectTransform crt = confirmGo.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(1f, 0f);
            crt.anchorMax = new Vector2(1f, 0f);
            crt.pivot = new Vector2(1f, 0f);
            crt.anchoredPosition = new Vector2(-40f, 24f);
            crt.sizeDelta = new Vector2(320f, 62f);
            Image cImg = confirmGo.GetComponent<Image>();
            cImg.sprite = buttonSprite;
            cImg.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            cImg.color = new Color(0.30f, 0.76f, 0.32f, 1f);
            confirmGo.GetComponent<Button>().onClick.AddListener(CloseWardrobeMenu);
            confirmGo.AddComponent<MenuButtonEffects>().ConfigureReferences(cImg, null, null, null);
            CreateTmp(confirmGo.transform, "Lbl", "CONFIRMAR E VOLTAR", 20f, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero);

            _overlayCanvas.SetActive(false);
        }

        private TMP_Text CreateTmp(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, Vector2 offMin, Vector2 offMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            if (tmpFont != null) t.font = tmpFont;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyles.Bold;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }
    }
}
