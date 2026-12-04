using UnityEngine;

namespace Talos.Enemies
{
    // The frame and fill are saved prefab children. Place the fill pivot on
    // its left edge so scaling it keeps that edge fixed as health decreases.
    public class EnemyHealthBar : MonoBehaviour
    {
        public Transform fill;
        private Vector3 fullScale;
        private bool initialized;

        public void SetHealth(float current, int maximum)
        {
            if (fill == null)
            {
                return;
            }

            if (!initialized)
            {
                fullScale = fill.localScale;
                initialized = true;
            }

            float fraction = Mathf.Clamp01(current / (float)Mathf.Max(1, maximum));
            fill.localScale = new Vector3(fullScale.x * fraction, fullScale.y, fullScale.z);
            gameObject.SetActive(current > 0);
        }
    }
}
