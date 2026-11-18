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
        private void OnEnable()
        {
            Application.logMessageReceived += Log;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= Log;
        }

        private void Log(string message, string trace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                errors.Add(message);
        }

        private void Check(bool value, string label)
        {
            if (value)
                passed.Add(label);
            else
                errors.Add("FAILED: " + label);
        }

        private IEnumerator Start()
        {
            yield return null;
            Check(game.State == RoundState.Ready, "arena starts with ready prompt and serialized assets");
            Check(FindObjectsByType<PrototypePlayer>(FindObjectsSortMode.None).Length == 1 && FindObjectsByType<Camera>(FindObjectsSortMode.None).Length == 1 && FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None).Length == 1, "saved scene objects are reused without duplicate player, camera or spawner");
            string screenshot = Arg("-smokeScreenshot");
            if (screenshot != null)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.ChangeExtension(screenshot, null) + "-ready.png");
                yield return new WaitForSeconds(.3f);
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
            yield return new WaitForSeconds(.5f);
            Check(game.Spawner.AliveCount > 0, "real enemy prefabs spawn");
            game.Spawner.StopRound();
            var enemy = Instantiate(game.config.melee, new Vector3(3, 0, 0), Quaternion.identity);
            enemy.Initialize(game.Player.Target);
            enemy.enabled = false;
            var hp = enemy.gameObject.AddComponent<PrototypeEnemyHealth>();
            hp.Initialize(enemy, 2);
            Check(game.Player.TryShoot(Vector2.right, false), "primary can fire");
            yield return new WaitForSeconds(.23f);
            Check(hp.Remaining == 1, "primary projectile damages enemy through 2D collision");
            game.Player.TryShoot(Vector2.right, false);
            yield return new WaitForSeconds(.23f);
            Check(enemy.IsDefeated, "projectile damage triggers existing enemy death");
            Check(game.Player.TryShoot(Vector2.right, true), "burst activates");
            Check(!game.Player.TryShoot(Vector2.right, true), "burst cannot bypass cooldown");
            Check(game.Player.TryDash(), "dash activates");
            Check(!game.Player.TryDash(), "dash cannot bypass cooldown");
            yield return new WaitForSeconds(.25f);
            game.Player.StopMoving();
            float time = game.Remaining, cooldown = game.Player.BurstRemaining;
            game.TogglePause();
            yield return new WaitForSecondsRealtime(.25f);
            Check(Mathf.Abs(game.Remaining - time) < .001f && Mathf.Abs(game.Player.BurstRemaining - cooldown) < .001f, "pause freezes timer and cooldowns");
            Check(!game.Player.TryShoot(Vector2.right, false), "pause blocks weapons");
            game.TogglePause();
            yield return new WaitForSeconds(.2f);
            Vector2 position = game.Player.transform.position;
            var enemyShot = Instantiate(game.config.ranged.projectilePrefab, position + Vector2.right, Quaternion.identity);
            enemyShot.Launch(null, game.Player.Target, Vector2.left);
            yield return new WaitForSeconds(.3f);
            Check(game.Player.Health == 5, "enemy projectile damages player through existing hit event");
            game.Player.Target.RequestHit(EnemyKind.Melee, null, position);
            Check(game.Player.Health == 5, "hit invulnerability prevents stacked damage");
            for (int i = 0; i < 5; i++)
            {
                yield return new WaitForSeconds(.75f);
                game.Player.Target.RequestHit(EnemyKind.Melee, null, position);
            }

            Check(game.State == RoundState.Defeat && !game.Player.Target.IsTargetable, "zero health ends the round");
            game.StartRound();
            yield return null;
            Check(game.Player.Health == 6 && game.Kills == 0 && game.Player.BurstRemaining == 0 && Time.timeScale == 1, "retry resets player, score and cooldowns");
            game.config.roundSeconds = .35f;
            game.StartRound();
            yield return new WaitForSeconds(.5f);
            Check(game.State == RoundState.Victory && !game.Spawner.IsRunning && game.Spawner.AliveCount == 0, "timer completion stops and clears enemy round");
            game.config.roundSeconds = 120;
            game.StartRound();
            yield return new WaitForSeconds(.75f);
            Check(game.State == RoundState.Playing && game.Player.Health == 6, "second retry returns to playable state");
            if (screenshot != null)
            {
                ScreenCapture.CaptureScreenshot(screenshot);
                yield return new WaitForSeconds(.4f);
            }

            InputSystem.RemoveDevice(keyboard);
            var report = new SmokeReport{passed = passed.ToArray(), errors = errors.ToArray(), success = errors.Count == 0};
            string reportPath = Arg("-smokeReport");
            if (reportPath != null)
                File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Debug.Log("[Talos Smoke] " + JsonUtility.ToJson(report));
            Application.Quit(report.success ? 0 : 1);
        }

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
