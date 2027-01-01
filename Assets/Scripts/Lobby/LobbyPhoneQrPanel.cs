using TMPro;
using UnityEngine;
using UnityEngine.UI;
using PlushWorld.Input;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Diegetic wall board in the Lobby that starts PhoneControllerServer,
    /// renders a runtime-generated QR Code pointing to the PC's LAN IP URL,
    /// and displays `plushworld.local` + connected phone count (zero HUD clutter!).
    /// </summary>
    public class LobbyPhoneQrPanel : MonoBehaviour
    {
        [SerializeField] private RawImage qrImage;
        [SerializeField] private TMP_Text domainLabel;
        [SerializeField] private TMP_Text ipLabel;
        [SerializeField] private TMP_Text countLabel;
        [SerializeField] private GameObject[] characterPrefabs = new GameObject[5];

        private Texture2D _qrTex;
        private PhoneControllerServer _server;

        public void Configure(
            RawImage qr,
            TMP_Text domain,
            TMP_Text ip,
            TMP_Text count,
            GameObject[] charPrefabs)
        {
            qrImage = qr;
            domainLabel = domain;
            ipLabel = ip;
            countLabel = count;
            characterPrefabs = charPrefabs;
        }

        private void Awake()
        {
            if (!PlushWorld.Networking.GameSessionConfig.IsPhonePartyMode)
            {
                gameObject.SetActive(false);
            }
        }

        private void Start()
        {
            // Strictly show the Lobby QR Code wall board ONLY in Phone Party Mode!
            if (!PlushWorld.Networking.GameSessionConfig.IsPhonePartyMode)
            {
                gameObject.SetActive(false);
                return;
            }

            _server = PhoneControllerServer.EnsureRunning();
            if (_server != null)
            {
                if (characterPrefabs != null && characterPrefabs.Length > 0)
                {
                    _server.ConfigureCharacterPrefabs(characterPrefabs);
                }
                _server.OnServerStateChanged += RefreshVisuals;
            }
            RefreshVisuals();
        }

        private void OnDestroy()
        {
            if (_server != null)
            {
                _server.OnServerStateChanged -= RefreshVisuals;
            }
            if (_qrTex != null)
            {
                Destroy(_qrTex);
                _qrTex = null;
            }
        }

        private void RefreshVisuals()
        {
            if (_server == null) return;

            string domainText = _server.ActivePort == 80
                ? PhoneControllerServer.LocalDomainName
                : $"{PhoneControllerServer.LocalDomainName}:{_server.ActivePort}";

            if (domainLabel != null) domainLabel.text = domainText;
            if (ipLabel != null) ipLabel.text = _server.DirectIpUrl;
            if (countLabel != null) countLabel.text = $"TELEMÓVEIS: {_server.ConnectedPhoneCount}";

            if (qrImage != null)
            {
                if (_qrTex != null) Destroy(_qrTex);
                _qrTex = QrCodeGenerator.GenerateTexture(_server.DirectIpUrl, pixelsPerModule: 8, quietZone: 3);
                qrImage.texture = _qrTex;
                qrImage.color = Color.white;
            }
        }
    }
}
