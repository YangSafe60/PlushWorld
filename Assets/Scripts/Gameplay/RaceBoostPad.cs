using System.Collections.Generic;
using UnityEngine;
using PlushWorld.Audio;
using PlushWorld.Camera;
using PlushWorld.Vehicles;

namespace PlushWorld.Racing
{
    /// <summary>
    /// Track Boost Pad / Boost Ramp trigger placed at Anchor_BoostPad_01..06.
    /// Applies a strong forward surge, exhaust turbo VFX, and temporary camera FOV/shake rush.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class RaceBoostPad : MonoBehaviour
    {
        [SerializeField, Min(0.3f)] private float boostDuration = 1.5f;
        [SerializeField, Min(1f)] private float boostImpulse = 6.2f;
        [SerializeField, Min(0.2f)] private float retriggerCooldown = 0.65f;

        private readonly Dictionary<int, float> _lastTriggeredAt = new Dictionary<int, float>();

        private void OnTriggerEnter(Collider other)
        {
            if (other == null || other.isTrigger) return;

            MiniBikeController bike = other.GetComponentInParent<MiniBikeController>();
            if (bike == null) return;

            int id = bike.GetInstanceID();
            if (_lastTriggeredAt.TryGetValue(id, out float prevTime) && Time.time - prevTime < retriggerCooldown)
            {
                return;
            }
            _lastTriggeredAt[id] = Time.time;

            bike.ApplyPadBoost(boostDuration, boostImpulse);
            AudioManager.Instance?.PlayRaceBoostPad(transform.position);

            // Subtle camera punch if this is the local player's bike
            if (RaceManager.Instance != null && RaceManager.Instance.LocalBike == bike)
            {
                ThirdPersonPlushCamera cam = UnityEngine.Camera.main != null
                    ? UnityEngine.Camera.main.GetComponent<ThirdPersonPlushCamera>()
                    : FindFirstObjectByType<ThirdPersonPlushCamera>();
                if (cam != null)
                {
                    cam.AddShake(0.08f, 0.22f);
                    cam.SetDynamicBoostFov(true);
                }
            }
        }
    }
}
