using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using PlushWorld.Audio;
using PlushWorld.Networking;

namespace PlushWorld.UI
{
    /// <summary>
    /// Manages the stitched-cardboard "LOBBYS / SALAS" browser panel showing strictly REAL rooms
    /// from Unity Gaming Services Lobby + Relay (Online) and UDP Broadcast (LAN) — ZERO mock data!
    /// Includes search, Hide Full / Hide Private filters, pagination, "+ CRIAR SALA", and the
    /// stitched-cardboard "ENTRAR COM CÓDIGO" popup.
    /// </summary>
    public class LobbyListController : MonoBehaviour
    {
        [SerializeField] private InputField searchInput;
        [SerializeField] private Toggle hideFullToggle;
        [SerializeField] private Toggle hidePrivateToggle;
        [SerializeField] private Transform listContentRoot;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text pageText;
        [SerializeField] private Sprite rowSprite;
        [SerializeField] private Sprite buttonSprite;
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private TMP_FontAsset tmpFont;
        [SerializeField] private int roomsPerPage = 5;

        [Header("Join By Code Popup (Auto-Wired by MainMenuSetupModule)")]
        [SerializeField] private GameObject joinCodePopupRoot;
        [SerializeField] private TMP_InputField joinCodeInput;
        [SerializeField] private TMP_Text joinCodeStatusText;
        [SerializeField] private Button joinCodeConfirmButton;

        private readonly List<DiscoveredRoomEntry> _rooms = new List<DiscoveredRoomEntry>();
        private readonly List<DiscoveredRoomEntry> _filtered = new List<DiscoveredRoomEntry>();
        private readonly List<Image> _rowBgs = new List<Image>();

        private int _currentPage;
        private int _selectedFilteredIndex;
        private bool _isBusy;

        public int RealRoomCount => _rooms.Count;

        public void ConfigureReferences(
            InputField search,
            Toggle hideFull,
            Toggle hidePriv,
            Transform contentRoot,
            TMP_Text status,
            Sprite rowSpr,
            Sprite btnSpr,
            TMP_FontAsset fontAsset = null,
            TMP_Text pageLabel = null,
            Sprite cardboardSpr = null)
        {
            searchInput = search;
            hideFullToggle = hideFull;
            hidePrivateToggle = hidePriv;
            listContentRoot = contentRoot;
            statusText = status;
            rowSprite = rowSpr;
            buttonSprite = btnSpr;
            tmpFont = fontAsset;
            pageText = pageLabel;
            if (cardboardSpr != null) panelSprite = cardboardSpr;
        }

        public void ConfigureJoinCodePopup(
            GameObject popupRoot,
            TMP_InputField codeInput,
            TMP_Text feedbackLabel,
            Button confirmBtn)
        {
            joinCodePopupRoot = popupRoot;
            joinCodeInput = codeInput;
            joinCodeStatusText = feedbackLabel;
            joinCodeConfirmButton = confirmBtn;
        }

