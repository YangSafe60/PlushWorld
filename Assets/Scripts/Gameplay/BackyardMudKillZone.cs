using Unity.Netcode;
using UnityEngine;
using PlushWorld.Audio;
using PlushWorld.Camera;
using PlushWorld.Lobby;
using PlushWorld.Networking;

namespace PlushWorld.Maps
{
    /// <summary>
    /// Elimination trigger directly beneath the Giant Picnic Table (Backyard_MudPuddle).
    /// Players who fall off the tabletop AND miss the lower side benches splash into the mud:
    /// - Spawns a brown cartoon mud-splash ParticleSystem burst + mud splash SFX
    /// - Switches local player to Spectator camera and notifies OnlineMatchManager (last survivor wins -> Lobby).
    /// - Non-player physics props splash and clean up.
    /// </summary>
    public class BackyardMudKillZone : MonoBehaviour
    {
        private Material _mudParticleMat;

        private void OnTriggerEnter(Collider other)
        {
            if (other == null) return;

            Vector3 hitPos = other.transform.position;
            hitPos.y = transform.position.y + 0.15f;

            // 1. Check if a player fell into the mud puddle
            NetworkPlushPlayer player = other.GetComponentInParent<NetworkPlushPlayer>();
            if (player != null)
            {
                SpawnMudSplashBurst(hitPos, large: true);
                AudioManager.Instance?.PlayMudSplash(hitPos);
                AudioManager.Instance?.PlayKoEliminated(hitPos);

                bool isLocalPlayer = NetworkManager.Singleton == null
                                  || !NetworkManager.Singleton.IsListening
                                  || player.IsOwner;
                if (isLocalPlayer)
                {
                    SpectatorCameraController.BeginSpectating(player);
                }

                OnlineMatchManager matchMgr = FindFirstObjectByType<OnlineMatchManager>();
                if (matchMgr != null)
                {
                    matchMgr.EliminatePlayer(player);
                }
                return;
            }

            // 2. Non-player GrabbableObjects / props falling into mud -> splash & despawn cleanly
            GrabbableObject grabbable = other.GetComponentInParent<GrabbableObject>();
            if (grabbable != null && !grabbable.IsCurrentlyGrabbed)
            {
                SpawnMudSplashBurst(hitPos, large: false);
                AudioManager.Instance?.PlayMudSplash(hitPos);

                NetworkObject netObj = grabbable.GetComponent<NetworkObject>();
                if (netObj != null && netObj.IsSpawned)
                {
                    if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
                    {
                        netObj.Despawn(destroy: true);
                    }
                }
                else
                {
                    Destroy(grabbable.gameObject);
                }
                return;
            }

            Rigidbody rb = other.attachedRigidbody;
            if (rb != null && !rb.isKinematic && rb.GetComponentInParent<PlushWorld.Ragdoll.ActiveRagdollController>() == null)
            {
                SpawnMudSplashBurst(hitPos, large: false);
                Destroy(rb.gameObject);
            }
        }

        public void SpawnMudSplashBurst(Vector3 pos, bool large)
        {
            GameObject go = new GameObject("MudSplash_BurstVFX");
            go.transform.position = pos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(large ? 3.8f : 2.2f, large ? 7.6f : 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(large ? 0.18f : 0.10f, large ? 0.42f : 0.24f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.42f, 0.26f, 0.14f, 1f),
                new Color(0.56f, 0.36f, 0.20f, 1f));
            main.gravityModifier = 1.65f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, large ? (short)34 : (short)16) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 36f;
            shape.radius = large ? 0.55f : 0.25f;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (_mudParticleMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
                if (sh != null)
                {
                    _mudParticleMat = new Material(sh);
                    _mudParticleMat.SetColor("_BaseColor", new Color(0.46f, 0.29f, 0.16f, 1f));
                }
            }
            if (_mudParticleMat != null) psr.sharedMaterial = _mudParticleMat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            ps.Play();
            Destroy(go, 2.0f);
        }
    }
}
