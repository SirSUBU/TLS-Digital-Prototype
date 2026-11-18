using UnityEngine;

namespace Talos.Prototype
{
    // Short-lived sprites used for bullet impacts and the trail behind a dash.
    public sealed class PrototypeEffect : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private Color startingColor;
        private float elapsed;
        private float duration;

        // Create a temporary sprite for an impact or dash trail. This effect has
        // no collider and cannot cause damage.
        public static void Flash(Vector3 position,
            Sprite art,
            Material material,
            Color color,
            float lifetime,
            float scale)
        {
            if (art == null)
            {
                return;
            }

            var effectObject = new GameObject("Combat feedback");
            effectObject.transform.position = position;
            effectObject.transform.localScale = Vector3.one * scale;

            var renderer = effectObject.AddComponent<SpriteRenderer>();
            renderer.sprite = art;
            renderer.sharedMaterial = material;
            renderer.color = color;
            renderer.sortingOrder = 9;

            var effect = effectObject.AddComponent<PrototypeEffect>();
            effect.spriteRenderer = renderer;
            effect.startingColor = color;
            effect.duration = lifetime;
        }

        // Fade the sprite by reducing its alpha (transparency), then remove it
        // when its lifetime runs out.
        private void Update()
        {
            elapsed += Time.deltaTime;
            float alpha = startingColor.a * (1 - elapsed / duration);
            spriteRenderer.color = new Color(startingColor.r, startingColor.g, startingColor.b, alpha);

            if (elapsed >= duration)
            {
                Destroy(gameObject);
            }
        }
    }
}