        private void Awake()
        {
            if (searchInput != null) searchInput.onValueChanged.AddListener(_ => { _currentPage = 0; RebuildList(); });
            if (hideFullToggle != null) hideFullToggle.onValueChanged.AddListener(_ => { _currentPage = 0; RebuildList(); });
            if (hidePrivateToggle != null) hidePrivateToggle.onValueChanged.AddListener(_ => { _currentPage = 0; RebuildList(); });

            if (joinCodePopupRoot != null)
            {
                joinCodePopupRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (OnlineMultiplayerManager.Instance?.Lan != null)
            {
                OnlineMultiplayerManager.Instance.Lan.OnDiscoveredRoomsChanged += HandleLanRoomsChanged;
                OnlineMultiplayerManager.Instance.Lan.StartListening();
            }

            if (joinCodePopupRoot != null) joinCodePopupRoot.SetActive(false);
            RefreshList();
        }

        private void OnDisable()
        {
            if (OnlineMultiplayerManager.Instance?.Lan != null)
            {
                OnlineMultiplayerManager.Instance.Lan.OnDiscoveredRoomsChanged -= HandleLanRoomsChanged;
                OnlineMultiplayerManager.Instance.Lan.StopListening();
            }
        }

        private void HandleLanRoomsChanged()
        {
            if (!isActiveAndEnabled || _isBusy) return;
            _ = QueryAndDisplayRealRoomsAsync(silent: true);
        }

        public void RefreshList()
        {
            if (_isBusy) return;
            _ = QueryAndDisplayRealRoomsAsync(silent: false);
        }

        private async Task QueryAndDisplayRealRoomsAsync(bool silent)
        {
            if (!silent && statusText != null)
            {
                statusText.text = "A procurar salas reais...";
            }

            OnlineMultiplayerManager mgr = OnlineMultiplayerManager.Instance;
            if (mgr == null)
            {
                _rooms.Clear();
                RebuildList();
                return;
            }

            string query = searchInput != null ? searchInput.text : string.Empty;
            bool hideFull = hideFullToggle != null && hideFullToggle.isOn;
            bool hidePriv = hidePrivateToggle != null && hidePrivateToggle.isOn;

            List<DiscoveredRoomEntry> fresh = await mgr.QueryAllRealRoomsAsync(query, hideFull, hidePriv);
            if (this == null || !isActiveAndEnabled) return;

            _rooms.Clear();
            if (fresh != null)
            {
                _rooms.AddRange(fresh);
            }

            RebuildList();
        }

        public void ChangePage(int delta)
        {
            int totalPages = Mathf.Max(1, Mathf.CeilToInt(_filtered.Count / (float)Mathf.Max(1, roomsPerPage)));
            _currentPage = Mathf.Clamp(_currentPage + delta, 0, totalPages - 1);
            RebuildList();
        }

        public void CreateRoomAndEnterLobby()
        {
            if (_isBusy) return;
            _ = CreateRoomAsync();
        }

        private async Task CreateRoomAsync()
        {
            _isBusy = true;
            if (statusText != null) statusText.text = "A criar sala online (Relay)...";

            OnlineMultiplayerManager mgr = OnlineMultiplayerManager.Instance;
            if (mgr != null)
            {
                var result = await mgr.CreateOnlineRoomAsync(isPrivate: false);
                if (result.success)
                {
                    _isBusy = false;
                    return;
                }

                // Graceful fallback to LAN Broadcast room if offline or UGS services not yet enabled on dashboard
                if (statusText != null) statusText.text = "Offline — a iniciar sala em Rede Local (LAN)...";
                mgr.StartLanHostAndEnterLobby();
                _isBusy = false;
                return;
            }

            SessionLaunchConfig.PrepareHost();
            UnityEngine.SceneManagement.SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
            _isBusy = false;
        }

        public void OpenJoinByCodePopup()
        {
            EnsureJoinCodePopupExists();
            if (joinCodePopupRoot == null) return;

            joinCodePopupRoot.SetActive(true);
            joinCodePopupRoot.transform.SetAsLastSibling();
            if (joinCodeInput != null)
            {
                joinCodeInput.text = string.Empty;
                joinCodeInput.ActivateInputField();
                joinCodeInput.Select();
            }
            if (joinCodeStatusText != null)
            {
                joinCodeStatusText.text = "Cola o código da sala (ex: X7K9P2) ou IP LAN";
                joinCodeStatusText.color = new Color(0.36f, 0.24f, 0.14f, 1f);
            }
        }

        public void CloseJoinByCodePopup()
        {
            if (joinCodePopupRoot != null)
            {
                joinCodePopupRoot.SetActive(false);
            }
        }

        public void ConfirmJoinByCode()
        {
            if (_isBusy) return;
            string code = joinCodeInput != null ? joinCodeInput.text.Trim() : string.Empty;
            _ = JoinByCodeFlowAsync(code);
        }

        /// <summary>
        /// Backwards-compatible alias wired to the "ENTRAR COM CÓDIGO" button.
        /// </summary>
        public void JoinLanLobbyScreen()
        {
            OpenJoinByCodePopup();
        }

        private async Task JoinByCodeFlowAsync(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                if (joinCodeStatusText != null)
                {
                    joinCodeStatusText.text = "Introduz o código da sala primeiro!";
                    joinCodeStatusText.color = new Color(0.78f, 0.20f, 0.16f, 1f);
                }
                return;
            }

            _isBusy = true;
            if (joinCodeConfirmButton != null) joinCodeConfirmButton.interactable = false;
            if (joinCodeStatusText != null)
            {
                joinCodeStatusText.text = $"A ligar à sala {code.ToUpperInvariant()}...";
                joinCodeStatusText.color = new Color(0.18f, 0.48f, 0.72f, 1f);
            }

            OnlineMultiplayerManager mgr = OnlineMultiplayerManager.Instance;
            if (mgr == null)
            {
                _isBusy = false;
                if (joinCodeConfirmButton != null) joinCodeConfirmButton.interactable = true;
                return;
            }

            var res = await mgr.JoinByCodeAsync(code);
            if (!res.success && this != null)
            {
                if (joinCodeStatusText != null)
                {
                    joinCodeStatusText.text = res.message;
                    joinCodeStatusText.color = new Color(0.78f, 0.20f, 0.16f, 1f);
                }
                if (joinCodeConfirmButton != null) joinCodeConfirmButton.interactable = true;
            }

            _isBusy = false;
        }

