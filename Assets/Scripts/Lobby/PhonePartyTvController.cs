using System;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlushWorld.Camera;
using PlushWorld.Input;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Active when GameSessionConfig.IsPhonePartyMode == true:
    ///   1. Drives a smart panoramic TV/Spectator camera in Lobby & combat arenas
    ///      that smoothly frames all alive phone players (or holds a scenic Lobby view at 0 players).
    ///   2. Displays a clean stitched-cardboard QR Code corner card in the Lobby ONLY
    ///      (automatically hidden in all minigames) with Direct IP, `plushworld.local`,
    ///      connected player count (X/8), and a discreet Start Match button.
    /// </summary>
    public class PhonePartyTvController : MonoBehaviour
    {
        private Canvas _qrCanvas;
        private RawImage _qrRawImage;
        private Texture2D _qrTexture;
        private TMP_Text _ipText;
        private TMP_Text _domainText;
        private TMP_Text _countText;
        private Button _startBtn;
        private TMP_Text _startBtnLabel;

        private PhoneControllerServer _server;
        private bool _isLobbyScene;
        private bool _isClawScene;
        private bool _isBackyardScene;
        private bool _isCombatOrLobbyScene;

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            _server = PhoneControllerServer.Instance;
            if (_server != null) _server.OnServerStateChanged += RefreshCard;
            EvaluateCurrentScene(SceneManager.GetActiveScene().name);
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (_server != null) _server.OnServerStateChanged -= RefreshCard;
            DestroyQrCard();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EvaluateCurrentScene(scene.name);
        }

        private void EvaluateCurrentScene(string sceneName)
        {
            bool party = GameSessionConfig.IsPhonePartyMode;
            _isLobbyScene = party && sceneName.IndexOf("Lobby", StringComparison.OrdinalIgnoreCase) >= 0;
            _isClawScene = party && sceneName.IndexOf("ClawMachine", StringComparison.OrdinalIgnoreCase) >= 0;
            _isBackyardScene = party && sceneName.IndexOf("BackyardNightmare", StringComparison.OrdinalIgnoreCase) >= 0;
            _isCombatOrLobbyScene = _isLobbyScene || _isClawScene || _isBackyardScene;

            if (_isLobbyScene)
            {
                EnsureQrCardBuilt();
                RefreshCard();
            }
            else
            {
                DestroyQrCard();
            }

            if (_isCombatOrLobbyScene)
            {
                // SplitScreenCameraManager owns camera framing & viewports (0..4 players) in Phone Party Mode!
                if (GetComponent<SplitScreenCameraManager>() == null)
                {
                    gameObject.AddComponent<SplitScreenCameraManager>();
                }
            }
        }

        private void LateUpdate()
        {
            // Camera movement & split-screen viewports are driven by SplitScreenCameraManager.
        }

        private void EnsureQrCardBuilt()
        {
            if (_qrCanvas != null) return;

            GameObject canvasGo = new GameObject("PhoneParty_LobbyQrCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            _qrCanvas = canvasGo.GetComponent<Canvas>();
            _qrCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _qrCanvas.sortingOrder = 40;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Stitched cardboard corner card (top-right, clean & readable on TV!)
            GameObject card = new GameObject("QrPartyCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(canvasGo.transform, false);
            RectTransform crt = card.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(1f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(1f, 1f);
            crt.anchoredPosition = new Vector2(-28f, -28f);
            crt.sizeDelta = new Vector2(310f, 445f);
            card.GetComponent<Image>().color = new Color(0.96f, 0.91f, 0.82f, 0.97f);

            Outline ol = card.AddComponent<Outline>();
            ol.effectColor = new Color(0.24f, 0.16f, 0.10f, 1f);
            ol.effectDistance = new Vector2(5f, -5f);

            // Header strip
            GameObject hdr = new GameObject("Header", typeof(RectTransform), typeof(Image));
            hdr.transform.SetParent(card.transform, false);
            RectTransform hrt = hdr.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.sizeDelta = new Vector2(0f, 48f);
            hdr.GetComponent<Image>().color = new Color(0.18f, 0.48f, 0.76f, 1f);
            CreateCardText("HdrTxt", "ENTRAR PELO TELEMÓVEL", hdr.transform, Vector2.zero, new Vector2(290f, 40f), 20f, Color.white);

            // Crisp QR Code RawImage
            GameObject qrGo = new GameObject("QrImage", typeof(RectTransform), typeof(RawImage));
            qrGo.transform.SetParent(card.transform, false);
            RectTransform qrt = qrGo.GetComponent<RectTransform>();
            qrt.anchorMin = new Vector2(0.5f, 1f);
            qrt.anchorMax = new Vector2(0.5f, 1f);
            qrt.pivot = new Vector2(0.5f, 1f);
            qrt.anchoredPosition = new Vector2(0f, -62f);
            qrt.sizeDelta = new Vector2(210f, 210f);
            _qrRawImage = qrGo.GetComponent<RawImage>();

            _ipText = CreateCardText("IpText", "http://192.168.x.x", card.transform, new Vector2(0f, -68f), new Vector2(290f, 34f), 22f, new Color(0.16f, 0.10f, 0.06f, 1f));
            _domainText = CreateCardText("DomainText", "plushworld.local", card.transform, new Vector2(0f, -98f), new Vector2(290f, 28f), 18f, new Color(0.36f, 0.25f, 0.16f, 1f));
            _countText = CreateCardText("CountText", "Jogadores ligados: 0/4", card.transform, new Vector2(0f, -132f), new Vector2(290f, 30f), 20f, new Color(0.16f, 0.50f, 0.22f, 1f));

            // Discreet Start Match button on the Lobby card
            GameObject btnGo = new GameObject("StartMatchBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(card.transform, false);
            RectTransform brt = btnGo.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0f);
            brt.anchorMax = new Vector2(0.5f, 0f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.anchoredPosition = new Vector2(0f, 16f);
            brt.sizeDelta = new Vector2(260f, 46f);
            Image bImg = btnGo.GetComponent<Image>();
            bImg.color = new Color(0.28f, 0.68f, 0.34f, 1f);
            Outline bol = btnGo.AddComponent<Outline>();
            bol.effectColor = new Color(0.14f, 0.34f, 0.16f, 1f);
            bol.effectDistance = new Vector2(3f, -3f);

            _startBtn = btnGo.GetComponent<Button>();
            _startBtn.targetGraphic = bImg;
            _startBtn.onClick.AddListener(HandleStartMatchClicked);
            _startBtnLabel = CreateCardText("StartLabel", "INICIAR PARTIDA", btnGo.transform, Vector2.zero, new Vector2(246f, 38f), 20f, Color.white);
        }

        public void RefreshCard()
        {
            if (_qrCanvas == null) return;
            _server = PhoneControllerServer.Instance;
            if (_server == null) return;

            if (_ipText != null) _ipText.text = _server.DirectIpUrl;
            if (_domainText != null)
            {
                _domainText.text = _server.ActivePort == 80
                    ? PhoneControllerServer.LocalDomainName
                    : $"{PhoneControllerServer.LocalDomainName}:{_server.ActivePort}";
            }

            int count = _server.ConnectedPhoneCount;
            if (_countText != null) _countText.text = $"Jogadores ligados: {count}/4";
            if (_startBtn != null) _startBtn.interactable = count >= 1;
            if (_startBtnLabel != null)
            {
                _startBtnLabel.text = count >= 1 ? "INICIAR PARTIDA" : "AGUARDAR TELEMÓVEIS...";
            }

            if (_qrRawImage != null)
            {
                if (_qrTexture != null) Destroy(_qrTexture);
                _qrTexture = QrCodeGenerator.GenerateTexture(_server.DirectIpUrl, pixelsPerModule: 8, quietZone: 3);
                _qrRawImage.texture = _qrTexture;
                _qrRawImage.color = Color.white;
            }
        }

        private void HandleStartMatchClicked()
        {
            if (OnlineSessionController.Instance != null)
            {
                OnlineSessionController.Instance.StartMatch(0);
            }
            else if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                NetworkManager.Singleton.SceneManager.LoadScene("Map_TheClawMachine", LoadSceneMode.Single);
            }
        }

        private void DestroyQrCard()
        {
            if (_qrCanvas != null)
            {
                Destroy(_qrCanvas.gameObject);
                _qrCanvas = null;
            }
            if (_qrTexture != null)
            {
                Destroy(_qrTexture);
                _qrTexture = null;
            }
        }

        private static TMP_Text CreateCardText(string name, string text, Transform parent, Vector2 pos, Vector2 size, float fontSize, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
