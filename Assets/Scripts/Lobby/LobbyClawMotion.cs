using UnityEngine;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Gently glides a Toy Story-style overhead claw trolley along the ceiling rail
    /// and adds a subtle pendulum sway to the suspended 3-prong mechanical claw.
    /// </summary>
    public class LobbyClawMotion : MonoBehaviour
    {
        [SerializeField] private Transform clawPendulum;
        [SerializeField] private float glideRangeX = 2.6f;
        [SerializeField] private float glideSpeed = 0.35f;
        [SerializeField] private float phaseOffset;
        [SerializeField] private float swayAngle = 5.5f;
        [SerializeField] private float swaySpeed = 1.15f;

        private Vector3 _originLocalPos;

        public void Configure(Transform pendulum, float rangeX, float speed, float phase)
        {
            clawPendulum = pendulum;
            glideRangeX = rangeX;
            glideSpeed = speed;
            phaseOffset = phase;
        }

        private void Awake()
        {
            _originLocalPos = transform.localPosition;
        }

        private void Update()
        {
            float t = Time.time;
            float offsetX = Mathf.Sin(t * glideSpeed + phaseOffset) * glideRangeX;
            transform.localPosition = _originLocalPos + new Vector3(offsetX, 0f, 0f);

            if (clawPendulum != null)
            {
                float swayZ = Mathf.Cos(t * swaySpeed + phaseOffset) * swayAngle;
                clawPendulum.localRotation = Quaternion.Euler(0f, 0f, swayZ);
            }
        }
    }
}
