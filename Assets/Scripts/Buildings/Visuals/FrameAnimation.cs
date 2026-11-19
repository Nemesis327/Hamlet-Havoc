using System;
using UnityEngine;

/// <summary>Suite d'images jouée à une cadence fixe (animation image par image).</summary>
[Serializable]
public class FrameAnimation
{
    public Sprite[] frames = new Sprite[0];
    [Min(0.1f)] public float framesPerSecond = 8f;
    public bool loop = true;

    public bool IsValid => frames != null && frames.Length > 0;
    public float Duration => IsValid ? frames.Length / framesPerSecond : 0f;

    /// <summary>Image à afficher après <paramref name="time"/> secondes de lecture.</summary>
    public Sprite GetFrame(float time)
    {
        if (!IsValid) return null;
        return frames[GetFrameIndex(time, frames.Length, framesPerSecond, loop)];
    }

    public static int GetFrameIndex(float time, int frameCount, float fps, bool loop)
    {
        if (frameCount <= 0) return 0;
        int index = Mathf.FloorToInt(Mathf.Max(0f, time) * fps);
        return loop ? index % frameCount : Mathf.Min(index, frameCount - 1);
    }
}
