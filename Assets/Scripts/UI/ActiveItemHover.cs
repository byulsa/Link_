using UnityEngine;
using UnityEngine.EventSystems;

public sealed class ActiveItemHover : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
{
    public ActiveItemDefinition Item { get; set; }
    private ActiveItemInventory inventory;
    private ActiveItemDefinition shownItem;

    public void Bind(ActiveItemInventory owner) => inventory = owner;

    public void OnPointerEnter(PointerEventData eventData) => OnPointerMove(eventData);

    public void OnPointerMove(PointerEventData eventData)
    {
        if (Item == null || eventData.dragging)
        {
            Hide();
            return;
        }

        if (shownItem != Item)
        {
            float cooldown = inventory.GetStat(Item, BlockType.CD);
            CodeBlockTooltip.Show(Item, CodeBlockTooltip.GetHoverBounds(transform, eventData), cooldown);
            shownItem = Item;
        }
    }

    public void OnPointerExit(PointerEventData eventData) => Hide();
    private void OnDisable() => Hide();

    public void Hide()
    {
        if (shownItem == null) return;
        CodeBlockTooltip.Hide();
        shownItem = null;
    }
}
