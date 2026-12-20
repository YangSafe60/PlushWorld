using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;

namespace PlushWorld.Camera
{
    /// <summary>
    /// Takes over the local player's camera immediately upon elimination (e.g. Prize Drop pit).
    /// Follows any alive player (cycle with Left/Right click or Left/Right/A/D keys) or smoothly
    /// moves to a fixed aerial overview of the arena center if no alive players remain.
    /// Automatically yields back when the local player respawns for the next round.
    /// </summary>
    public class SpectatorCameraController : MonoBehaviour
    {
        [SerializeField] private Vector3 overviewPos = new Vector3(-7.5f, 9.2f, -10.0f);
        [SerializeField] private Vector3 overviewLookAt = new Vector3(0f, 1.2f, 0f);
        [SerializeField] private Vector3 followOffset = new Vector3(0f, 4.2f, -6.2f);
        [SerializeField] private float smoothSpeed = 6.5f;

        private bool _isSpectating;
        private NetworkPlushPlayer _eliminatedLocalPlayer;
        private ThirdPersonPlushCamera _disabledPlayerCam;
        private UnityEngine.Camera _cam;
        private int _targetIndex;
        private readonly List<NetworkPlushPlayer> _aliveCandidates = new List<NetworkPlushPlayer>();

        public static SpectatorCameraController Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void BeginSpectating(NetworkPlushPlayer eliminatedLocalPlayer)
        {
            if (Instance == null)
            {
                GameObject go = new GameObject("SpectatorCameraController");
                Instance = go.AddComponent<SpectatorCameraController>();
            }
            Instance.ActivateSpectator(eliminatedLocalPlayer);
        }

        private void ActivateSpectator(NetworkPlushPlayer eliminatedLocalPlayer)
        {
            _eliminatedLocalPlayer = eliminatedLocalPlayer;
            _cam = UnityEngine.Camera.main ?? FindFirstObjectByType<UnityEngine.Camera>();
            if (_cam == null) return;

            _disabledPlayerCam = _cam.GetComponent<ThirdPersonPlushCamera>();
            if (_disabledPlayerCam != null)
            {
                _disabledPlayerCam.enabled = false;
            }

            _isSpectating = true;
            _targetIndex = 0;
            RefreshAliveTargets();
        }

        private void EndSpectator()
        {
            _isSpectating = false;
            if (_disabledPlayerCam != null)
            {
                _disabledPlayerCam.enabled = true;
                _disabledPlayerCam = null;
            }
            _eliminatedLocalPlayer = null;
        }

        private void LateUpdate()
        {
            if (!_isSpectating || _cam == null) return;

            // If local player respawned back up on the arena floor for a new round, restore normal player camera!
            if (_eliminatedLocalPlayer != null)
            {
                float localY = _eliminatedLocalPlayer.TryGetComponent(out ActiveRagdollController r) && r.HipsRb != null
                    ? r.HipsRb.position.y
                    : _eliminatedLocalPlayer.transform.position.y;
                if (localY > -0.2f)
                {
                    EndSpectator();
                    return;
                }
            }

            RefreshAliveTargets();

            // Cycle between alive players with Left/Right mouse click or Left/Right/A/D keys
            if (_aliveCandidates.Count > 1)
            {
                bool next = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                         || (Keyboard.current != null && (Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame));
                bool prev = (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
                         || (Keyboard.current != null && (Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.aKey.wasPressedThisFrame));
                if (next) _targetIndex = (_targetIndex + 1) % _aliveCandidates.Count;
                if (prev) _targetIndex = (_targetIndex - 1 + _aliveCandidates.Count) % _aliveCandidates.Count;
            }

            float dt = Time.unscaledDeltaTime;
            if (_aliveCandidates.Count > 0)
            {
                _targetIndex = Mathf.Clamp(_targetIndex, 0, _aliveCandidates.Count - 1);
                NetworkPlushPlayer target = _aliveCandidates[_targetIndex];
                Vector3 focus = target.TryGetComponent(out ActiveRagdollController rag) && rag.HipsRb != null
                    ? rag.HipsRb.position
                    : target.transform.position;

                Vector3 desiredPos = focus + followOffset;
                desiredPos.x = Mathf.Clamp(desiredPos.x, -10.2f, 10.2f);
                desiredPos.z = Mathf.Clamp(desiredPos.z, -10.2f, 10.2f);
                desiredPos.y = Mathf.Clamp(desiredPos.y, 2.2f, 9.8f);

                _cam.transform.position = Vector3.Lerp(_cam.transform.position, desiredPos, dt * smoothSpeed);
                Quaternion desiredRot = Quaternion.LookRotation((focus + Vector3.up * 0.6f) - _cam.transform.position, Vector3.up);
                _cam.transform.rotation = Quaternion.Slerp(_cam.transform.rotation, desiredRot, dt * smoothSpeed);
            }
            else
            {
                // Fixed aerial overview pointed at arena center
                _cam.transform.position = Vector3.Lerp(_cam.transform.position, overviewPos, dt * smoothSpeed);
                Quaternion desiredRot = Quaternion.LookRotation(overviewLookAt - _cam.transform.position, Vector3.up);
                _cam.transform.rotation = Quaternion.Slerp(_cam.transform.rotation, desiredRot, dt * smoothSpeed);
            }
        }

        private void RefreshAliveTargets()
        {
            _aliveCandidates.Clear();
            NetworkPlushPlayer[] all = FindObjectsByType<NetworkPlushPlayer>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                NetworkPlushPlayer p = all[i];
                if (p == null || p == _eliminatedLocalPlayer) continue;
                float y = p.TryGetComponent(out ActiveRagdollController rag) && rag.HipsRb != null
                    ? rag.HipsRb.position.y
                    : p.transform.position.y;
                if (y > -1.0f)
                {
                    _aliveCandidates.Add(p);
                }
            }
        }
    }
}
