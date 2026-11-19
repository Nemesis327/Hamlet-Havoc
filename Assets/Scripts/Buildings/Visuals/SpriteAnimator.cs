using System;
using UnityEngine;

/// <summary>
/// Joue des <see cref="FrameAnimation"/> sur un SpriteRenderer : une animation de fond
/// en boucle, et des animations ponctuelles (tir, coup, mort) qui reprennent ensuite le fond.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteAnimator : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    private FrameAnimation background;
    private FrameAnimation oneShot;
    private Action onOneShotDone;
    private float time;
    private float timeOffset;

    public SpriteRenderer Renderer => spriteRenderer != null ? spriteRenderer : spriteRenderer = GetComponent<SpriteRenderer>();
    public bool IsPlayingOneShot => oneShot != null;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        // Décale les animations en boucle pour que deux bâtiments identiques ne soient pas synchronisés.
        timeOffset = UnityEngine.Random.value * 10f;
    }

    /// <summary>Animation en boucle affichée quand rien d'autre n'est joué.</summary>
    public void SetBackground(FrameAnimation animation)
    {
        if (background == animation) return;
        background = animation;
        if (oneShot == null) time = timeOffset;
        Refresh();
    }

    /// <summary>Joue une animation une fois, puis revient à l'animation de fond.</summary>
    public void PlayOnce(FrameAnimation animation, Action onDone = null)
    {
        if (animation == null || !animation.IsValid)
        {
            onDone?.Invoke();
            return;
        }
        oneShot = animation;
        onOneShotDone = onDone;
        time = 0f;
        Refresh();
    }

    public void StopOneShot()
    {
        oneShot = null;
        onOneShotDone = null;
        time = timeOffset;
    }

    private void Update()
    {
        time += Time.deltaTime;
        if (oneShot != null && !oneShot.loop && time >= oneShot.Duration)
        {
            Action done = onOneShotDone;
            oneShot = null;
            onOneShotDone = null;
            time = timeOffset;
            done?.Invoke();
        }
        Refresh();
    }

    private void Refresh()
    {
        FrameAnimation current = oneShot ?? background;
        if (current == null || !current.IsValid) return;
        Sprite frame = current.GetFrame(time);
        if (frame != null && Renderer.sprite != frame) Renderer.sprite = frame;
    }
}
