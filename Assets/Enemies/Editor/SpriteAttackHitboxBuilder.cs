using System.Collections.Generic;
using System.IO;
using Talos.Enemies;
using UnityEditor;
using UnityEngine;

// Generates a saved hitbox asset from selected attack-color pixels. Source PNGs
// are read only in the Editor; the game needs neither readable textures nor filenames.
public static class SpriteAttackHitboxBuilder
{
    [MenuItem("Talos/Enemies/Rebuild Selected Attack Hitboxes")]
    public static void BuildSelected()
    {
        SpriteAttackHitboxes data = Selection.activeObject as SpriteAttackHitboxes;
        if (data == null)
        {
            Debug.LogWarning("Select a Sprite Attack Hitboxes asset first.");
            return;
        }

        Build(data);
        AssetDatabase.SaveAssets();
    }

    public static void Build(SpriteAttackHitboxes data)
    {
        List<SpriteAttackHitboxes.Frame> frames = new List<SpriteAttackHitboxes.Frame>();
        HashSet<Sprite> included = new HashSet<Sprite>();
        foreach (AnimationClip clip in data.sourceClips)
        {
            if (clip == null)
            {
                continue;
            }

            foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            {
                if (binding.type != typeof(SpriteRenderer) || binding.propertyName != "m_Sprite")
                {
                    continue;
                }

                ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                for (int index = 0; index < keys.Length; index++)
                {
                    Sprite sprite = keys[index].value as Sprite;
                    if (sprite != null && included.Add(sprite))
                    {
                        frames.Add(new SpriteAttackHitboxes.Frame
                        {
                            sprite = sprite,
                            frameNumber = index + 1,
                            rectangles = ReadRectangles(sprite, data.hitColor)
                        });
                    }
                }
            }
        }

        data.frames = frames.ToArray();
        EditorUtility.SetDirty(data);
    }

    private static Rect[] ReadRectangles(Sprite sprite, Color32 color)
    {
        Texture2D image = new Texture2D(2, 2);
        try
        {
            image.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite.texture)));
            Color32[] pixels = image.GetPixels32();
            Rect region = sprite.rect;
            List<Rect> strips = new List<Rect>();
            Dictionary<Vector2Int, int> previousRow = new Dictionary<Vector2Int, int>();
            for (int y = 0; y < (int)region.height; y++)
            {
                Dictionary<Vector2Int, int> thisRow = new Dictionary<Vector2Int, int>();
                int x = 0;
                while (x < (int)region.width)
                {
                    int start = x;
                    while (x < (int)region.width && Matches(pixels[((int)region.y + y) * image.width + (int)region.x + x], color))
                    {
                        x++;
                    }

                    if (x == start)
                    {
                        x++;
                        continue;
                    }

                    Vector2Int run = new Vector2Int(start, x - start);
                    // Merge identical strips in adjacent rows into one rectangle.
                    if (previousRow.TryGetValue(run, out int existing))
                    {
                        Rect rectangle = strips[existing];
                        rectangle.height += 1f;
                        strips[existing] = rectangle;
                        thisRow[run] = existing;
                    }
                    else
                    {
                        thisRow[run] = strips.Count;
                        strips.Add(new Rect(start - sprite.pivot.x, y - sprite.pivot.y, x - start, 1f));
                    }
                }

                previousRow = thisRow;
            }

            return strips.ToArray();
        }
        finally
        {
            Object.DestroyImmediate(image);
        }
    }

    private static bool Matches(Color32 pixel, Color32 color)
    {
        return pixel.a > 0 && pixel.r == color.r && pixel.g == color.g && pixel.b == color.b;
    }
}
