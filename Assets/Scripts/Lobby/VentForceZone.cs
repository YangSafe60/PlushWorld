using Unity.Netcode;
using UnityEngine;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Industrial side fan that spins its blades, emits wind-streak particles,
    /// and applies a moderate directional wind push inside its trigger volume.
    /// </summary>
    public class VentForceZone : MonoBehaviour
    {
        [Header("Wind Force")]
        [SerializeField] private Vector3 localWindDirection = Vector3.forward;
        [SerializeField, Min(0f)] private float maxWindAcceleration = 18f;
        [SerializeField, Min(0f)] private float upwardLift = 2.4f;
        [SerializeField, Min(1f)] private float windRange = 9.0f;

        [Header("Visuals")]
        [SerializeField] private Transform fanBladesTransform;
        [SerializeField] private float bladeSpinSpeed = 720f;
        [SerializeField] private Transform particleOrigin;

        private Material _windMat;
        private Texture2D _windStreakTex;

        private bool CanSimulatePhysics =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        public void ConfigureVisuals(Transform blades, Transform emitterOrigin)
        {
            fanBladesTransform = blades;
            particleOrigin = emitterOrigin;
        }

        private void Start()
        {
            SpawnWindParticles();
        }

        private void OnDestroy()
        {
            if (_windMat != null) Destroy(_windMat);
            if (_windStreakTex != null) Destroy(_windStreakTex);
        }

        private void Update()
        {
            if (fanBladesTransform != null)
            {
                fanBladesTransform.Rotate(Vector3.forward, bladeSpinSpeed * Time.deltaTime, Space.Self);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (!CanSimulatePhysics) return;

            Rigidbody rb = other.attachedRigidbody;
            if (rb == null || rb.isKinematic) return;

            Vector3 worldDir = transform.TransformDirection(localWindDirection).normalized;
            Vector3 origin = particleOrigin != null ? particleOrigin.position : transform.position;
            float distAlong = Mathf.Max(0f, Vector3.Dot(rb.worldCenterOfMass - origin, worldDir));
            float falloff = 1f - Mathf.Clamp01(distAlong / windRange);
            falloff = Mathf.Max(0.25f, falloff);

            Vector3 force = worldDir * (maxWindAcceleration * falloff) + Vector3.up * (upwardLift * falloff);
            rb.AddForce(force, ForceMode.Acceleration);
        }

        private void SpawnWindParticles()
        {
            Transform originTf = particleOrigin != null ? particleOrigin : transform;
            GameObject vfxGo = new GameObject("WindParticles");
            vfxGo.transform.SetParent(originTf, false);
            vfxGo.transform.localPosition = new Vector3(0f, 0f, 0.55f);
            vfxGo.transform.localRotation = Quaternion.LookRotation(localWindDirection.normalized, Vector3.up);

            ParticleSystem ps = vfxGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.duration = 1.5f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7.0f, 9.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
            main.startColor = new Color(0.90f, 0.96f, 1.0f, 0.42f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 26f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 1.25f;

            ParticleSystem.ColorOverLifetimeModule colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.86f, 0.96f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.48f, 0.18f), new GradientAlphaKey(0.32f, 0.72f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            // Soft tapered oval alpha texture so Stretched Billboards render as sleek wind lines (never white squares)
            _windStreakTex = CreateWindStreakTexture();

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Particles/Standard Unlit")
                         ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
            {
                _windMat = new Material(shader);
                if (_windMat.HasProperty("_Surface")) _windMat.SetFloat("_Surface", 1f);
                if (_windMat.HasProperty("_Blend")) _windMat.SetFloat("_Blend", 0f);
                if (_windMat.HasProperty("_SrcBlend")) _windMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (_windMat.HasProperty("_DstBlend")) _windMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (_windMat.HasProperty("_ZWrite")) _windMat.SetFloat("_ZWrite", 0f);
                _windMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _windMat.renderQueue = 3000;

                if (_windMat.HasProperty("_BaseMap")) _windMat.SetTexture("_BaseMap", _windStreakTex);
                if (_windMat.HasProperty("_MainTex")) _windMat.SetTexture("_MainTex", _windStreakTex);
                Color c = new Color(0.92f, 0.97f, 1f, 0.50f);
                if (_windMat.HasProperty("_BaseColor")) _windMat.SetColor("_BaseColor", c);
                if (_windMat.HasProperty("_Color")) _windMat.SetColor("_Color", c);

                ParticleSystemRenderer psr = vfxGo.GetComponent<ParticleSystemRenderer>();
                if (psr != null)
                {
                    psr.renderMode = ParticleSystemRenderMode.Stretch;
                    psr.cameraVelocityScale = 0f;
                    psr.velocityScale = 0.22f;
                    psr.lengthScale = 3.2f;
                    psr.sharedMaterial = _windMat;
                }
            }

            ps.Play();
        }

        private static Texture2D CreateWindStreakTexture()
        {
            const int w = 64;
            const int h = 16;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.Clamp01(1f - dist);
                    alpha = alpha * alpha;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
