using UnityEngine;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Continuously rotates industrial fan blades around their local spin axis.
    /// Lightweight visual animation that runs identically on all clients.
    /// </summary>
    public class LobbyFanSpinner : MonoBehaviour
    {
        [SerializeField] private Transform bladesTransform;
        [SerializeField] private Vector3 localSpinAxis = Vector3.forward;
        [SerializeField] private float degreesPerSecond = 220f;

        public void Configure(Transform blades, Vector3 spinAxis, float speedDegPerSec = 220f)
        {
            bladesTransform = blades != null ? blades : transform;
            localSpinAxis = spinAxis.sqrMagnitude > 1e-4f ? spinAxis.normalized : Vector3.forward;
            degreesPerSecond = speedDegPerSec;
        }

        private void Awake()
        {
            if (bladesTransform == null)
            {
                bladesTransform = transform;
            }
        }

        private void Update()
        {
            if (bladesTransform != null)
            {
                bladesTransform.Rotate(localSpinAxis, degreesPerSecond * Time.deltaTime, Space.Self);
            }
        }
    }
}
