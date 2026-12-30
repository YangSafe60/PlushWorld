using TMPro;
using UnityEngine;

namespace PlushWorld.Audio
{
    /// <summary>
    /// Central ScriptableObject catalog stored in Resources/PlushAudioCatalog.asset
    /// referencing all 27 cartoon/arcade PlushWorld SFX AudioClips cleanly.
    /// </summary>
    [CreateAssetMenu(fileName = "PlushAudioCatalog", menuName = "PlushWorld/Audio Catalog")]
    public class PlushAudioCatalog : ScriptableObject
    {
        public const string DefaultResourcesPath = "PlushAudioCatalog";

        [Header("Player / Combat")]
        public AudioClip[] footsteps;
        public AudioClip jump;
        public AudioClip land;
        public AudioClip roll;
        public AudioClip punchSwing;
        public AudioClip punchHit;
        public AudioClip grab;
        public AudioClip throwSfx;
        public AudioClip koEliminated;

        [Header("Vehicles / MiniBike & Kart")]
        public AudioClip bikeEngineLoop;
        public AudioClip kartEngineLoop;
        public AudioClip bikeBoost;
        public AudioClip bikeBump;
        public AudioClip bikeMount;
        public AudioClip bikeDriftLoop;
        public AudioClip bikeDriftTier;

        [Header("Gameplay / Maps")]
        public AudioClip clawMoveLoop;
        public AudioClip clawTelegraph;
        public AudioClip clawDropGrab;
        public AudioClip raceCountdownBeep;
        public AudioClip raceGo;
        public AudioClip raceBoostPad;
        public AudioClip raceLap;
        public AudioClip raceFinish;

        [Header("Gameplay / Backyard Nightmare")]
        public AudioClip dogSniff;
        public AudioClip dogBarkShort;
        public AudioClip dogGrowlBarkWind;
        public AudioClip dogPawSlam;
        public AudioClip dogChomp;
        public AudioClip plushSqueak;
        public AudioClip mudSplash;
        public AudioClip waterSplash;

        [Header("UI / Menu")]
        public AudioClip uiHover;
        public AudioClip uiClick;
        public AudioClip uiBack;
        public AudioClip uiEquip;
        public TMP_FontAsset bannerFont;

        public static PlushAudioCatalog LoadDefault()
        {
            return Resources.Load<PlushAudioCatalog>(DefaultResourcesPath);
        }
    }
}
