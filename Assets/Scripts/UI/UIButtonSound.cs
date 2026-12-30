using UnityEngine;
using UnityEngine.EventSystems;

namespace PlushWorld.Audio
{
    public enum UiSoundKind
    {
        Normal,
        Back,
        Equip
    }

    /// <summary>
    /// Lightweight UI button audio trigger for PlushWorld menus & HUD.
    /// Plays sfx_ui_hover on pointer/gamepad highlight and sfx_ui_click / sfx_ui_back / sfx_ui_equip on press.
    /// </summary>
    public class UIButtonSound : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler, ISelectHandler
    {
        [SerializeField] private UiSoundKind clickKind = UiSoundKind.Normal;
        [SerializeField] private bool playHover = true;

        public void Configure(UiSoundKind kind, bool enableHover = true)
        {
            clickKind = kind;
            playHover = enableHover;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (playHover) AudioManager.Instance?.PlayUiHover();
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (playHover) AudioManager.Instance?.PlayUiHover();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            PlayClickSound();
        }

        public void PlayClickSound()
        {
            if (AudioManager.Instance == null) return;
            switch (clickKind)
            {
                case UiSoundKind.Back:
                    AudioManager.Instance.PlayUiBack();
                    break;
                case UiSoundKind.Equip:
                    AudioManager.Instance.PlayUiEquip();
                    break;
                default:
                    AudioManager.Instance.PlayUiClick();
                    break;
            }
        }
    }
}
