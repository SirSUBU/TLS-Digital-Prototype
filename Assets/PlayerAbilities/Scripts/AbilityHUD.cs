using UnityEngine;

namespace Talos.Abilities
{
    // Draws only the extra ability slots. The existing HUD still owns health,
    // gun slots and round messages. Both use the supplied pixel UI pack.
    public sealed class AbilityHUD : MonoBehaviour
    {
        public PlayerAbilities playerAbilities;
        public Texture2D slotFrame;
        public Font font;

        private GUIStyle centered;
        private GUIStyle label;

        private void OnGUI()
        {
            if (playerAbilities == null || slotFrame == null)
            {
                return;
            }

            CreateStyles();

            // Match the original HUD's 1280 x 720 layout, even in a smaller window.
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            Vector3 offset = new Vector3((Screen.width - 1280f * scale) / 2f,
                (Screen.height - 720f * scale) / 2f, 0f);
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, Vector3.one * scale);

            for (int index = 0; index < playerAbilities.SlotCount; index++)
            {
                DrawSlot(index);
            }

            GUI.matrix = previousMatrix;
        }

        private void CreateStyles()
        {
            if (centered != null)
            {
                return;
            }

            centered = new GUIStyle(GUI.skin.label);
            centered.font = font;
            centered.fontSize = 14;
            centered.alignment = TextAnchor.MiddleCenter;
            centered.normal.textColor = Color.white;

            label = new GUIStyle(centered);
            label.alignment = TextAnchor.MiddleLeft;
        }

        private void DrawSlot(int index)
        {
            PlayerAbilities.AbilitySlot slot = playerAbilities.slots[index];

            if (slot == null)
            {
                return;
            }

            Rect frame = new Rect(18f + index * 70f, 76f, 64f, 64f);
            GUI.DrawTexture(frame, slotFrame);
            AbilityDefinition ability = playerAbilities.GetEquipped(index);
            string status = "empty";

            if (ability != null)
            {
                if (ability.icon != null)
                {
                    Rect icon = new Rect(frame.x + 7f, frame.y + 6f, 50f, 34f);
                    GUI.DrawTexture(icon, ability.icon.texture, ScaleMode.ScaleToFit);
                }

                float remaining = playerAbilities.GetCooldownRemaining(index);
                status = "ready";

                if (remaining > 0f)
                {
                    status = remaining.ToString("0.0") + "s";
                }

                if (frame.Contains(Event.current.mousePosition))
                {
                    GUI.Label(new Rect(18f, 166f, 400f, 24f), ability.displayName, label);
                }
            }

            GUI.Label(new Rect(frame.x, frame.y + 37f, frame.width, 22f), slot.key.ToString(), centered);
            GUI.Label(new Rect(frame.x - 3f, frame.y + 65f, frame.width + 6f, 22f), status, centered);
        }
    }
}
