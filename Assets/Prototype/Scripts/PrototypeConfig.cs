using UnityEngine;
using Talos.Enemies;

namespace Talos.Prototype
{
    // This is a ScriptableObject: a saved data asset, not a component in the scene.
    // Select Assets/Prototype/Data/PrototypeConfig.asset to edit these references.
    // Game Manager reads it, and the player/HUD use it for their artwork.
    public sealed class PrototypeConfig : ScriptableObject
    {
        [Header("Player animation frames, in playback order")]
        public Sprite[] idle;
        public Sprite[] run;
        public Sprite[] dash;
        public Sprite[] death;

        [Header("Weapons: normal sprite and firing sprite")]
        public Sprite gun;
        public Sprite gunFlash;
        public Sprite shotgun;
        public Sprite shotgunFlash;
        public Sprite bullet;

        [Header("Enemy prefabs")]
        public EnemyAgent melee;
        public EnemyAgent ranged;
        public EnemyAgent flamer;
        public EnemyAgent miniDrone;
        public EnemyAgent specialWalker;
        public Material spriteMaterial;

        [Header("UI pack artwork")]
        public Texture2D panel;
        public Texture2D healthFrame;
        public Texture2D healthFill;
        public Texture2D slot;
        public Texture2D selectedSlot;
        public Font font;

        [Header("Legacy round duration (not used to end survival rounds)")]
        public float roundSeconds = 120f;
    }
}
