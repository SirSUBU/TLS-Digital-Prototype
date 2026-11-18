using UnityEngine;

namespace Talos.Prototype
{
    // Minimal prototype overlay. Every frame/panel below uses the supplied UI
    // pack unchanged; gameplay remains visible behind the small start prompt.
    public sealed class PrototypeHUD : MonoBehaviour
    {
        public PrototypeGame game;

        private GUIStyle label;
        private GUIStyle centered;
        private GUIStyle small;
        private GUIStyle panel;

        // Create the font and panel styles once. They use the supplied UI pack,
        // so there is no need to recreate them every time Unity draws the HUD.
        private void CreateStyles()
        {
            if (label != null)
            {
                return;
            }

            label = new GUIStyle(GUI.skin.label);
            label.font = game.config.font;
            label.fontSize = 20;
            label.normal.textColor = Color.white;

            centered = new GUIStyle(label);
            centered.alignment = TextAnchor.MiddleCenter;

            small = new GUIStyle(label);
            small.fontSize = 16;

            panel = new GUIStyle();
            panel.normal.background = game.config.panel;
            panel.border = new RectOffset(4, 4, 4, 4);
        }

        // Unity calls OnGUI to draw this simple prototype HUD, sometimes more than
        // once per frame. Keep gameplay updates out of this method. Rect values
        // below use a 1280 x 720 reference layout, scaled to the current window.
        private void OnGUI()
        {
            if (game == null || game.Player == null)
            {
                return;
            }

            CreateStyles();

            // Fit the reference layout inside the window, keeping its proportions.
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1280 * scale) / 2, (Screen.height - 720 * scale) / 2),
                Quaternion.identity,
                Vector3.one * scale);

            DrawHealth();

            int seconds = Mathf.CeilToInt(game.Remaining);
            GUI.Label(new Rect(1160, 18, 110, 30), $"{seconds / 60:00}:{seconds % 60:00}", centered);

            // The two slots stay near the bottom center.
            DrawGunSlot(new Rect(552, 590, 84, 84), 1, game.config.gun, !game.SpreadLoadout);
            DrawGunSlot(new Rect(644, 590, 84, 84), 2, game.config.shotgun, game.SpreadLoadout);

            GUI.Label(new Rect(18, 681, 980, 25),
                "WASD move   Mouse aim   Left click fire   1/2 switch gun   Shift dash   Right click burst",
                small);
            GUI.Label(new Rect(950, 681, 320, 25),
                $"Dash {Cooldown(game.Player.DashRemaining)}  Burst {Cooldown(game.Player.BurstRemaining)}",
                small);

            switch (game.State)
            {
                case RoundState.Ready:
                    Popup("Press any key to start");
                    break;
                case RoundState.Paused:
                    Popup("Paused - Esc to resume");
                    break;
                case RoundState.Victory:
                    Popup("You survived! Press R to retry");
                    break;
                case RoundState.Defeat:
                    Popup("You died. Press R to retry");
                    break;
            }

            // Restore GUI state so this HUD does not affect other OnGUI scripts.
            GUI.matrix = previous;
        }

        // Draw the empty bar first, then clip the filled bar to the remaining
        // health fraction. For example, 3 / 6 health shows half the fill.
        private void DrawHealth()
        {
            Rect bar = new Rect(18, 18, 212, 40);
            GUI.DrawTexture(bar, game.config.healthFrame);

            // Clip the actual pack's full bar, retaining its original pixels.
            float fraction = game.Player.Health / (float)PrototypePlayer.MaxHealth;
            GUI.BeginGroup(new Rect(bar.x, bar.y, bar.width * fraction, bar.height));
            GUI.DrawTexture(new Rect(0, 0, bar.width, bar.height), game.config.healthFill);
            GUI.EndGroup();
            GUI.Label(bar, $"HP {game.Player.Health}/{PrototypePlayer.MaxHealth}", centered);
        }

        // Draw one inventory slot. The selected gun uses the highlighted frame;
        // the number underneath tells the player which key selects it.
        private void DrawGunSlot(Rect rect, int number, Sprite gun, bool selected)
        {
            GUI.DrawTexture(rect, selected ? game.config.selectedSlot : game.config.slot);

            if (gun != null)
            {
                GUI.DrawTexture(new Rect(rect.x + 10, rect.y + 14, 64, 36),
                    gun.texture,
                    ScaleMode.ScaleToFit);
            }

            GUI.Label(new Rect(rect.x, rect.y + 53, rect.width, 26), number.ToString(), centered);
        }

        // Use the same small panel for the ready, pause, and end-of-round messages.
        private void Popup(string message)
        {
            Rect rect = new Rect(450, 270, 380, 72);
            GUI.Box(rect, GUIContent.none, panel);
            GUI.Label(rect, message, centered);
        }

        // Turn a remaining cooldown into the short text displayed by the HUD.
        private static string Cooldown(float seconds)
        {
            if (seconds > 0)
            {
                return seconds.ToString("0.0") + "s";
            }

            return "ready";
        }
    }
}
