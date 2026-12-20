using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlushWorld.Networking;

namespace PlushWorld.UI
{
    /// <summary>
    /// Manages the "LOBBYS / SALAS" browser panel with simulated server entries,
    /// search & filter toggles, and direct transitions to the playable Factory Lobby.
    /// </summary>
    public class LobbyListController : MonoBehaviour
    {
        public struct LobbyRoomEntry
        {
            public string name;
            public string mode;
            public string map;
            public int players;
            public int maxPlayers;
            public int pingMs;
            public string tag;
            public bool isPrivate;
        }

        [SerializeField] private InputField searchInput;
        [SerializeField] private Toggle hideFullToggle;
        [SerializeField] private Toggle hidePrivateToggle;
        [SerializeField] private Transform listContentRoot;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Sprite rowSprite;
        [SerializeField] private Sprite buttonSprite;
        [SerializeField] private TMP_FontAsset tmpFont;

        private readonly List<LobbyRoomEntry> _rooms = new List<LobbyRoomEntry>();
        private Font _font;

        public void ConfigureReferences(
            InputField search,
            Toggle hideFull,
            Toggle hidePriv,
            Transform contentRoot,
            TMP_Text status,
            Sprite rowSpr,
            Sprite btnSpr,
            TMP_FontAsset fontAsset = null)
        {
            searchInput = search;
            hideFullToggle = hideFull;
            hidePrivateToggle = hidePriv;
            listContentRoot = contentRoot;
            statusText = status;
            rowSprite = rowSpr;
            buttonSprite = btnSpr;
            tmpFont = fontAsset;
        }

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            PopulateMockRooms();

            if (searchInput != null) searchInput.onValueChanged.AddListener(_ => RebuildList());
            if (hideFullToggle != null) hideFullToggle.onValueChanged.AddListener(_ => RebuildList());
            if (hidePrivateToggle != null) hidePrivateToggle.onValueChanged.AddListener(_ => RebuildList());
        }

        private void OnEnable()
        {
            RebuildList();
        }

        public void RefreshList()
        {
            // Slightly vary pings to give live refresh feel
            for (int i = 0; i < _rooms.Count; i++)
            {
                LobbyRoomEntry r = _rooms[i];
                r.pingMs = Mathf.Clamp(r.pingMs + Random.Range(-4, 5), 12, 85);
                _rooms[i] = r;
            }
            RebuildList();
            if (statusText != null) statusText.text = "Lista de salas atualizada!";
        }

        public void CreateRoomAndEnterLobby()
        {
            OnlineSessionController.PendingAutoHost = true;
            SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
        }

        public void JoinLanLobbyScreen()
        {
            OnlineSessionController.PendingAutoHost = false;
            SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
        }

        private void PopulateMockRooms()
        {
            _rooms.Clear();
            _rooms.Add(new LobbyRoomEntry { name = "Fábrica do Gira", mode = "Último Peluche em Pé", map = "Fábrica de Peluches", players = 5, maxPlayers = 8, pingMs = 22, tag = "PÚBLICA", isPrivate = false });
            _rooms.Add(new LobbyRoomEntry { name = "Pancadaria Geral", mode = "Porrada de Peluche", map = "Arena de Teste", players = 7, maxPlayers = 8, pingMs = 34, tag = "PÚBLICA", isPrivate = false });
            _rooms.Add(new LobbyRoomEntry { name = "Torneio dos Ursos", mode = "Último Peluche em Pé", map = "Ilha dos Blocos", players = 4, maxPlayers = 8, pingMs = 18, tag = "PRIVADA", isPrivate = true });
            _rooms.Add(new LobbyRoomEntry { name = "Lan Party PT", mode = "Ring-Out Clássico", map = "Arena de Teste", players = 2, maxPlayers = 8, pingMs = 15, tag = "LAN", isPrivate = false });
            _rooms.Add(new LobbyRoomEntry { name = "Peluchada Caótica", mode = "Porrada de Peluche", map = "Ilha dos Blocos", players = 8, maxPlayers = 8, pingMs = 42, tag = "PÚBLICA", isPrivate = false });
            _rooms.Add(new LobbyRoomEntry { name = "Só Divertido (No Tryhard)", mode = "Último Peluche em Pé", map = "Fábrica de Peluches", players = 3, maxPlayers = 8, pingMs = 28, tag = "PÚBLICA", isPrivate = false });
        }

