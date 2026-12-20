using Unity.Netcode;
using UnityEngine;
using PlushWorld.Networking;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Manages the 8 Toy Story display boxes in LobbyArena that act as player spawn chambers.
    /// Hides a box's static display figurine while a player occupies that slot and animates
    /// the front plastic door swinging open when the player leaps into the lobby.
    /// </summary>
    public class LobbySpawnBoxManager : NetworkBehaviour
    {
        [SerializeField] private Transform[] boxSpawnPoints = new Transform[8];
        [SerializeField] private GameObject[] staticFigurines = new GameObject[8];
        [SerializeField] private Transform[] plasticDoorPivots = new Transform[8];
        [SerializeField] private float doorOpenAngle = -108f;
        [SerializeField] private float doorHoldDuration = 1.4f;
        [SerializeField] private float doorSpeed = 8f;

        public static LobbySpawnBoxManager Instance { get; private set; }

        private float[] _doorOpenUntil;
        private float[] _currentDoorAngles;
        private float _nextOccupancyCheckAt;

        public void Configure(Transform[] spawns, GameObject[] figurines, Transform[] doorPivots)
        {
            boxSpawnPoints = spawns;
            staticFigurines = figurines;
            plasticDoorPivots = doorPivots;
        }

        private void Awake()
        {
            Instance = this;
            _doorOpenUntil = new float[8];
            _currentDoorAngles = new float[8];
        }

        public override void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnDestroy();
        }

        public bool TryGetBoxSpawn(int slot, out Vector3 position, out Quaternion rotation)
        {
            if (boxSpawnPoints != null && slot >= 0 && slot < boxSpawnPoints.Length && boxSpawnPoints[slot] != null)
            {
                Transform t = boxSpawnPoints[slot];
                position = t.position;
                rotation = t.rotation;
                return true;
            }

            position = Vector3.zero;
            rotation = Quaternion.Euler(0f, 180f, 0f);
            return false;
        }

        public void TriggerBoxPop(int slot)
        {
            if (slot < 0 || slot >= 8) return;

            if (_doorOpenUntil != null)
            {
                _doorOpenUntil[slot] = Time.time + doorHoldDuration;
            }

            if (IsSpawned && IsServer && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                TriggerBoxPopRpc(slot);
            }
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Reliable)]
        private void TriggerBoxPopRpc(int slot)
        {
            if (_doorOpenUntil == null || slot < 0 || slot >= _doorOpenUntil.Length) return;
            _doorOpenUntil[slot] = Time.time + doorHoldDuration;
        }

        private void Update()
        {
            AnimateDoors();

            if (Time.time >= _nextOccupancyCheckAt)
            {
                _nextOccupancyCheckAt = Time.time + 0.25f;
                RefreshFigurineVisibility();
            }
        }

        private void AnimateDoors()
        {
            if (plasticDoorPivots == null || _doorOpenUntil == null || _currentDoorAngles == null) return;

            int count = Mathf.Min(plasticDoorPivots.Length, _doorOpenUntil.Length);
            for (int i = 0; i < count; i++)
            {
                Transform pivot = plasticDoorPivots[i];
                if (pivot == null) continue;

                float target = Time.time < _doorOpenUntil[i] ? doorOpenAngle : 0f;
                _currentDoorAngles[i] = Mathf.Lerp(_currentDoorAngles[i], target, Time.deltaTime * doorSpeed);
                pivot.localRotation = Quaternion.Euler(_currentDoorAngles[i], 0f, 0f);
            }
        }

        private void RefreshFigurineVisibility()
        {
            if (staticFigurines == null || staticFigurines.Length == 0) return;

            bool[] occupied = new bool[staticFigurines.Length];
            NetworkPlushPlayer[] players = FindObjectsByType<NetworkPlushPlayer>(FindObjectsSortMode.None);
            for (int i = 0; i < players.Length; i++)
            {
                NetworkPlushPlayer p = players[i];
                if (p == null) continue;
                int slot = p.PlayerSlot.Value;
                if (slot >= 0 && slot < occupied.Length)
                {
                    occupied[slot] = true;
                }
            }

            for (int i = 0; i < staticFigurines.Length; i++)
            {
                if (staticFigurines[i] == null) continue;
                bool shouldBeVisible = !occupied[i];
                if (staticFigurines[i].activeSelf != shouldBeVisible)
                {
                    staticFigurines[i].SetActive(shouldBeVisible);
                }
            }
        }
    }
}
