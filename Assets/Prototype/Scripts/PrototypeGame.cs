using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Talos.Enemies;

namespace Talos.Prototype
{
    public enum RoundState
    {
        Ready,
        Playing,
        Paused,
        Victory,
        Defeat
    }

    // Attach to Game Manager. Start reading here to understand the round.
    // This script coordinates Player, Enemy Spawner and HUD; each handles its own job.
    public sealed class PrototypeGame : MonoBehaviour
    {
        // Drag these scene/data references into the Inspector. They are saved with the scene.
        public PrototypeConfig config;

        [Header("Objects saved in the scene")]
        public PrototypePlayer player;
        public EnemySpawner spawner;
        public Camera view;

        // Public properties let the HUD and player read the round state.
        // A private set means only this class can change that property.
        public RoundState State { get; private set; } = RoundState.Ready;

        public PrototypePlayer Player
        {
            get
            {
                return player;
            }
        }

        public EnemySpawner Spawner
        {
            get
            {
                return spawner;
            }
        }

        public Camera View
        {
            get
            {
                return view;
            }
        }

        public float Remaining { get; private set; }

        public int Kills { get; private set; }

        public bool SpreadLoadout { get; set; }

        public bool Playing
        {
            get
            {
                return State == RoundState.Playing;
            }
        }

        // Default dimensions used only when the Editor setup tool builds a new arena.
        public const float ArenaWidth = 44f;
        public const float ArenaHeight = 36f;

        public event Action<RoundState> StateChanged;

        // Unity calls Awake once when the scene starts. Connect the saved scene objects
        // and subscribe to the spawner events before the player can start a round.
        private void Awake()
        {
            if (config == null || player == null || spawner == null || view == null || spawner.spawnArea == null)
            {
                Debug.LogError("Assign the configuration, Player, Enemy Spawner and Main Camera on Game Manager.");
                enabled = false;
                return;
            }

            Time.timeScale = 1f;
            Application.targetFrameRate = 120;
            Remaining = config.roundSeconds;

            // Scene objects are authored and saved in the Editor. Runtime only
            // connects gameplay callbacks; it never recreates the level/player.
            Player.Initialize(this);
            Player.Target.IsTargetable = false;

            // += subscribes a method to an event: the spawner calls us when it happens.
            // Register new variants from the saved configuration; the scene itself stays editable.
            Spawner.flamerPrefab = config.flamer;
            Spawner.miniDronePrefab = config.miniDrone;
            Spawner.specialWalkerPrefab = config.specialWalker;
            Spawner.EnemySpawned += ConfigureEnemy;
            Spawner.EnemyDefeated += OnEnemyDefeated;

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--prototype-smoke") >= 0)
            {
                Application.runInBackground = true;
                gameObject.AddComponent<PrototypeSmokeTest>().game = this;
            }
        }

        // The spawner calls this for each new enemy. Give it prototype movement
        // settings and health; EnemyAgent still handles its AI and death animation.
        internal void ConfigureEnemy(EnemyAgent enemy)
        {
            int startingHealth;
            // Preserve the existing prototype tuning. All player pellets deal one HP.
            const int meleeHealth = 3;
            const float meleeSpeed = 2.5f;
            const float rangedSpeed = 1.8f;
            const float rangedRecovery = 1f;
            switch (enemy.Kind)
            {
                case EnemyKind.Melee:
                    enemy.moveSpeed = meleeSpeed;
                    enemy.recoverySeconds = 0.65f;
                    startingHealth = meleeHealth;
                    break;
                case EnemyKind.Flamer:
                    enemy.moveSpeed = rangedSpeed;
                    enemy.recoverySeconds = rangedRecovery;
                    enemy.rangedTiles = 3f;
                    startingHealth = meleeHealth * 2;
                    break;
                case EnemyKind.MiniDrone:
                    enemy.moveSpeed = rangedSpeed * 2f;
                    enemy.recoverySeconds = rangedRecovery * 0.5f;
                    enemy.rangedTiles = config.ranged.rangedTiles + 3f;
                    enemy.tileWorldSize = config.ranged.tileWorldSize;
                    enemy.projectileSpeedMultiplier = 1.25f;
                    // Make the animation duration half the standard ranged animation,
                    // so the full attack + recovery cycle is also half as long.
                    if (enemy.attackClip != null && config.ranged.attackClip != null)
                        enemy.attackPlaybackSpeed = enemy.attackClip.length / (config.ranged.attackClip.length * 0.5f);
                    startingHealth = 1;
                    break;
                case EnemyKind.SpecialWalker:
                    enemy.moveSpeed = meleeSpeed / 1.5f;
                    enemy.recoverySeconds = 0.65f;
                    startingHealth = meleeHealth * 5;
                    break;
                default:
                    enemy.moveSpeed = rangedSpeed;
                    enemy.recoverySeconds = rangedRecovery;
                    startingHealth = 2;
                    break;
            }

            PrototypeEnemyHealth health = enemy.gameObject.AddComponent<PrototypeEnemyHealth>();
            health.Initialize(enemy, startingHealth);
        }

        // Called by the spawner when an enemy dies. Count the kill and show a short flash.
        private void OnEnemyDefeated(EnemyAgent enemy)
        {
            Kills++;
            PrototypeEffect.Flash(enemy.transform.position,
                config.bullet,
                config.spriteMaterial,
                new Color(1f, 0.65f, 0.24f),
                0.35f,
                5f);
        }

