using UnityEngine;

namespace PlushWorld.UI
{
    /// <summary>
    /// Animates and toggles the purely visual (zero-physics) 3D plushies placed throughout
    /// Menu_Workshop_Final so ONLY the characters belonging to the active screen are visible
    /// (zero duplicate giraffes in frame):
    ///  - MainMenu: Hero Gira (gently waving) & Hero Bento on Hero_Platform_Deck
    ///  - ModeSelect: Mode Gira & Mode Bento on the right-side workbench
    ///  - Lobbies: none (clean softly-blurred workshop backdrop)
    ///  - Characters (Peluches): Live 5-character turntable on Crate_Pedestal_Hazard
    ///  - Options: Options Gira holding Prop_Wrench_Cartoon snugly in her right paw on Crate_Pedestal_Hazard
    /// </summary>
    public class MenuCharacterShowcase : MonoBehaviour
    {
        [Header("Scene Decor Characters (Idle / Wave)")]
        [SerializeField] private Transform heroGiraRoot;
        [SerializeField] private Transform heroGiraWaveArm;
        [SerializeField] private Transform heroBearRoot;
        [SerializeField] private Transform modeSelectGiraRoot;
        [SerializeField] private Transform modeSelectBearRoot;

        [Header("Pedestal Turntable Showcase (Crate_Pedestal_Hazard)")]
        [SerializeField] private Transform showcaseTurntable;
        [SerializeField] private GameObject[] showcaseCharacters = new GameObject[5];
        [SerializeField] private GameObject optionsWrenchGira;
        [SerializeField] private Transform optionsWrenchArm;

        private Vector3 _heroGiraBasePos;
        private Vector3 _heroBearBasePos;
        private Vector3 _modeGiraBasePos;
        private Vector3 _modeBearBasePos;
        private Vector3 _turntableBasePos;
        private Quaternion _heroWaveArmBaseRot;
        private Quaternion _optionsArmBaseRot;

        private int _selectedCharIndex;
        private bool _showingOptionsMode;
        private float _popBounceTimer;

        public int SelectedCharacterIndex => _selectedCharIndex;

        public void ConfigureReferences(
            Transform hGira,
            Transform hGiraWaveArm,
            Transform hBear,
            Transform modeGira,
            Transform turntable,
            GameObject[] characters,
            GameObject optWrenchGira,
            Transform optWrenchArm,
            Transform modeBear = null)
        {
            heroGiraRoot = hGira;
            heroGiraWaveArm = hGiraWaveArm;
            heroBearRoot = hBear;
            modeSelectGiraRoot = modeGira;
            modeSelectBearRoot = modeBear;
            showcaseTurntable = turntable;
            showcaseCharacters = characters;
            optionsWrenchGira = optWrenchGira;
            optionsWrenchArm = optWrenchArm;
        }

        private void Awake()
        {
            if (heroGiraRoot != null) _heroGiraBasePos = heroGiraRoot.localPosition;
            if (heroGiraWaveArm != null) _heroWaveArmBaseRot = heroGiraWaveArm.localRotation;
            if (heroBearRoot != null) _heroBearBasePos = heroBearRoot.localPosition;
            if (modeSelectGiraRoot != null) _modeGiraBasePos = modeSelectGiraRoot.localPosition;
            if (modeSelectBearRoot != null) _modeBearBasePos = modeSelectBearRoot.localPosition;
            if (showcaseTurntable != null) _turntableBasePos = showcaseTurntable.localPosition;
            if (optionsWrenchArm != null) _optionsArmBaseRot = optionsWrenchArm.localRotation;
        }

        /// <summary>
        /// Shows ONLY the characters belonging to the current menu screen so no duplicate
        /// characters ever appear in the background of another screen.
        /// </summary>
        public void SetActiveScreen(MenuScreenView view)
        {
            bool showHero = view == MenuScreenView.MainMenu;
            bool showMode = view == MenuScreenView.ModeSelect;
            bool showPedestal = view == MenuScreenView.Characters || view == MenuScreenView.Options;

            if (heroGiraRoot != null) heroGiraRoot.gameObject.SetActive(showHero);
            if (heroBearRoot != null) heroBearRoot.gameObject.SetActive(showHero);
            if (modeSelectGiraRoot != null) modeSelectGiraRoot.gameObject.SetActive(showMode);
            if (modeSelectBearRoot != null) modeSelectBearRoot.gameObject.SetActive(showMode);
            if (showcaseTurntable != null) showcaseTurntable.gameObject.SetActive(showPedestal);
        }

