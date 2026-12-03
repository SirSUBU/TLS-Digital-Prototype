using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Talos.Enemies;

namespace Talos.Prototype
{
    // Opt-in integration checks in an actual built player. Never runs during
    // normal play. Exercises physics, legacy enemy callbacks and run transitions.
    public sealed class PrototypeSmokeTest : MonoBehaviour
    {
        public PrototypeGame game;
        private readonly List<string> passed = new List<string>();
        private readonly List<string> errors = new List<string>();

        // Optional automation only: listen for errors while this check is running.
        private void OnEnable()
        {
            Application.logMessageReceived += Log;
        }

        // Remove the error listener when the optional check stops.
        private void OnDisable()
        {
            Application.logMessageReceived -= Log;
        }

        // Collect errors for the report. Normal gameplay does not use this listener.
        private void Log(string message, string trace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            {
                errors.Add(message);
            }
        }

        // Record the result of one automated check without stopping the remaining checks.
        private void Check(bool value, string label)
        {
            if (value)
            {
                passed.Add(label);
            }
            else
            {
                errors.Add("FAILED: " + label);
            }
        }

        // Optional automated walkthrough, enabled only by --prototype-smoke.
        // It simulates input and round transitions; it is not the game start logic.
        private IEnumerator Start()
        {
            yield return null;
            Check(game.State == RoundState.Ready, "arena starts with ready prompt and serialized assets");
            Check(FindObjectsByType<PrototypePlayer>(FindObjectsSortMode.None).Length == 1 && FindObjectsByType<Camera>(FindObjectsSortMode.None).Length == 1 && FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None).Length == 1,
                "saved scene objects are reused without duplicate player, camera or spawner");
            string screenshot = Arg("-smokeScreenshot");

