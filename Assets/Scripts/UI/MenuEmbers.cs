using UnityEngine;
using UnityEngine.UI;

/// <summary>Braises qui montent derrière le logo, en écho à l'incendie qu'il représente.</summary>
[RequireComponent(typeof(RectTransform))]
public class MenuEmbers : MonoBehaviour
{
    private const int Count = 36;

    private struct Ember
    {
        public Image Image;
        public Vector2 Position;
        public float Speed;
        public float Age;
        public float Life;
        public float Phase;
    }

    private Ember[] embers;
    private RectTransform area;

    private void Start()
    {
        area = (RectTransform)transform;
        embers = new Ember[Count];
        for (int i = 0; i < Count; i++)
        {
            Image image = UIFactory.CreateImage("Ember", transform, Color.clear);
            image.raycastTarget = false;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
            embers[i].Image = image;
            Respawn(ref embers[i]);
            embers[i].Age = Random.Range(0f, embers[i].Life);
        }
    }

    private void Respawn(ref Ember ember)
    {
        Rect rect = area.rect;
        ember.Position = new Vector2(Random.Range(0f, rect.width), Random.Range(-20f, rect.height * 0.35f));
        ember.Speed = Random.Range(35f, 100f);
        ember.Life = Random.Range(3f, 7f);
        ember.Age = 0f;
        ember.Phase = Random.Range(0f, 10f);
        ember.Image.rectTransform.sizeDelta = Vector2.one * (Random.Range(1, 3) * 4f);
    }

    private void Update()
    {
        if (embers == null) return;
        float delta = Time.unscaledDeltaTime;
        for (int i = 0; i < embers.Length; i++)
        {
            embers[i].Age += delta;
            if (embers[i].Age >= embers[i].Life) Respawn(ref embers[i]);
            embers[i].Position.y += embers[i].Speed * delta;
            embers[i].Position.x += Mathf.Sin(Time.unscaledTime * 1.5f + embers[i].Phase) * 18f * delta;

            float t = embers[i].Age / embers[i].Life;
            Color color = Color.Lerp(PixelUI.Gold, PixelUI.Fire, t);
            color.a = Mathf.Sin(t * Mathf.PI) * 0.8f;
            embers[i].Image.color = color;
            embers[i].Image.rectTransform.anchoredPosition = embers[i].Position;
        }
    }
}