        public void ShowCharacterOnPedestal(int index, bool triggerBounce = true)
        {
            _showingOptionsMode = false;
            if (showcaseCharacters != null && showcaseCharacters.Length > 0)
            {
                _selectedCharIndex = ((index % showcaseCharacters.Length) + showcaseCharacters.Length) % showcaseCharacters.Length;
                for (int i = 0; i < showcaseCharacters.Length; i++)
                {
                    if (showcaseCharacters[i] != null)
                    {
                        showcaseCharacters[i].SetActive(i == _selectedCharIndex);
                    }
                }
            }
            if (optionsWrenchGira != null) optionsWrenchGira.SetActive(false);
            if (triggerBounce) _popBounceTimer = 0.42f;
        }

        public void ShowOptionsWrenchGira()
        {
            _showingOptionsMode = true;
            if (showcaseCharacters != null)
            {
                for (int i = 0; i < showcaseCharacters.Length; i++)
                {
                    if (showcaseCharacters[i] != null) showcaseCharacters[i].SetActive(false);
                }
            }
            if (optionsWrenchGira != null) optionsWrenchGira.SetActive(true);
            _popBounceTimer = 0.36f;
        }

        public void TriggerHeroBounce()
        {
            _popBounceTimer = 0.38f;
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            // 1. Hero Gira gentle idle breath + cheerful arm wave
            if (heroGiraRoot != null && heroGiraRoot.gameObject.activeSelf)
            {
                float bob = Mathf.Sin(t * 2.4f) * 0.025f;
                heroGiraRoot.localPosition = _heroGiraBasePos + new Vector3(0f, bob, 0f);
                if (heroGiraWaveArm != null)
                {
                    float wave = Mathf.Sin(t * 5.2f) * 18f;
                    heroGiraWaveArm.localRotation = _heroWaveArmBaseRot * Quaternion.Euler(wave, 0f, 0f);
                }
            }

            // 2. Hero Bento gentle offset idle bob
            if (heroBearRoot != null && heroBearRoot.gameObject.activeSelf)
            {
                float bob = Mathf.Sin(t * 2.1f + 1.4f) * 0.022f;
                heroBearRoot.localPosition = _heroBearBasePos + new Vector3(0f, bob, 0f);
            }

            // 3. Mode Select Gira & Bento on Workbench_Pallet_Table
            if (modeSelectGiraRoot != null && modeSelectGiraRoot.gameObject.activeSelf)
            {
                float bob = Mathf.Sin(t * 2.5f + 0.7f) * 0.024f;
                modeSelectGiraRoot.localPosition = _modeGiraBasePos + new Vector3(0f, bob, 0f);
            }
            if (modeSelectBearRoot != null && modeSelectBearRoot.gameObject.activeSelf)
            {
                float bob = Mathf.Sin(t * 2.2f + 1.8f) * 0.022f;
                modeSelectBearRoot.localPosition = _modeBearBasePos + new Vector3(0f, bob, 0f);
            }

            // 4. Showcase Pedestal gentle breathing + joyful selection pop bounce
            if (showcaseTurntable != null && showcaseTurntable.gameObject.activeSelf)
            {
                float bob = Mathf.Sin(t * 2.3f) * 0.02f;
                float scaleMul = 1f;
                if (_popBounceTimer > 0f)
                {
                    _popBounceTimer = Mathf.Max(0f, _popBounceTimer - dt);
                    float n = 1f - (_popBounceTimer / 0.42f);
                    float arc = Mathf.Sin(n * Mathf.PI);
                    bob += arc * 0.14f;
                    scaleMul = 1f + arc * 0.08f;
                }
                showcaseTurntable.localPosition = _turntableBasePos + new Vector3(0f, bob, 0f);
                showcaseTurntable.localScale = Vector3.one * scaleMul;

                if (_showingOptionsMode && optionsWrenchArm != null)
                {
                    float wrenchRock = Mathf.Sin(t * 3.1f) * 9f;
                    optionsWrenchArm.localRotation = _optionsArmBaseRot * Quaternion.Euler(wrenchRock, 0f, 0f);
                }
            }
        }
    }
}
