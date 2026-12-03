using UnityEngine;
using UnityEngine.InputSystem;

namespace Talos.Enemies.Testing
{
    // Test harness only. Not the team's player implementation.
    [RequireComponent(typeof(Rigidbody2D), typeof(EnemyTarget), typeof(SpriteRenderer))]
    public sealed class EnemyPrototypePlayer : MonoBehaviour
    {
        public float moveSpeed = 5f;
        public Camera testCamera;
        public EnemySpawner spawner;
        private Rigidbody2D body;
        private EnemyTarget target;
        private SpriteRenderer sprite;
        private Vector2 startPosition;
        private Vector2 movement;
        private int hits;
        private int defeats;
        private float flashUntil;
        private Color originalColor;
        private string lastEvent = "No hits yet";

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            target = GetComponent<EnemyTarget>();
            sprite = GetComponent<SpriteRenderer>();
            startPosition = body.position;
            originalColor = sprite.color;
        }

        private void OnEnable()
        {
            target.HitRequested += RecordHit;
            if (spawner != null)
            {
                spawner.EnemyDefeated += RecordDefeat;
            }
        }

        private void OnDisable()
        {
            target.HitRequested -= RecordHit;
            if (spawner != null)
            {
                spawner.EnemyDefeated -= RecordDefeat;
            }
        }

        private void RecordHit(EnemyKind kind, EnemyAgent source, Vector2 point)
        {
            hits++;
            flashUntil = Time.time + 0.15f;
            lastEvent = kind + " hit";
            Debug.Log("[Enemy test] " + lastEvent + "; hit notifications: " + hits);
        }

        private void RecordDefeat(EnemyAgent enemy)
        {
            defeats++;
        }

        private void Update()
        {
            Keyboard key = Keyboard.current;
            movement = Vector2.zero;
            if (key != null)
            {
                if (key.wKey.isPressed || key.upArrowKey.isPressed)
                {
                    movement.y += 1;
                }

                if (key.sKey.isPressed || key.downArrowKey.isPressed)
                {
                    movement.y -= 1;
                }

                if (key.dKey.isPressed || key.rightArrowKey.isPressed)
                {
                    movement.x += 1;
                }

                if (key.aKey.isPressed || key.leftArrowKey.isPressed)
                {
                    movement.x -= 1;
                }

                if (key.kKey.wasPressedThisFrame)
                {
                    DefeatNearest();
                }

                if (key.rKey.wasPressedThisFrame)
                {
                    ResetTest();
                }
            }

            movement = Vector2.ClampMagnitude(movement, 1f);
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && testCamera != null)
            {
                Vector3 screen = mouse.position.ReadValue();
                screen.z = Mathf.Abs(testCamera.transform.position.z - transform.position.z);
                Vector2 point = testCamera.ScreenToWorldPoint(screen);
                foreach (Collider2D c in Physics2D.OverlapPointAll(point))
                {
                    EnemyAgent enemy = c.GetComponentInParent<EnemyAgent>();
                    if (enemy != null && !enemy.IsDefeated)
                    {
                        enemy.Defeat();
                        break;
                    }
                }
            }

            sprite.color = Time.time < flashUntil ? Color.red : originalColor;
        }

        private void FixedUpdate()
        {
            body.linearVelocity = movement * moveSpeed;
        }

        private void DefeatNearest()
        {
            EnemyAgent nearest = null;
            float best = float.PositiveInfinity;
            foreach (EnemyAgent enemy in FindObjectsByType<EnemyAgent>(FindObjectsSortMode.None))
            {
                if (enemy.IsDefeated)
                {
                    continue;
                }

                float distance = ((Vector2)enemy.transform.position - body.position).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    nearest = enemy;
                }
            }

            if (nearest != null)
            {
                nearest.Defeat();
            }
        }

        private void ResetTest()
        {
            if (spawner == null)
            {
                return;
            }

            spawner.StopRound();
            body.position = startPosition;
            body.linearVelocity = Vector2.zero;
            movement = Vector2.zero;
            hits = 0;
            defeats = 0;
            lastEvent = "Reset";
            flashUntil = 0;
            spawner.BeginRound();
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12, 12, 350, 180), GUI.skin.box);
            GUILayout.Label("TALOS — enemy-only test (no health values)");
            GUILayout.Label("WASD / arrows: move | K: defeat nearest");
            GUILayout.Label("Click enemy: defeat | R: reset test");
            if (spawner != null)
            {
                GUILayout.Label($"Alive: {spawner.AliveCount}  |  Queued: {spawner.PendingCount}  |  Defeated: {defeats}");
            }

            GUILayout.Label($"Hit notifications: {hits}  |  {lastEvent}");
            GUILayout.EndArea();
        }
    }
}
