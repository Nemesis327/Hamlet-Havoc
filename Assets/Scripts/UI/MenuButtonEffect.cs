using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Un bouton du menu grossit légèrement quand la souris le survole.</summary>
public class MenuButtonEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const float HoverScale = 1.05f;
    private const float Speed = 12f;

    private bool hovered;

    public void OnPointerEnter(PointerEventData eventData) => hovered = true;
    public void OnPointerExit(PointerEventData eventData) => hovered = false;

    private void OnDisable()
    {
        hovered = false;
        transform.localScale = Vector3.one;
    }

    private void Update()
    {
        Vector3 goal = Vector3.one * (hovered ? HoverScale : 1f);
        transform.localScale = Vector3.Lerp(transform.localScale, goal, Time.unscaledDeltaTime * Speed);
    }
}
