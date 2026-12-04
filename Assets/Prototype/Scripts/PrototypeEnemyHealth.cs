using UnityEngine;
using Talos.Enemies;

namespace Talos.Prototype
{
    // Adds hit points to an enemy while keeping Uzziel's existing death behavior.
    public sealed class PrototypeEnemyHealth : MonoBehaviour
    {
        public int Remaining { get; private set; }

        private EnemyAgent enemy;
        private SpriteRenderer spriteRenderer;
        private float flashEndTime;
        private int maximum;
        private Transform barFill;
        private GameObject barRoot;
        private Sprite barSprite;
        private Texture2D barTexture;

        // Game Manager calls this after an enemy spawns. Save its EnemyAgent
        // so reaching zero health can use the existing death behavior.
        public void Initialize(EnemyAgent owner, int health)
        {
            enemy = owner;
            Remaining = health;
            spriteRenderer = GetComponent<SpriteRenderer>();
            maximum = Mathf.Max(1, health);
            if (enemy.Kind == EnemyKind.BossHen) CreateBossBar();
        }

        // Subtract damage and briefly tint the sprite. Let EnemyAgent.Defeat notify
        // the spawner and play the death animation instead of deleting it here.
        public void Damage(int amount)
        {
            if (enemy == null || enemy.IsDefeated || amount <= 0)
            {
                return;
            }

            Remaining = Mathf.Max(0, Remaining - amount);
            flashEndTime = Time.time + 0.09f;
            if (barFill != null)
            {
                float ratio = Remaining / (float)maximum;
                barFill.localScale = new Vector3(2.36f * ratio, 0.13f, 1f);
                barFill.localPosition = new Vector3(-1.18f + 1.18f * ratio, 0f, 0f);
                if (Remaining == 0) barRoot.SetActive(false);
            }

            // Defeat also notifies the spawner and plays the enemy death animation.
            if (Remaining == 0)
            {
                enemy.Defeat();
            }
        }

        private void CreateBossBar()
        {
            if (barRoot != null) return;
            barTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            barTexture.SetPixel(0, 0, Color.white);
            barTexture.Apply();
            barSprite = Sprite.Create(barTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            barRoot = new GameObject("Boss health");
            barRoot.transform.SetParent(transform, false);
            barRoot.transform.localPosition = new Vector3(0, enemy.bossBarHeight, 0);
            AddBarPiece("White frame", Color.white, new Vector2(2.5f, 0.25f), 30);
            barFill = AddBarPiece("Red health", Color.red, new Vector2(2.36f, 0.13f), 31);
        }

        private Transform AddBarPiece(string label, Color color, Vector2 size, int order)
        {
            GameObject piece = new GameObject(label);
            piece.transform.SetParent(barRoot.transform, false);
            piece.transform.localScale = new Vector3(size.x, size.y, 1);
            SpriteRenderer renderer = piece.AddComponent<SpriteRenderer>();
            renderer.sprite = barSprite;
            renderer.color = color;
            renderer.sharedMaterial = spriteRenderer.sharedMaterial;
            renderer.sortingOrder = order;
            return piece.transform;
        }

        private void OnDestroy()
        {
            if (barSprite != null) Destroy(barSprite);
            if (barTexture != null) Destroy(barTexture);
        }

        // Return the sprite to its normal color when the hit flash has finished.
        private void Update()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            spriteRenderer.color = Time.time < flashEndTime ? new Color(1f, 0.45f, 0.45f) : Color.white;
        }
    }
}