        // Unity calls Update every frame. Read start/pause/retry input here, then
        // subtract the time since the last frame from the round timer.
        private void Update()
        {
            var keyboard = Keyboard.current;

            if (Player.weapons == null && keyboard != null && (Playing || State == RoundState.Ready))
            {
                if (keyboard.digit1Key.wasPressedThisFrame)
                {
                    SpreadLoadout = false;
                }

                if (keyboard.digit2Key.wasPressedThisFrame)
                {
                    SpreadLoadout = true;
                }
            }

            if (State == RoundState.Ready)
            {
                var mouse = Mouse.current;
                bool pressedKeyboard = keyboard != null && keyboard.anyKey.wasPressedThisFrame;
                bool clickedMouse = mouse != null &&
                    (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);

                if (pressedKeyboard || clickedMouse)
                {
                    StartRound();
                }

                return;
            }

            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame || keyboard.pKey.wasPressedThisFrame)
                {
                    TogglePause();
                }

                if (!Player.IsDying && (State == RoundState.Ready || State == RoundState.Victory || State == RoundState.Defeat) && keyboard.enterKey.wasPressedThisFrame)
                {
                    StartRound();
                }

                if (!Player.IsDying && (State == RoundState.Victory || State == RoundState.Defeat) && keyboard.rKey.wasPressedThisFrame)
                {
                    StartRound();
                }
            }

            if (!Playing)
            {
                return;
            }

            Remaining = Mathf.Max(0, Remaining - Time.deltaTime);

            if (Remaining <= 0)
            {
                Finish(true);
            }
        }

        // LateUpdate runs after the other Update methods. Follow the player after
        // their position has changed, keeping the camera inside the arena.
        private void LateUpdate()
        {
            if (Player == null || View == null)
            {
                return;
            }

            float halfWidth = View.orthographicSize * View.aspect;
            Rect bounds = Spawner.spawnArea.Bounds;

            // Follow the player without letting the camera look past the arena.
            float x = bounds.center.x;
            float y = bounds.center.y;

            // If the camera is wider than the arena, keep that axis centered.
            // Otherwise, clamp the camera so its edges stay inside the bounds.
            if (bounds.width > halfWidth * 2)
            {
                x = Mathf.Clamp(Player.transform.position.x,
                    bounds.xMin + halfWidth, bounds.xMax - halfWidth);
            }

            if (bounds.height > View.orthographicSize * 2)
            {
                y = Mathf.Clamp(Player.transform.position.y,
                    bounds.yMin + View.orthographicSize, bounds.yMax - View.orthographicSize);
            }

            Vector3 destination = new Vector3(x, y, View.transform.position.z);

            // Lerp blends toward the target instead of snapping the camera.
            // This blend amount keeps the follow speed consistent at different frame rates.
            View.transform.position = Vector3.Lerp(View.transform.position,
                destination,
                1 - Mathf.Exp(-12 * Time.unscaledDeltaTime));
        }

        // Used both for the first round and for retry. Clear the old enemies and
        // bullets before resetting health, score, timer, and spawning.
        public void StartRound()
        {
            Time.timeScale = 1;
            Spawner.StopRound();

            // Remove leftovers so retry starts with a clean arena.
            foreach (var shot in FindObjectsByType<PrototypeProjectile>(FindObjectsSortMode.None))
            {
                Destroy(shot.gameObject);
            }

            foreach (var effect in FindObjectsByType<PrototypeEffect>(FindObjectsSortMode.None))
            {
                Destroy(effect.gameObject);
            }

            Kills = 0;
            Remaining = config.roundSeconds;
            Player.ResetPilot();
            View.transform.position = new Vector3(Player.transform.position.x,
                Player.transform.position.y,
                View.transform.position.z);
            SetState(RoundState.Playing);
            Spawner.BeginRound();
        }

        // Time.timeScale controls how fast game time passes. Zero pauses physics
        // and our timer/cooldowns; one resumes normal time.
        public void TogglePause()
        {
            if (Playing)
            {
                SetState(RoundState.Paused);
                Time.timeScale = 0;
            }
            else if (State == RoundState.Paused)
            {
                Time.timeScale = 1;
                SetState(RoundState.Playing);
            }
        }

        // End the round once. Turning off the target stops enemies from attacking
        // while the result message is visible.
        public void Finish(bool survived)
        {
            if (!Playing)
            {
                return;
            }

            // Death takes priority if the last hit arrives on the timer's final frame.
            bool win = survived && Player.Health > 0;
            Player.Target.IsTargetable = false;
            Spawner.StopRound();
            Player.StopMoving();
            SetState(win ? RoundState.Victory : RoundState.Defeat);
        }

        // Return to the small ready prompt. The method keeps its original name
        // for compatibility; there is no separate title-screen scene.
        public void ReturnToTitle()
        {
            Time.timeScale = 1;
            Spawner.StopRound();
            Player.Target.IsTargetable = false;
            Player.StopMoving();
            SetState(RoundState.Ready);
        }

        // Store the new round state. The event lets another script listen for
        // state changes without checking every frame.
        private void SetState(RoundState next)
        {
            State = next;
            StateChanged?.Invoke(next);
        }

        // Unity calls this when leaving Play Mode or unloading the scene. Remove
        // our event subscriptions so the spawner no longer calls this object.
        private void OnDestroy()
        {
            Time.timeScale = 1;

            if (Spawner == null)
            {
                return;
            }

            Spawner.EnemySpawned -= ConfigureEnemy;
            Spawner.EnemyDefeated -= OnEnemyDefeated;
        }
    }
}