        public void JoinSelectedRoom()
        {
            if (_isBusy) return;
            if (_selectedFilteredIndex >= 0 && _selectedFilteredIndex < _filtered.Count)
            {
                _ = JoinRoomFlowAsync(_filtered[_selectedFilteredIndex]);
            }
            else
            {
                OpenJoinByCodePopup();
            }
        }

        private async Task JoinRoomFlowAsync(DiscoveredRoomEntry room)
        {
            _isBusy = true;
            if (statusText != null) statusText.text = $"A entrar em '{room.RoomName}'...";

            OnlineMultiplayerManager mgr = OnlineMultiplayerManager.Instance;
            if (mgr == null)
            {
                _isBusy = false;
                return;
            }

            var res = await mgr.JoinRoomAsync(room);
            if (!res.success && this != null && statusText != null)
            {
                statusText.text = res.message;
            }
            _isBusy = false;
        }

        private void RebuildList()
        {
            if (listContentRoot == null) return;

            for (int i = listContentRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(listContentRoot.GetChild(i).gameObject);
            }
            _rowBgs.Clear();
            _filtered.Clear();

            string query = searchInput != null ? searchInput.text.Trim().ToLowerInvariant() : string.Empty;
            bool hideFull = hideFullToggle != null && hideFullToggle.isOn;
            bool hidePriv = hidePrivateToggle != null && hidePrivateToggle.isOn;

            for (int i = 0; i < _rooms.Count; i++)
            {
                DiscoveredRoomEntry r = _rooms[i];
                if (hideFull && r.CurrentPlayers >= r.MaxPlayers) continue;
                if (hidePriv && r.IsPrivate) continue;
                if (!string.IsNullOrEmpty(query) &&
                    !r.RoomName.ToLowerInvariant().Contains(query) &&
                    !r.MapName.ToLowerInvariant().Contains(query))
                {
                    continue;
                }
                _filtered.Add(r);
            }

            int perPage = Mathf.Max(1, roomsPerPage);
            int totalPages = Mathf.Max(1, Mathf.CeilToInt(_filtered.Count / (float)perPage));
            _currentPage = Mathf.Clamp(_currentPage, 0, totalPages - 1);
            int startIdx = _currentPage * perPage;
            int endIdx = Mathf.Min(_filtered.Count, startIdx + perPage);

            if (_selectedFilteredIndex < startIdx || _selectedFilteredIndex >= endIdx)
            {
                _selectedFilteredIndex = startIdx;
            }

            if (_filtered.Count == 0)
            {
                CreateEmptyStateBanner();
            }
            else
            {
                for (int i = startIdx; i < endIdx; i++)
                {
                    CreateRoomRow(_filtered[i], i, i == _selectedFilteredIndex);
                }
            }

            if (pageText != null)
            {
                pageText.text = $"Página {_currentPage + 1} / {totalPages}";
            }
            if (statusText != null)
            {
                statusText.text = _filtered.Count > 0
                    ? (_filtered.Count == 1 ? "1 sala ativa encontrada" : $"{_filtered.Count} salas ativas encontradas")
                    : "Nenhuma sala encontrada. Cria uma nova sala!";
            }
        }

