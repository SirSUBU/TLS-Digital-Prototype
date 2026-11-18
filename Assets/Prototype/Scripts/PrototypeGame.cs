using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Talos.Enemies;

namespace Talos.Prototype
{
    public enum RoundState { Ready, Playing, Paused, Victory, Defeat }

    public sealed class PrototypeGame : MonoBehaviour
    {
        public PrototypeConfig config;
        public RoundState State { get; private set; } = RoundState.Ready;
        public PrototypePlayer Player { get; private set; }
        public EnemySpawner Spawner { get; private set; }
        public Camera View { get; private set; }
        public float Remaining { get; private set; }
        public int Kills { get; private set; }
        public bool SpreadLoadout { get; set; }
        public bool Playing => State == RoundState.Playing;
        public const float ArenaWidth = 44f, ArenaHeight = 36f;
        public event Action<RoundState> StateChanged;
        private readonly Color floor = new Color(.035f, .065f, .09f);

        private void Awake()
        {
            if (config == null) { Debug.LogError("Prototype configuration is missing."); enabled = false; return; }
            Time.timeScale = 1f;
            Application.targetFrameRate = 120;
            Remaining = config.roundSeconds;
            CreateArena();
            var cameraObject = new GameObject("Game Camera");
            cameraObject.tag = "MainCamera";
            View = cameraObject.AddComponent<Camera>();
            View.orthographic = true;
            View.orthographicSize = 7.5f;
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = floor;
            View.transform.position = new Vector3(0, 0, -10);
            cameraObject.AddComponent<AudioListener>();

            var playerObject = new GameObject("Pilot");
            var body = playerObject.AddComponent<Rigidbody2D>();
            body.gravityScale = 0;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            playerObject.AddComponent<CircleCollider2D>().radius = .31f;
            var target = playerObject.AddComponent<EnemyTarget>();
            playerObject.AddComponent<SpriteRenderer>();
            Player = playerObject.AddComponent<PrototypePlayer>();
            Player.Initialize(this);
            target.IsTargetable = false;

            Spawner = new GameObject("Enemy Spawner").AddComponent<EnemySpawner>();
            Spawner.startOnPlay = false;
            Spawner.target = target;
            Spawner.playerCamera = View;
            Spawner.spawnArea = FindFirstObjectByType<EnemySpawnArea>();
            Spawner.meleePrefab = config.melee;
            Spawner.rangedPrefab = config.ranged;
            Spawner.initialMin = 4;
            Spawner.initialMax = 5;
            Spawner.maxAlive = 10;
            Spawner.refillThreshold = 8;
            Spawner.spawnInterval = .4f;
            Spawner.blockedSpawnLayers = 1 << 8;
            Spawner.EnemySpawned += ConfigureEnemy;
            Spawner.EnemyDefeated += OnEnemyDefeated;
            gameObject.AddComponent<PrototypeHUD>().game = this;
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
            PrototypeEffect.Flash(enemy.transform.position, config.bullet, config.spriteMaterial, new Color(1f,.65f,.24f), .35f, 5f);
        }

        private void Update()
        {
            var k = Keyboard.current;
            if (k != null && (Playing || State == RoundState.Ready))
            {
                if (k.digit1Key.wasPressedThisFrame) SpreadLoadout = false;
                if (k.digit2Key.wasPressedThisFrame) SpreadLoadout = true;
            }
            if (State == RoundState.Ready)
            {
                var mouse = Mouse.current;
                if ((k != null && k.anyKey.wasPressedThisFrame) ||
                    (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)))
                    StartRound();
                return;
            }
            if (k != null)
            {
                if (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame) TogglePause();
                if ((State == RoundState.Ready || State == RoundState.Victory || State == RoundState.Defeat) && k.enterKey.wasPressedThisFrame) StartRound();
                if ((State == RoundState.Victory || State == RoundState.Defeat) && k.rKey.wasPressedThisFrame) StartRound();
            }
            if (!Playing) return;
            Remaining = Mathf.Max(0, Remaining - Time.deltaTime);
            if (Remaining <= 0) Finish(true);
        }

        private void LateUpdate()
        {
            if (Player == null || View == null) return;
            float halfW = View.orthographicSize * View.aspect;
            float maxX = Mathf.Max(0, ArenaWidth * .5f - halfW);
            float maxY = ArenaHeight * .5f - View.orthographicSize;
            Vector3 destination = new Vector3(Mathf.Clamp(Player.transform.position.x, -maxX, maxX), Mathf.Clamp(Player.transform.position.y, -maxY, maxY), -10);
            View.transform.position = Vector3.Lerp(View.transform.position, destination, 1 - Mathf.Exp(-12 * Time.unscaledDeltaTime));
        }

        public void StartRound()
        {
            Time.timeScale = 1;
            Spawner.StopRound();
            foreach (var shot in FindObjectsByType<PrototypeProjectile>(FindObjectsSortMode.None)) Destroy(shot.gameObject);
            foreach (var fx in FindObjectsByType<PrototypeEffect>(FindObjectsSortMode.None)) Destroy(fx.gameObject);
            Kills = 0;
            Remaining = config.roundSeconds;
            Player.ResetPilot();
            View.transform.position = new Vector3(0, 0, -10);
            SetState(RoundState.Playing);
            Spawner.BeginRound();
        }

        public void TogglePause()
        {
            if (Playing) { SetState(RoundState.Paused); Time.timeScale = 0; }
            else if (State == RoundState.Paused) { Time.timeScale = 1; SetState(RoundState.Playing); }
        }

        public void Finish(bool survived)
        {
            if (!Playing) return;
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
        private void SetState(RoundState next) { State = next; StateChanged?.Invoke(next); }
        private void OnDestroy() { Time.timeScale = 1; }

        private void CreateArena()
        {
            var area = new GameObject("Arena 44 x 36").AddComponent<EnemySpawnArea>();
            area.size = new Vector2(ArenaWidth, ArenaHeight);
            // Original procedural floor; all licensed art remains unchanged.
            var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
                texture.SetPixel(x,y, x == 0 || y == 0 ? new Color(.08f,.14f,.17f) : floor);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0,0,32,32), new Vector2(.5f,.5f), 32, 0, SpriteMeshType.FullRect);
            var sr = area.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sharedMaterial = config.spriteMaterial; sr.drawMode = SpriteDrawMode.Tiled; sr.size = area.size; sr.sortingOrder = -20;
            Wall("North",new Vector2(0,18.5f),new Vector2(46,1),sprite);
            Wall("South",new Vector2(0,-18.5f),new Vector2(46,1),sprite);
            Wall("East",new Vector2(22.5f,0),new Vector2(1,36),sprite);
            Wall("West",new Vector2(-22.5f,0),new Vector2(1,36),sprite);
        }

        private void Wall(string label, Vector2 at, Vector2 size, Sprite sprite)
        {
            var obj = new GameObject(label + " boundary") { layer = 8 };
            obj.transform.position = at;
            obj.AddComponent<BoxCollider2D>().size = size;
            var sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sharedMaterial = config.spriteMaterial; sr.drawMode = SpriteDrawMode.Tiled; sr.size = size; sr.color = new Color(.3f,.8f,1f); sr.sortingOrder = -10;
        }
    }
}
