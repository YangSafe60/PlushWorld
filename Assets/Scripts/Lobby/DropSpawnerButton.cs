using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using PlushWorld.Ragdoll;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Floor button that drops lightweight crates or giant bouncy balls from an overhead chute
    /// with cooldown and a strict active-object cap to maintain high performance.
    /// </summary>
    public class DropSpawnerButton : NetworkBehaviour
    {
        [Header("Drop Setup")]
        [SerializeField] private Transform buttonCap;
        [SerializeField] private Transform chuteSpawnPoint;
        [SerializeField] private GameObject[] spawnPrefabs;
        [SerializeField, Min(1)] private int dropCountPerPress = 2;
        [SerializeField, Min(2)] private int maxActiveSpawnedProps = 12;
        [SerializeField, Min(0.5f)] private float cooldown = 3.5f;

        [Header("Animation")]
        [SerializeField] private float depressedOffsetY = 0.08f;
        [SerializeField] private float springReturnSpeed = 7f;

        private readonly Queue<NetworkObject> _spawnedNetworkQueue = new Queue<NetworkObject>();
        private readonly Queue<GameObject> _spawnedLocalQueue = new Queue<GameObject>();

        private Vector3 _capRestLocalPos;
        private float _nextAllowedAt;

        private bool CanSimulatePhysics =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        public void ConfigureReferences(Transform cap, Transform chute, GameObject[] prefabs)
        {
            buttonCap = cap;
            chuteSpawnPoint = chute;
            spawnPrefabs = prefabs;
        }

        private void Awake()
        {
            if (buttonCap != null)
            {
                _capRestLocalPos = buttonCap.localPosition;
            }
        }

        private void Update()
        {
            if (buttonCap != null)
            {
                buttonCap.localPosition = Vector3.Lerp(buttonCap.localPosition, _capRestLocalPos, Time.deltaTime * springReturnSpeed);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            TryActivate(other);
        }

        private void OnCollisionEnter(Collision collision)
        {
            TryActivate(collision.collider);
        }

        private void TryActivate(Collider other)
        {
            if (!CanSimulatePhysics || other == null) return;
            if (Time.time < _nextAllowedAt) return;
            if (spawnPrefabs == null || spawnPrefabs.Length == 0) return;

            if (other.GetComponentInParent<ActiveRagdollController>() == null) return;

            _nextAllowedAt = Time.time + cooldown;

            if (IsSpawned && IsServer && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                AnimatePressRpc();
            }
            else
            {
                DepressCapLocal();
            }

            SpawnWave();
        }

        private void SpawnWave()
        {
            Vector3 basePos = chuteSpawnPoint != null ? chuteSpawnPoint.position : transform.position + Vector3.up * 5.5f;

            for (int i = 0; i < dropCountPerPress; i++)
            {
                GameObject prefab = spawnPrefabs[Random.Range(0, spawnPrefabs.Length)];
                if (prefab == null) continue;

                Vector3 jitter = new Vector3(Random.Range(-0.85f, 0.85f), i * 0.8f, Random.Range(-0.85f, 0.85f));
                GameObject instance = Instantiate(prefab, basePos + jitter, Random.rotation);

                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && NetworkManager.Singleton.IsServer &&
                    instance.TryGetComponent(out NetworkObject netObj))
                {
                    netObj.Spawn(true);
                    _spawnedNetworkQueue.Enqueue(netObj);

                    while (_spawnedNetworkQueue.Count > maxActiveSpawnedProps)
                    {
                        NetworkObject oldest = _spawnedNetworkQueue.Dequeue();
                        if (oldest != null && oldest.IsSpawned)
                        {
                            oldest.Despawn(true);
                        }
                    }
                }
                else
                {
                    _spawnedLocalQueue.Enqueue(instance);
                    while (_spawnedLocalQueue.Count > maxActiveSpawnedProps)
                    {
                        GameObject oldest = _spawnedLocalQueue.Dequeue();
                        if (oldest != null) Destroy(oldest);
                    }
                }
            }
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void AnimatePressRpc()
        {
            DepressCapLocal();
        }

        private void DepressCapLocal()
        {
            if (buttonCap != null)
            {
                buttonCap.localPosition = _capRestLocalPos - Vector3.up * depressedOffsetY;
            }
        }
    }
}
