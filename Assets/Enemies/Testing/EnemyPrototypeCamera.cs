using UnityEngine;

namespace Talos.Enemies.Testing
{
    // Test camera follows before EnemySpawner's LateUpdate.
    public sealed class EnemyPrototypeCamera : MonoBehaviour
    {
        public Transform target;

        private void LateUpdate()
        {
            if (target != null)
            {
                transform.position = new Vector3(target.position.x, target.position.y, -10f);
            }
        }
    }
}
