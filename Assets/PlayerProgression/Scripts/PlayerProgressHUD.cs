using Talos.Prototype;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Talos.Progression
{
    // Updates saved UI objects. No runtime window or layout generation.
    public class PlayerProgressHUD : MonoBehaviour
    {
        [Header("Player connections")]
        public PrototypeGame game;
        public PlayerStats stats;
        public PlayerExperience experience;

        [Header("Experience meter")]
        public UnityEngine.UI.Image experienceFill;
        public TMP_Text experienceLabel;

        [Header("Stats window")]
        public GameObject panel;
        public TMP_Text values;
        public UnityEngine.UI.Button openButton;
        public UnityEngine.UI.Button closeButton;
        public Key statsKey = Key.Tab;

        private bool pausedByPanel;

        private void Start()
        {
            panel.SetActive(false);
            openButton.onClick.AddListener(TogglePanel);
            closeButton.onClick.AddListener(ClosePanel);
            game.StateChanged += OnStateChanged;
            game.RoundStarted += CloseWithoutResuming;
        }

        private void Update()
        {
            if (game == null || stats == null || experience == null)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard[statsKey].wasPressedThisFrame)
            {
                TogglePanel();
            }

            openButton.interactable = game.State == RoundState.Playing || game.State == RoundState.Paused;
            experienceFill.fillAmount = experience.AtMaximumLevel ? 1f
                : experience.Experience / (float)experience.ExperienceNeeded;
            experienceLabel.text = experience.AtMaximumLevel
                ? "LV " + experience.Level + "  /  MAX"
                : "LV " + experience.Level + "   " + experience.Experience + " / " + experience.ExperienceNeeded + " XP";

            if (panel.activeSelf)
            {
                UpdateStats();
            }
        }

        private void UpdateStats()
        {
            string recovery = stats.HealthPerSecond.ToString("0.##") + " HP/s";
            if (stats.RegenerationWait > 0f)
            {
                recovery += " (" + Mathf.CeilToInt(stats.RegenerationWait) + "s wait)";
            }

            values.text = experience.Level + "\n"
                + game.Player.Health + " / " + stats.MaximumHealth + "\n"
                + recovery + "\n"
                + stats.DamageMultiplier.ToString("0.00") + "x\n"
                + stats.IncomingDamage() + " HP\n"
                + stats.FireRate.ToString("0.00") + "x\n"
                + stats.ProcRate.ToString("0.00") + "x\n"
                + (stats.DamageReduction * 100f).ToString("0") + "%\n"
                + stats.baseStats.moveSpeed.ToString("0.0");
        }

        public void TogglePanel()
        {
            if (panel.activeSelf)
            {
                ClosePanel();
                return;
            }

            if (game.State != RoundState.Playing && game.State != RoundState.Paused)
            {
                return;
            }

            pausedByPanel = game.Playing;
            if (pausedByPanel)
            {
                game.TogglePause();
            }

            panel.SetActive(true);
            UpdateStats();
        }

        public void ClosePanel()
        {
            bool shouldResume = pausedByPanel && game.State == RoundState.Paused;
            CloseWithoutResuming();
            if (shouldResume)
            {
                game.TogglePause();
            }
        }

        private void CloseWithoutResuming()
        {
            panel.SetActive(false);
            pausedByPanel = false;
        }

        private void OnStateChanged(RoundState state)
        {
            // Escape/P already resumes through Game Manager. Don't pause again.
            if (state != RoundState.Paused)
            {
                CloseWithoutResuming();
            }
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.StateChanged -= OnStateChanged;
                game.RoundStarted -= CloseWithoutResuming;
            }

            if (openButton != null)
            {
                openButton.onClick.RemoveListener(TogglePanel);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(ClosePanel);
            }
        }
    }
}
