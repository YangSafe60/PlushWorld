using System.Collections.Generic;
using UnityEngine;
using PlushWorld.Camera;
using PlushWorld.Vehicles;

namespace PlushWorld.Racing
{
    /// <summary>
    /// Arcade jump ramp launch trigger placed at each ramp lip (Anchor_RampLaunch_01..03).
    /// Launches moving MiniBikes cleanly into a long, juicy Mario-Kart air arc without stalling.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class RaceJumpRamp : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float forwardLaunchImpulse = 4.2f;
        [SerializeField, Min(0f)] private float upwardLaunchImpulse = 6.8f;
        [SerializeField, Min(0f)] private float minRequiredSpeed = 3.2f;
        [SerializeField, Min(0.2f)] private float retriggerCooldown = 0.85f;

        private readonly Dictionary<int, float> _lastLaunchedAt = new Dictionary<int, float>();

        public void Configure(float forwardImpulse, float upwardImpulse)
        {
            forwardLaunchImpulse = forwardImpulse;
            upwardLaunchImpulse = upwardImpulse;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null || other.isTrigger) return;

            MiniBikeController bike = other.GetComponentInParent<MiniBikeController>();
            if (bike == null) return;
            if (bike.ControlsLocked || bike.CurrentForwardSpeed < minRequiredSpeed) return;

            int id = bike.GetInstanceID();
            if (_lastLaunchedAt.TryGetValue(id, out float prevTime) && Time.time - prevTime < retriggerCooldown)
            {
                return;
            }
            _lastLaunchedAt[id] = Time.time;

            if (bike.ApplyRampLaunch(transform.forward, forwardLaunchImpulse, upwardLaunchImpulse))
            {
                if (RaceManager.Instance != null && RaceManager.Instance.LocalBike == bike)
                {
                    ThirdPersonPlushCamera cam = UnityEngine.Camera.main != null
                        ? UnityEngine.Camera.main.GetComponent<ThirdPersonPlushCamera>()
                        : FindFirstObjectByType<ThirdPersonPlushCamera>();
                    if (cam != null)
                    {
                        cam.AddShake(0.06f, 0.20f);
                        cam.SetDynamicBoostFov(true);
                    }
                }
            }
        }
    }
}
