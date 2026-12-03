using UnityEngine;

namespace Talos.Enemies
{
    // Optional rectangular valid area. Replace/extend with the future map contract.
    public sealed class EnemySpawnArea : MonoBehaviour
    {
        public Vector2 size = new Vector2(34f, 26f);

        public Rect Bounds
        {
            get
            {
                Vector2 center = transform.position;
                Vector2 safe = new Vector2(Mathf.Max(0f, size.x), Mathf.Max(0f, size.y));
                return new Rect(center - safe / 2f, safe);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(transform.position, new Vector3(size.x, size.y, 0f));
        }
    }
}
