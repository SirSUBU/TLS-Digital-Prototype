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

    public sealed class PrototypeGame : MonoBehaviour
    {
        public PrototypeConfig config;
        [Header("Objects saved in the scene")]
        public PrototypePlayer player;
        public EnemySpawner spawner;
        public Camera view;
        public RoundState State { get; private set; } = RoundState.Ready;
        public PrototypePlayer Player => player;
        public EnemySpawner Spawner => spawner;
        public Camera View => view;
        public float Remaining { get; private set; }

        public int Kills { get; private set; }

        public bool SpreadLoadout { get; set; }

        public bool Playing => State == RoundState.Playing;
        public const float ArenaWidth = 44f, ArenaHeight = 36f;
        public event Action<RoundState> StateChanged;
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
            Spawner.EnemySpawned += ConfigureEnemy;
            Spawner.EnemyDefeated += OnEnemyDefeated;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--prototype-smoke") >= 0)
            {
                Application.runInBackground = true;
                gameObject.AddComponent<PrototypeSmokeTest>().game = this;
            }
        }

        private void ConfigureEnemy(EnemyAgent enemy)
        {
            enemy.moveSpeed = enemy.Kind == EnemyKind.Melee ? 2.5f : 1.8f;
            enemy.recoverySeconds = enemy.Kind == EnemyKind.Melee ? .65f : 1f;
            enemy.gameObject.AddComponent<PrototypeEnemyHealth>().Initialize(enemy, enemy.Kind == EnemyKind.Melee ? 3 : 2);
        }

        private void OnEnemyDefeated(EnemyAgent enemy)
        {
            Kills++;
            PrototypeEffect.Flash(enemy.transform.position, config.bullet, config.spriteMaterial, new Color(1f, .65f, .24f), .35f, 5f);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (Playing || State == RoundState.Ready))
            {
                if (keyboard.digit1Key.wasPressedThisFrame)
                    SpreadLoadout = false;
                if (keyboard.digit2Key.wasPressedThisFrame)
                    SpreadLoadout = true;
            }

            if (State == RoundState.Ready)
            {
                var mouse = Mouse.current;
                if ((keyboard != null && keyboard.anyKey.wasPressedThisFrame) || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)))
                    StartRound();
                return;
            }

            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame || keyboard.pKey.wasPressedThisFrame)
                    TogglePause();
                if ((State == RoundState.Ready || State == RoundState.Victory || State == RoundState.Defeat) && keyboard.enterKey.wasPressedThisFrame)
                    StartRound();
                if ((State == RoundState.Victory || State == RoundState.Defeat) && keyboard.rKey.wasPressedThisFrame)
                    StartRound();
            }

            if (!Playing)
                return;
            Remaining = Mathf.Max(0, Remaining - Time.deltaTime);
            if (Remaining <= 0)
                Finish(true);
        }

        private void LateUpdate()
        {
            if (Player == null || View == null)
                return;
            float halfWidth = View.orthographicSize * View.aspect;
            Rect bounds = Spawner.spawnArea.Bounds;
            // Follow the player without letting the camera look past the arena.
            float x = bounds.width <= halfWidth * 2 ? bounds.center.x : Mathf.Clamp(Player.transform.position.x, bounds.xMin + halfWidth, bounds.xMax - halfWidth);
            float y = bounds.height <= View.orthographicSize * 2 ? bounds.center.y : Mathf.Clamp(Player.transform.position.y, bounds.yMin + View.orthographicSize, bounds.yMax - View.orthographicSize);
            Vector3 destination = new Vector3(x, y, View.transform.position.z);
            View.transform.position = Vector3.Lerp(View.transform.position, destination, 1 - Mathf.Exp(-12 * Time.unscaledDeltaTime));
        }

        public void StartRound()
        {
            Time.timeScale = 1;
            Spawner.StopRound();
            // Remove leftovers so retry starts with a clean arena.
            foreach (var shot in FindObjectsByType<PrototypeProjectile>(FindObjectsSortMode.None))
                Destroy(shot.gameObject);
            foreach (var effect in FindObjectsByType<PrototypeEffect>(FindObjectsSortMode.None))
                Destroy(effect.gameObject);
            Kills = 0;
            Remaining = config.roundSeconds;
            Player.ResetPilot();
            View.transform.position = new Vector3(Player.transform.position.x, Player.transform.position.y, View.transform.position.z);
            SetState(RoundState.Playing);
            Spawner.BeginRound();
        }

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

        public void Finish(bool survived)
        {
            if (!Playing)
                return;
            // Death takes priority if the last hit arrives on the timer's final frame.
            bool win = survived && Player.Health > 0;
            Player.Target.IsTargetable = false;
            Spawner.StopRound();
            Player.StopMoving();
            SetState(win ? RoundState.Victory : RoundState.Defeat);
        }

        public void ReturnToTitle()
        {
            Time.timeScale = 1;
            Spawner.StopRound();
            Player.Target.IsTargetable = false;
            Player.StopMoving();
            SetState(RoundState.Ready);
        }

        private void SetState(RoundState next)
        {
            State = next;
            StateChanged?.Invoke(next);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1;
            if (Spawner == null)
                return;
            Spawner.EnemySpawned -= ConfigureEnemy;
            Spawner.EnemyDefeated -= OnEnemyDefeated;
        }
    }
}
