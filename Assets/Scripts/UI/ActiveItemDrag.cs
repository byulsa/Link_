using UnityEngine;
using UnityEngine.EventSystems;

public sealed class ActiveItemDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private ActiveItemInventoryUI inventory;
    private int index;

    internal void Bind(ActiveItemInventoryUI owner, int itemIndex)
    {
        inventory = owner;
        index = itemIndex;
    }

    public void OnBeginDrag(PointerEventData eventData) => inventory.BeginItemDrag(index, eventData);
    public void OnDrag(PointerEventData eventData) => inventory.MoveItemDrag(eventData);
    public void OnEndDrag(PointerEventData eventData) => inventory.DropItem(index, eventData);
}