        private void RebuildList()
        {
            if (listContentRoot == null) return;

            for (int i = listContentRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(listContentRoot.GetChild(i).gameObject);
            }

            string query = searchInput != null ? searchInput.text.Trim().ToLowerInvariant() : string.Empty;
            bool hideFull = hideFullToggle != null && hideFullToggle.isOn;
            bool hidePriv = hidePrivateToggle != null && hidePrivateToggle.isOn;

            int shown = 0;
            for (int i = 0; i < _rooms.Count; i++)
            {
                LobbyRoomEntry r = _rooms[i];
                if (hideFull && r.players >= r.maxPlayers) continue;
                if (hidePriv && r.isPrivate) continue;
                if (!string.IsNullOrEmpty(query) &&
                    !r.name.ToLowerInvariant().Contains(query) &&
                    !r.map.ToLowerInvariant().Contains(query))
                {
                    continue;
                }

                CreateRoomRow(r, shown == 0);
                shown++;
            }

            if (statusText != null)
            {
                statusText.text = shown > 0 ? $"{shown} salas disponíveis" : "Nenhuma sala encontrada.";
            }
        }

        private void CreateRoomRow(LobbyRoomEntry room, bool highlightFirst)
        {
            GameObject row = new GameObject($"Room_{room.name}", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(listContentRoot, false);

            LayoutElement le = row.GetComponent<LayoutElement>();
            le.preferredHeight = 58f;
            le.flexibleWidth = 1f;

            Image bg = row.GetComponent<Image>();
            bg.sprite = rowSprite;
            bg.type = rowSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = highlightFirst
                ? new Color(1.00f, 0.92f, 0.62f, 1f)
                : new Color(0.97f, 0.94f, 0.88f, 1f);

            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(16, 12, 6, 6);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childForceExpandHeight = true;
            hlg.childForceExpandWidth = false;

            CreateCell(row.transform, room.name, 220f, FontStyle.Bold, new Color(0.28f, 0.18f, 0.10f, 1f));
            CreateCell(row.transform, room.mode, 180f, FontStyle.Normal, new Color(0.36f, 0.28f, 0.20f, 1f));
            CreateCell(row.transform, room.map, 160f, FontStyle.Normal, new Color(0.36f, 0.28f, 0.20f, 1f));
            CreateCell(row.transform, $"{room.players}/{room.maxPlayers}", 64f, FontStyle.Bold, new Color(0.25f, 0.20f, 0.16f, 1f));
            CreateCell(row.transform, $"{room.pingMs}ms", 64f, FontStyle.Bold, new Color(0.18f, 0.56f, 0.24f, 1f));
            CreateCell(row.transform, room.tag, 78f, FontStyle.Bold, room.isPrivate ? new Color(0.55f, 0.45f, 0.35f, 1f) : new Color(0.22f, 0.52f, 0.26f, 1f));

            // Join Button
            GameObject btnGo = new GameObject("Btn_Join", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGo.transform.SetParent(row.transform, false);
            LayoutElement ble = btnGo.GetComponent<LayoutElement>();
            ble.preferredWidth = 104f;
            ble.preferredHeight = 38f;

            Image btnImg = btnGo.GetComponent<Image>();
            btnImg.sprite = buttonSprite;
            btnImg.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            btnImg.color = room.isPrivate
                ? new Color(0.56f, 0.58f, 0.62f, 1f)
                : new Color(0.30f, 0.72f, 0.32f, 1f);

            Button btn = btnGo.GetComponent<Button>();
            btn.onClick.AddListener(JoinLanLobbyScreen);

            MenuButtonEffects fx = btnGo.AddComponent<MenuButtonEffects>();
            fx.ConfigureReferences(btnImg, null, null, null);

            GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(btnGo.transform, false);
            RectTransform tr = txtGo.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;
            Text txt = txtGo.GetComponent<Text>();
            txt.font = _font;
            txt.text = room.isPrivate ? "CÓDIGO" : "ENTRAR";
            txt.fontSize = 15;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
        }

        private void CreateCell(Transform parent, string value, float width, FontStyle style, Color color)
        {
            GameObject go = new GameObject("Cell", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            Text t = go.GetComponent<Text>();
            t.font = _font;
            t.text = value;
            t.fontSize = 15;
            t.fontStyle = style;
            t.alignment = TextAnchor.MiddleLeft;
            t.color = color;
        }
    }
}
