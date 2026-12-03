using TMPro;
using UnityEngine;

namespace Talos.Abilities
{
    // One visible card in the action bar. The HUD supplies values; this component
    // only changes its images and labels.
    public sealed class HudActionSlot : MonoBehaviour
    {
        public UnityEngine.UI.Image frame;
        public UnityEngine.UI.Image icon;
        public UnityEngine.UI.Image cooldownCover;
        public TMP_Text keyLabel;
        public TMP_Text nameLabel;
        public TMP_Text cooldownLabel;
        public Sprite normalFrame;
        public Sprite selectedFrame;
        [HideInInspector]
        public bool isDropTarget;

        public void ShowWeapon(Sprite artwork, string title, string key, bool selected)
        {
            ShowAction(artwork, title, key, 0f, 1f, true);
            frame.sprite = selected ? selectedFrame : normalFrame;
        }

        public void ShowAction(Sprite artwork, string title, string key,
            float remaining, float duration, bool available)
        {
            icon.sprite = artwork;
            icon.enabled = artwork != null;
            keyLabel.text = key;
            nameLabel.text = title;
            frame.sprite = isDropTarget ? selectedFrame : normalFrame;

            // A dark cover shrinks as the cooldown ends. The number is seconds
            // remaining, so readiness is readable without relying on color alone.
            cooldownCover.fillAmount = Mathf.Clamp01(remaining / Mathf.Max(0.1f, duration));
            cooldownCover.enabled = available && remaining > 0f;
            cooldownLabel.text = remaining > 0f ? remaining.ToString("0.0") : "";
            icon.color = remaining > 0f ? new Color(0.55f, 0.65f, 0.7f) : Color.white;
            frame.color = available ? Color.white : new Color(0.5f, 0.6f, 0.65f);
        }
    }
}
