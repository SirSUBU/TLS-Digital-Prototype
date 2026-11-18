using UnityEngine;
using Talos.Enemies;

namespace Talos.Prototype
{
    // Serialized references make the scene portable: no Downloads paths, asset
    // searches, or editor-only loading are needed when a teammate presses Play.
    public sealed class PrototypeConfig : ScriptableObject
    {
        public Sprite[] idle, run, dash, death;
        public Sprite gun, gunFlash, shotgun, shotgunFlash, bullet;
        public EnemyAgent melee, ranged;
        public Material spriteMaterial;
        public Texture2D panel, healthFrame, healthFill, slot, selectedSlot;
        public Font font;
        public float roundSeconds = 120f;
    }
}
