using System;
using System.Collections.Generic;
using UnityEngine;

namespace Talos.Enemies
{
    // Saved collision rectangles for each sprite. Coordinates are in pixels
    // relative to the sprite pivot, so the same data works when mirrored/scaled.
    [CreateAssetMenu(menuName = "Talos/Sprite Attack Hitboxes", fileName = "Attack Hitboxes")]
    public class SpriteAttackHitboxes : ScriptableObject
    {
        [Serializable]
        public class Frame
        {
            public Sprite sprite;
            public int frameNumber;
            public Rect[] rectangles;
        }

        [Header("Source artwork for the optional Editor generator")]
        public AnimationClip[] sourceClips;
        public Color32 hitColor = new Color32(252, 198, 76, 255);
        public Frame[] frames;
        private Dictionary<Sprite, Frame> lookup;

        public Frame FindFrame(Sprite sprite)
        {
            if (sprite == null)
            {
                return null;
            }

            if (lookup == null)
            {
                lookup = new Dictionary<Sprite, Frame>();
                if (frames != null)
                {
                    foreach (Frame frame in frames)
                    {
                        if (frame != null && frame.sprite != null)
                        {
                            lookup[frame.sprite] = frame;
                        }
                    }
                }
            }

            lookup.TryGetValue(sprite, out Frame result);
            return result;
        }

        private void OnEnable()
        {
            lookup = null;
        }

        private void OnValidate()
        {
            lookup = null;
        }
    }
}
