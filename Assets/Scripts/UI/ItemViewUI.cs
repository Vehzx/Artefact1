using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// draws ONE item in the grid, sized to cover every cell the item takes up
/*
DOCS: https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/SupportedEvents.html
*/
public class ItemViewUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private Image icon;
    [SerializeField] private TextMeshProUGUI quantityText;

    // icon fade amount while this item is being dragged
    [SerializeField, Range(0f, 1f)] private float dragSourceAlpha = 0.35f;

    private InventoryUI owner;
    private ItemStack stack;
    private RectTransform rect;

    public ItemStack Stack => stack;

    private void Awake()
    {
        // positioned from the top left corner of the grid
        // pivot is the centre so a rotated item turns in place
        rect = (RectTransform)transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);

        // stretch the icon to fill every cell the item covers, the same as the drag ghost
        if (icon != null)
            icon.preserveAspect = false;
    }

    // topLeft is in pixels from the grids top left corner, y going DOWN
    public void Show(InventoryUI owner, ItemStack stack, Vector2 topLeft, Vector2 size, bool isDragSource)
    {
        this.owner = owner;
        this.stack = stack;

        // place the centre in the middle of the footprint, ui y goes UP so flip it
        rect.anchoredPosition = new Vector2(topLeft.x + size.x * 0.5f, -(topLeft.y + size.y * 0.5f));

        // a rotated item is turned 90 degrees clockwise
        rect.sizeDelta = stack.Rotated ? new Vector2(size.y, size.x) : size;
        rect.localRotation = Quaternion.Euler(0f, 0f, stack.Rotated ? -90f : 0f);

        icon.sprite = stack.Item.Icon;

        // only show a number for stacks above one
        if (quantityText != null)
            quantityText.text = stack.Quantity > 1 ? stack.Quantity.ToString() : string.Empty;

        SetDragSource(isDragSource);
    }

    // fade icon while being dragged
    public void SetDragSource(bool isSource)
    {
        Color colour = icon.color;
        colour.a = isSource ? dragSourceAlpha : 1f;
        icon.color = colour;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        bool leftDrag = eventData.button == PointerEventData.InputButton.Left;
        bool rightDrag = eventData.button == PointerEventData.InputButton.Right;

        // left or right click only, clearing pointerDrag stops the other drag functions firing
        if (owner == null || stack == null || (!leftDrag && !rightDrag))
        {
            eventData.pointerDrag = null;
            return;
        }

        int amount = stack.Quantity;
        if (rightDrag)
            amount = (stack.Quantity + 1) / 2;
        else if (Keyboard.current != null && Keyboard.current.shiftKey.isPressed)
            amount = 1;

        owner.BeginItemDrag(stack, eventData, amount);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (owner != null)
            owner.UpdateDrag(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (owner != null)
            owner.EndDrag(eventData);
    }
}
