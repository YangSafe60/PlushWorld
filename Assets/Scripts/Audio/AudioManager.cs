using System;
using UnityEngine;

namespace PlushWorld.Audio
{
    /// <summary>
    /// Persistent singleton AudioManager (`DontDestroyOnLoad`) powering all 2D UI/HUD and
    /// 3D spatialized gameplay/vehicle SFX in PlushWorld with pooled zero-GC AudioSources,
    /// subtle random pitch variation, and live PlayerPrefs volume synchronization with SettingsManager.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public class AudioManager : MonoBehaviour
    {
        public const string KeyMasterVol = "PW_MasterVol";
        public const string KeyMusicVol = "PW_MusicVol";
        public const string KeySfxVol = "PW_SfxVol";

        private const int Pool2DSize = 6;
        private const int Pool3DSize = 18;

        public static AudioManager Instance { get; private set; }

        [SerializeField] private PlushAudioCatalog catalog;

        private AudioSource[] _pool2D;
        private AudioSource[] _pool3D;
        private int _next2DIndex;
        private int _next3DIndex;

        public float MasterVolume { get; private set; } = 0.80f;
        public float MusicVolume { get; private set; } = 0.65f;
        public float SfxVolume { get; private set; } = 0.85f;

        /// <summary>
        /// Effective SFX multiplier applied on top of AudioListener.volume (MasterVolume).
        /// </summary>
        public float EffectiveSfxVolume => Mathf.Clamp01(SfxVolume);
        public PlushAudioCatalog Catalog => catalog;

        public event Action OnVolumesChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BootstrapOnGameLaunch()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("PlushWorld_AudioManager");
            go.AddComponent<AudioManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (catalog == null)
            {
                catalog = PlushAudioCatalog.LoadDefault();
            }

            BuildAudioPools();
            ReloadVolumesFromPrefs();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void BuildAudioPools()
        {
            _pool2D = new AudioSource[Pool2DSize];
            for (int i = 0; i < Pool2DSize; i++)
            {
                GameObject srcGo = new GameObject($"SFX_2D_{i}");
                srcGo.transform.SetParent(transform, false);
                AudioSource src = srcGo.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                _pool2D[i] = src;
            }

            _pool3D = new AudioSource[Pool3DSize];
            for (int i = 0; i < Pool3DSize; i++)
            {
                GameObject srcGo = new GameObject($"SFX_3D_{i}");
                srcGo.transform.SetParent(transform, false);
                AudioSource src = srcGo.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 1.0f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = 2.4f;
                src.maxDistance = 36f;
                src.dopplerLevel = 0.2f;
                _pool3D[i] = src;
            }
        }

        public void ReloadVolumesFromPrefs()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMasterVol, 0.80f));
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVol, 0.65f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVol, 0.85f));
            AudioListener.volume = MasterVolume;
            OnVolumesChanged?.Invoke();
        }

        public void SetMasterVolume(float value)
        {
            MasterVolume = Mathf.Clamp01(value);
            AudioListener.volume = MasterVolume;
            OnVolumesChanged?.Invoke();
        }

        public void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            OnVolumesChanged?.Invoke();
        }

        public void SetSfxVolume(float value)
        {
            SfxVolume = Mathf.Clamp01(value);
            OnVolumesChanged?.Invoke();
        }

        // -------------------------------------------------------------------
        // Core 2D & 3D Playback API
        // -------------------------------------------------------------------

        public void PlaySFX(AudioClip clip, float volume = 1f, float pitchVariation = 0f)
        {
            if (clip == null || _pool2D == null || _pool2D.Length == 0) return;
            float finalVol = Mathf.Clamp01(volume) * EffectiveSfxVolume;
            if (finalVol <= 0.001f) return;

            AudioSource src = _pool2D[_next2DIndex];
            _next2DIndex = (_next2DIndex + 1) % _pool2D.Length;
            src.pitch = 1f + (pitchVariation > 0f ? UnityEngine.Random.Range(-pitchVariation, pitchVariation) : 0f);
            src.PlayOneShot(clip, finalVol);
        }

        public void PlaySFXAtPoint(AudioClip clip, Vector3 position, float volume = 1f, float pitchVariation = 0.08f, float maxDistance = 36f)
        {
            if (clip == null || _pool3D == null || _pool3D.Length == 0) return;
            float finalVol = Mathf.Clamp01(volume) * EffectiveSfxVolume;
            if (finalVol <= 0.001f) return;

            AudioSource src = _pool3D[_next3DIndex];
            _next3DIndex = (_next3DIndex + 1) % _pool3D.Length;
            src.transform.position = position;
            src.maxDistance = Mathf.Max(6f, maxDistance);
            src.pitch = 1f + (pitchVariation > 0f ? UnityEngine.Random.Range(-pitchVariation, pitchVariation) : 0f);
            src.PlayOneShot(clip, finalVol);
        }

        // -------------------------------------------------------------------
        // Semantic Gameplay, Vehicle, Map & UI SFX Helpers
        // -------------------------------------------------------------------

        public void PlayFootstep(Vector3 pos, bool sprinting = false)
        {
            if (catalog == null || catalog.footsteps == null || catalog.footsteps.Length == 0) return;
            AudioClip clip = catalog.footsteps[UnityEngine.Random.Range(0, catalog.footsteps.Length)];
            PlaySFXAtPoint(clip, pos, sprinting ? 0.52f : 0.34f, pitchVariation: 0.08f, maxDistance: 22f);
        }

        public void PlayJump(Vector3 pos) => PlaySFXAtPoint(catalog?.jump, pos, 0.72f, 0.07f);
        public void PlayLand(Vector3 pos) => PlaySFXAtPoint(catalog?.land, pos, 0.65f, 0.08f);
        public void PlayRoll(Vector3 pos) => PlaySFXAtPoint(catalog?.roll, pos, 0.74f, 0.06f);
        public void PlayPunchSwing(Vector3 pos) => PlaySFXAtPoint(catalog?.punchSwing, pos, 0.68f, 0.08f);
        public void PlayPunchHit(Vector3 pos) => PlaySFXAtPoint(catalog?.punchHit, pos, 0.88f, 0.08f);
        public void PlayGrab(Vector3 pos) => PlaySFXAtPoint(catalog?.grab, pos, 0.68f, 0.06f);
        public void PlayThrow(Vector3 pos) => PlaySFXAtPoint(catalog?.throwSfx, pos, 0.78f, 0.07f);
        public void PlayKoEliminated(Vector3 pos) => PlaySFXAtPoint(catalog?.koEliminated, pos, 0.92f, 0.05f, maxDistance: 50f);

        public void PlayBikeMount(Vector3 pos) => PlaySFXAtPoint(catalog?.bikeMount, pos, 0.76f, 0.05f);
        public void PlayBikeBoost(Vector3 pos) => PlaySFXAtPoint(catalog?.bikeBoost, pos, 0.88f, 0.05f, maxDistance: 45f);
        public void PlayBikeBump(Vector3 pos, float strength = 1f) =>
            PlaySFXAtPoint(catalog?.bikeBump, pos, Mathf.Clamp(0.45f + strength * 0.45f, 0.35f, 0.92f), 0.08f, maxDistance: 36f);

        public void PlayBikeDriftTier(Vector3 pos, int tier)
        {
            if (catalog == null || catalog.bikeDriftTier == null) return;
            if (_pool3D == null || _pool3D.Length == 0) return;
            float finalVol = 0.84f * EffectiveSfxVolume;
            if (finalVol <= 0.001f) return;

            AudioSource src = _pool3D[_next3DIndex];
            _next3DIndex = (_next3DIndex + 1) % _pool3D.Length;
            src.transform.position = pos;
            src.maxDistance = 40f;
            // Ascending pitch for Blue (1), Orange (2), Purple (3) Mini-Turbo tiers!
            src.pitch = tier >= 3 ? 1.38f : (tier == 2 ? 1.18f : 1.00f);
            src.PlayOneShot(catalog.bikeDriftTier, finalVol);
        }

        public void PlayClawTelegraph(Vector3 pos) => PlaySFXAtPoint(catalog?.clawTelegraph, pos, 0.88f, 0.03f, maxDistance: 52f);
        public void PlayClawDropGrab(Vector3 pos) => PlaySFXAtPoint(catalog?.clawDropGrab, pos, 0.90f, 0.05f, maxDistance: 52f);

        public void PlayRaceCountdownBeep() => PlaySFX(catalog?.raceCountdownBeep, 0.85f, 0f);
        public void PlayRaceGo() => PlaySFX(catalog?.raceGo, 0.92f, 0f);
        public void PlayRaceBoostPad(Vector3 pos) => PlaySFXAtPoint(catalog?.raceBoostPad, pos, 0.88f, 0.04f, maxDistance: 45f);
        public void PlayRaceLap() => PlaySFX(catalog?.raceLap, 0.90f, 0f);
        public void PlayRaceFinish() => PlaySFX(catalog?.raceFinish, 0.95f, 0f);

        public void PlayDogSniff(Vector3 pos) => PlaySFXAtPoint(catalog?.dogSniff, pos, 0.90f, 0.05f, maxDistance: 58f);
        public void PlayDogBarkShort(Vector3 pos) => PlaySFXAtPoint(catalog?.dogBarkShort, pos, 0.94f, 0.06f, maxDistance: 64f);
        public void PlayDogGrowlBarkWind(Vector3 pos) => PlaySFXAtPoint(catalog?.dogGrowlBarkWind, pos, 0.95f, 0.04f, maxDistance: 68f);
        public void PlayDogPawSlam(Vector3 pos) => PlaySFXAtPoint(catalog?.dogPawSlam, pos, 0.96f, 0.05f, maxDistance: 64f);
        public void PlayDogChomp(Vector3 pos) => PlaySFXAtPoint(catalog?.dogChomp, pos, 0.94f, 0.06f, maxDistance: 58f);
        public void PlayPlushSqueak(Vector3 pos) => PlaySFXAtPoint(catalog?.plushSqueak, pos, 0.88f, 0.12f, maxDistance: 44f);
        public void PlayMudSplash(Vector3 pos) => PlaySFXAtPoint(catalog?.mudSplash, pos, 0.94f, 0.06f, maxDistance: 56f);
        public void PlayWaterSplash(Vector3 pos) => PlaySFXAtPoint(catalog?.waterSplash, pos, 0.86f, 0.08f, maxDistance: 42f);

        public void PlayUiHover() => PlaySFX(catalog?.uiHover, 0.45f, 0.04f);
        public void PlayUiClick() => PlaySFX(catalog?.uiClick, 0.72f, 0.03f);
        public void PlayUiBack() => PlaySFX(catalog?.uiBack, 0.70f, 0.03f);
        public void PlayUiEquip() => PlaySFX(catalog?.uiEquip, 0.82f, 0.03f);
    }
}