            if (screenshot != null)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.ChangeExtension(screenshot, null) + "-ready.png");
                yield return new WaitForSeconds(0.3f);
            }

            // A virtual keyboard checks the real input path without OS input.
            var keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A));
            yield return null;
            yield return null;
            Check(game.Playing, "any-key input starts the round");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit2));
            yield return null;
            yield return null;
            Check(game.SpreadLoadout, "2 selects the second inventory weapon");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1));
            yield return null;
            yield return null;
            Check(!game.SpreadLoadout, "1 reselects the primary inventory weapon");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            game.Player.ResetPilot();
            yield return new WaitForSeconds(0.5f);
            Check(game.Spawner.AliveCount > 0, "real enemy prefabs spawn");
            game.Spawner.StopRound();
            // Test the actual spawn configuration of every enemy, without random selection.
            var variants = new[] { game.config.melee, game.config.ranged, game.config.flamer, game.config.miniDrone, game.config.specialWalker };
            int[] expectedHealth = { 3, 2, 6, 1, 15 };
            for (int i = 0; i < variants.Length; i++)
            {
                if (variants[i] == null) { Check(false, "enemy variant prefab " + i + " is assigned"); continue; }
                var variant = Instantiate(variants[i], new Vector3(10, 10, 0), Quaternion.identity);
                variant.enabled = false;
                game.ConfigureEnemy(variant);
                var variantHealth = variant.GetComponent<PrototypeEnemyHealth>();
                Check(variantHealth.Remaining == expectedHealth[i], variant.Kind + " has expected HP");
                for (int hit = 1; hit < expectedHealth[i]; hit++) variantHealth.Damage(1);
                Check(!variant.IsDefeated && variantHealth.Remaining == 1, variant.Kind + " survives until final bullet");
                variantHealth.Damage(1);
                Check(variant.IsDefeated, variant.Kind + " plays death on final bullet");
                Destroy(variant.gameObject);
            }
            yield return null;
            var enemy = Instantiate(game.config.melee, new Vector3(3, 0, 0), Quaternion.identity);
            enemy.Initialize(game.Player.Target);
            enemy.enabled = false;
            var hp = enemy.gameObject.AddComponent<PrototypeEnemyHealth>();
            hp.Initialize(enemy, 2);
            Check(game.Player.TryShoot(Vector2.right, false), "primary can fire");
            yield return new WaitForSeconds(0.23f);
            Check(hp.Remaining == 1, "primary projectile damages enemy through 2D collision");
            game.Player.TryShoot(Vector2.right, false);
            yield return new WaitForSeconds(0.23f);
            Check(enemy.IsDefeated, "projectile damage triggers existing enemy death");
            Check(game.Player.TryShoot(Vector2.right, true), "burst activates");
            Check(!game.Player.TryShoot(Vector2.right, true), "burst cannot bypass cooldown");
            Check(game.Player.TryDash(), "dash activates");
            Check(!game.Player.TryDash(), "dash cannot bypass cooldown");
            yield return new WaitForSeconds(0.25f);
            game.Player.StopMoving();
            float time = game.Remaining;
            float cooldown = game.Player.BurstRemaining;
            game.TogglePause();
            yield return new WaitForSecondsRealtime(0.25f);
            Check(Mathf.Abs(game.Remaining - time) < 0.001f && Mathf.Abs(game.Player.BurstRemaining - cooldown) < 0.001f,
                "pause freezes timer and cooldowns");
            Check(!game.Player.TryShoot(Vector2.right, false), "pause blocks weapons");
            game.TogglePause();
            yield return new WaitForSeconds(0.2f);
            Vector2 position = game.Player.transform.position;
            var enemyShot = Instantiate(game.config.ranged.projectilePrefab,
                position + Vector2.right,
                Quaternion.identity);
            enemyShot.Launch(null, game.Player.Target, Vector2.left);
            yield return new WaitForSeconds(0.3f);
            Check(game.Player.Health == 5, "enemy projectile damages player through existing hit event");
            game.Player.Target.RequestHit(EnemyKind.Melee, null, position);
            Check(game.Player.Health == 5, "hit invulnerability prevents stacked damage");
            for (int i = 0; i < 5; i++)
            {
                yield return new WaitForSeconds(0.75f);
                game.Player.Target.RequestHit(EnemyKind.Melee, null, position);
            }

            Check(game.State == RoundState.Defeat && !game.Player.Target.IsTargetable,
                "zero health ends the round");
            game.StartRound();
            yield return null;
            Check(game.Player.Health == 6 && game.Kills == 0 && game.Player.BurstRemaining == 0 && Time.timeScale == 1,
                "retry resets player, score and cooldowns");
            game.config.roundSeconds = 0.35f;
            game.StartRound();
            yield return new WaitForSeconds(0.5f);
            Check(game.State == RoundState.Victory && !game.Spawner.IsRunning && game.Spawner.AliveCount == 0,
                "timer completion stops and clears enemy round");
            game.config.roundSeconds = 120;
            game.StartRound();
            yield return new WaitForSeconds(0.75f);
            Check(game.State == RoundState.Playing && game.Player.Health == 6,
                "second retry returns to playable state");

            if (screenshot != null)
            {
                ScreenCapture.CaptureScreenshot(screenshot);
                yield return new WaitForSeconds(0.4f);
            }

            InputSystem.RemoveDevice(keyboard);
            var report = new SmokeReport();
            report.passed = passed.ToArray();
            report.errors = errors.ToArray();
            report.success = errors.Count == 0;
            string reportPath = Arg("-smokeReport");

            if (reportPath != null)
            {
                File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            }

            Debug.Log("[Talos Smoke] " + JsonUtility.ToJson(report));
            Application.Quit(report.success ? 0 : 1);
        }

        // Read a report or screenshot path from the optional command-line arguments.
        private static string Arg(string name)
        {
            string[] a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        [Serializable]
        private sealed class SmokeReport
        {
            public bool success;
            public string[] passed, errors;
        }
    }
}
