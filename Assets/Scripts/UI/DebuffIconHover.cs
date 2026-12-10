using UnityEngine;
using UnityEngine.EventSystems;

public sealed class DebuffIconHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private string title;
    private string description;
    private bool hovered;

    public void Initialize(string title, string description)
    {
        this.title = title;
        this.description = description;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        CodeBlockTooltip.ShowDebuff(title, description, CodeBlockTooltip.GetHoverBounds(transform, eventData));
    }


    public void OnPointerExit(PointerEventData eventData) => HideTooltip();

    private void OnDisable() => HideTooltip();

    private void HideTooltip()
    {
        if (!hovered)
            return;

        hovered = false;
        CodeBlockTooltip.Hide();
    }
}