        private void CreateEmptyStateBanner()
        {
            GameObject card = new GameObject("EmptyRooms_Banner", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            card.transform.SetParent(listContentRoot, false);

            LayoutElement le = card.GetComponent<LayoutElement>();
            le.preferredHeight = 148f;
            le.flexibleWidth = 1f;

            Image bg = card.GetComponent<Image>();
            bg.sprite = rowSprite;
            bg.type = rowSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = new Color(0.98f, 0.95f, 0.88f, 0.94f);

            GameObject txtGo = new GameObject("EmptyText", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(card.transform, false);
            RectTransform rt = txtGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(28f, 16f);
            rt.offsetMax = new Vector2(-28f, -16f);

            TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
            if (tmpFont != null) tmp.font = tmpFont;
            tmp.text = "Nenhuma sala encontrada. Cria uma nova sala!";
            tmp.fontSize = 24f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.32f, 0.21f, 0.12f, 1f);
        }

        private void SelectRow(int filteredIdx, int visibleRowIdx)
        {
            _selectedFilteredIndex = filteredIdx;
            for (int i = 0; i < _rowBgs.Count; i++)
            {
                if (_rowBgs[i] == null) continue;
                _rowBgs[i].color = i == visibleRowIdx
                    ? new Color(1.00f, 0.89f, 0.48f, 1f)
                    : new Color(0.98f, 0.95f, 0.88f, 1f);
            }
        }

        private void CreateRoomRow(DiscoveredRoomEntry room, int filteredIdx, bool isSelected)
        {
            int visibleIdx = _rowBgs.Count;
            GameObject row = new GameObject($"Room_{room.RoomName}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(listContentRoot, false);

            LayoutElement le = row.GetComponent<LayoutElement>();
            le.preferredHeight = 56f;
            le.flexibleWidth = 1f;

            Image bg = row.GetComponent<Image>();
            bg.sprite = rowSprite;
            bg.type = rowSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = isSelected
                ? new Color(1.00f, 0.89f, 0.48f, 1f)
                : new Color(0.98f, 0.95f, 0.88f, 1f);
            _rowBgs.Add(bg);

            Button rowBtn = row.GetComponent<Button>();
            rowBtn.transition = Selectable.Transition.None;
            rowBtn.onClick.AddListener(() => SelectRow(filteredIdx, visibleIdx));

            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(22, 18, 6, 6);
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childForceExpandHeight = true;
            hlg.childForceExpandWidth = false;

            CreateCell(row.transform, room.RoomName, 298f, FontStyles.Bold, new Color(0.28f, 0.17f, 0.09f, 1f));
            CreateCell(row.transform, room.GameMode, 212f, FontStyles.Normal, new Color(0.38f, 0.27f, 0.18f, 1f));
            CreateCell(row.transform, room.MapName, 214f, FontStyles.Normal, new Color(0.38f, 0.27f, 0.18f, 1f));
            CreateCell(row.transform, $"{room.CurrentPlayers}/{room.MaxPlayers}", 126f, FontStyles.Bold, new Color(0.26f, 0.19f, 0.13f, 1f), TextAlignmentOptions.Center);
            CreateCell(row.transform, room.IsLan ? "LAN" : "P2P", 86f, FontStyles.Bold, new Color(0.18f, 0.56f, 0.24f, 1f), TextAlignmentOptions.Center);

            Color badgeCol = room.IsLan
                ? new Color(0.24f, 0.56f, 0.86f, 1f)
                : (room.IsPrivate ? new Color(0.56f, 0.48f, 0.42f, 1f) : new Color(0.28f, 0.68f, 0.34f, 1f));
            CreateBadge(row.transform, room.Tag, 112f, badgeCol);

            // Join Action Button
            GameObject btnGo = new GameObject("Btn_Join", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGo.transform.SetParent(row.transform, false);
            LayoutElement ble = btnGo.GetComponent<LayoutElement>();
            ble.preferredWidth = 132f;
            ble.preferredHeight = 40f;

            Image btnImg = btnGo.GetComponent<Image>();
            btnImg.sprite = buttonSprite;
            btnImg.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            btnImg.color = new Color(0.28f, 0.72f, 0.34f, 1f);

            Button btn = btnGo.GetComponent<Button>();
            DiscoveredRoomEntry captured = room;
            btn.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlayUiClick();
                if (!_isBusy) _ = JoinRoomFlowAsync(captured);
            });

            MenuButtonEffects fx = btnGo.AddComponent<MenuButtonEffects>();
            fx.ConfigureReferences(btnImg, null, null, null);

            GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(btnGo.transform, false);
            RectTransform tr = txtGo.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;
            TextMeshProUGUI txt = txtGo.GetComponent<TextMeshProUGUI>();
            if (tmpFont != null) txt.font = tmpFont;
            txt.text = "ENTRAR";
            txt.fontSize = 16;
            txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = Color.white;
        }

        private void EnsureJoinCodePopupExists()
        {
            if (joinCodePopupRoot != null) return;

            Transform parent = transform;
            GameObject backdrop = new GameObject("Popup_JoinByCode", typeof(RectTransform), typeof(Image));
            backdrop.transform.SetParent(parent, false);
            RectTransform brt = backdrop.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            backdrop.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.05f, 0.68f);

            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(backdrop.transform, false);
            RectTransform crt = card.GetComponent<RectTransform>();
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(560f, 320f);
            Image cardImg = card.GetComponent<Image>();
            cardImg.sprite = panelSprite != null ? panelSprite : rowSprite;
            cardImg.type = cardImg.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            cardImg.color = panelSprite != null ? Color.white : new Color(0.82f, 0.65f, 0.45f, 1f);

            GameObject titleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(card.transform, false);
            RectTransform trt = titleGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.sizeDelta = new Vector2(-40f, 52f);
            trt.anchoredPosition = new Vector2(0f, -24f);
            TextMeshProUGUI titleTmp = titleGo.GetComponent<TextMeshProUGUI>();
            if (tmpFont != null) titleTmp.font = tmpFont;
            titleTmp.text = "ENTRAR COM CÓDIGO";
            titleTmp.fontSize = 28f;
            titleTmp.fontStyle = FontStyles.Bold;
            titleTmp.alignment = TextAlignmentOptions.Center;
            titleTmp.color = new Color(0.24f, 0.14f, 0.07f, 1f);

            GameObject inputBg = new GameObject("CodeInput", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            inputBg.transform.SetParent(card.transform, false);
            RectTransform irt = inputBg.GetComponent<RectTransform>();
            irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(420f, 62f);
            irt.anchoredPosition = new Vector2(0f, 18f);
            Image inpImg = inputBg.GetComponent<Image>();
            inpImg.sprite = rowSprite;
            inpImg.type = rowSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            inpImg.color = new Color(0.99f, 0.96f, 0.90f, 1f);

            GameObject area = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            area.transform.SetParent(inputBg.transform, false);
            RectTransform art = area.GetComponent<RectTransform>();
            art.anchorMin = Vector2.zero;
            art.anchorMax = Vector2.one;
            art.offsetMin = new Vector2(18f, 6f);
            art.offsetMax = new Vector2(-18f, -6f);

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(area.transform, false);
            RectTransform txRt = txtObj.GetComponent<RectTransform>();
            txRt.anchorMin = Vector2.zero;
            txRt.anchorMax = Vector2.one;
            txRt.offsetMin = txRt.offsetMax = Vector2.zero;
            TextMeshProUGUI inpText = txtObj.GetComponent<TextMeshProUGUI>();
            if (tmpFont != null) inpText.font = tmpFont;
            inpText.fontSize = 26f;
            inpText.fontStyle = FontStyles.Bold;
            inpText.alignment = TextAlignmentOptions.Center;
            inpText.color = new Color(0.22f, 0.14f, 0.08f, 1f);

            TMP_InputField field = inputBg.GetComponent<TMP_InputField>();
            field.textViewport = art;
            field.textComponent = inpText;
            field.characterLimit = 24;

            GameObject statGo = new GameObject("Status", typeof(RectTransform), typeof(TextMeshProUGUI));
            statGo.transform.SetParent(card.transform, false);
            RectTransform srt = statGo.GetComponent<RectTransform>();
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.sizeDelta = new Vector2(480f, 34f);
            srt.anchoredPosition = new Vector2(0f, -38f);
            TextMeshProUGUI statTmp = statGo.GetComponent<TextMeshProUGUI>();
            if (tmpFont != null) statTmp.font = tmpFont;
            statTmp.fontSize = 17f;
            statTmp.alignment = TextAlignmentOptions.Center;
            statTmp.color = new Color(0.36f, 0.24f, 0.14f, 1f);

            Button cancelBtn = CreatePopupButton(card.transform, "Btn_Cancel", "CANCELAR", new Vector2(-112f, -104f), new Color(0.96f, 0.92f, 0.84f, 1f), new Color(0.26f, 0.16f, 0.09f, 1f));
            cancelBtn.onClick.AddListener(CloseJoinByCodePopup);

            Button okBtn = CreatePopupButton(card.transform, "Btn_ConfirmCode", "LIGAR", new Vector2(112f, -104f), new Color(0.28f, 0.72f, 0.34f, 1f), Color.white);
            okBtn.onClick.AddListener(ConfirmJoinByCode);

            joinCodePopupRoot = backdrop;
            joinCodeInput = field;
            joinCodeStatusText = statTmp;
            joinCodeConfirmButton = okBtn;
        }

        private Button CreatePopupButton(Transform parent, string name, string label, Vector2 pos, Color bgCol, Color txtCol)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(196f, 54f);
            rt.anchoredPosition = pos;
            Image img = go.GetComponent<Image>();
            img.sprite = buttonSprite;
            img.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = bgCol;

            GameObject lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(go.transform, false);
            RectTransform lrt = lblGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            TextMeshProUGUI tmp = lblGo.GetComponent<TextMeshProUGUI>();
            if (tmpFont != null) tmp.font = tmpFont;
            tmp.text = label;
            tmp.fontSize = 20f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = txtCol;
            return go.GetComponent<Button>();
        }

        private void CreateCell(Transform parent, string value, float width, FontStyles style, Color color, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            GameObject go = new GameObject("Cell", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            if (tmpFont != null) t.font = tmpFont;
            t.text = value;
            t.fontSize = 17;
            t.fontStyle = style;
            t.alignment = align;
            t.color = color;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
        }

        private void CreateBadge(Transform parent, string text, float width, Color bgColor)
        {
            GameObject go = new GameObject("Badge", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 30f;

            Image img = go.GetComponent<Image>();
            img.sprite = rowSprite;
            img.type = rowSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = bgColor;

            GameObject lgo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lgo.transform.SetParent(go.transform, false);
            RectTransform rt = lgo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            TextMeshProUGUI t = lgo.GetComponent<TextMeshProUGUI>();
            if (tmpFont != null) t.font = tmpFont;
            t.text = text;
            t.fontSize = 13;
            t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Color.white;
        }
    }
}
