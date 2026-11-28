using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// owns the drag state for EVERY inventory panel
public class InventoryDragController : MonoBehaviour
{
    // icon that follows the cursor while dragging, resized to the dragged item
    [SerializeField] private Image dragGhost;

    // items released over the game world spawn in front of this player
    [SerializeField] private InventoryHolder playerHolder;

    private RectTransform canvasRect;

    // where the drag started, null when nothing is being dragged
    private InventoryUI sourceView;
    private Inventory sourceInventory;
    private ItemStack sourceStack;

    // where on the item it was grabbed, in pixels from the items top left (y down)
    private Vector2 grabOffset;

    // panel currently showing a highlight
    private InventoryUI highlightedView;

    public bool IsDragging => sourceStack != null;

    public bool IsDraggingStack(ItemStack stack) => IsDragging && sourceStack == stack;

    private void Awake()
    {
        if (dragGhost == null)
        {
            Debug.LogError("Drag ghost is not assigned", this);
            enabled = false;
            return;
        }

        // true includes inactive objects, the ghost may start switched off
        Canvas canvas = dragGhost.GetComponentInParent<Canvas>(true);
        if (canvas == null)
        {
            Debug.LogError("Drag ghost is not under a Canvas", this);
            enabled = false;
            return;
        }

        canvasRect = (RectTransform)canvas.rootCanvas.transform;

        dragGhost.raycastTarget = false;
        dragGhost.gameObject.SetActive(false);
    }

    public void BeginDrag(InventoryUI view, ItemStack stack, PointerEventData eventData)
    {
        if (!enabled || view == null || view.Inventory == null || !view.Inventory.Contains(stack))
            return;

        // clear any old drag, just in case
        CancelDrag();

        // where on the item was it grabbed
        if (!view.TryScreenToLocal(eventData.position, eventData.pressEventCamera, out Vector2 pointer))
            return;

        grabOffset = pointer - view.CellToLocal(stack.Position);

        // remember where the drag starts from
        // inventory is stored too, in case the view gets bound to something else mid drag
        sourceView = view;
        sourceInventory = view.Inventory;
        sourceStack = stack;

        // ghost is the same size as the item, with its pivot at the grab point
        // so the item stays under the cursor exactly where it was picked up
        Vector2 size = view.FootprintSize(stack.Size);
        dragGhost.sprite = stack.Item.Icon;
        dragGhost.rectTransform.sizeDelta = size;
        dragGhost.rectTransform.pivot = new Vector2(
            Mathf.Clamp01(grabOffset.x / size.x),
            1f - Mathf.Clamp01(grabOffset.y / size.y));

        dragGhost.gameObject.SetActive(true);

        // draw on top of everything else in its parent
        dragGhost.transform.SetAsLastSibling();

        // redraw so the item fades in its original spot
        sourceView.Refresh();

        // snap to cursor instantly (fixes ghost suddenly teleporting to cursor)
        MoveGhost(eventData);
        UpdateHighlight(eventData);
    }

    public void UpdateDrag(PointerEventData eventData)
    {
        if (!IsDragging)
            return;

        MoveGhost(eventData);
        UpdateHighlight(eventData);
    }

    // drag finished, decide where the item goes
    public void EndDrag(PointerEventData eventData)
    {
        if (!IsDragging)
            return;

        Inventory from = sourceInventory;
        ItemStack stack = sourceStack;
        Vector2 offset = grabOffset;

        InventoryUI targetView = FindViewUnderPointer(eventData);

        // over some other UI (not a panel), cancel
        bool releasedOverUI = eventData.pointerCurrentRaycast.gameObject != null;

        CancelDrag();

        // released over an inventory panel, try to place it
        // Move refuses anything invalid (off the grid, two items in the way) so the item just stays put
        if (targetView != null && targetView.Inventory != null)
        {
            if (targetView.TryGetDropOrigin(eventData.position, eventData.pressEventCamera, offset, out Vector2Int origin))
                Inventory.Move(from, stack, targetView.Inventory, origin);
            return;
        }

        if (releasedOverUI)
            return;

        // released over the game world
        if (playerHolder != null)
            playerHolder.DropStack(from, stack);
        else
            Debug.LogWarning("No player holder assigned, cannot drop items into the world", this);
    }

    // put everything back, also used when a panel closes mid drag
    public void CancelDrag()
    {
        if (!IsDragging)
            return;

        InventoryUI view = sourceView;

        sourceView = null;
        sourceInventory = null;
        sourceStack = null;

        if (dragGhost != null)
            dragGhost.gameObject.SetActive(false);

        ClearHighlight();

        // redraw so the item is no longer faded
        if (view != null)
            view.Refresh();
    }

    // colour the cells the item would land on, green if Move would accept it, red if not
    private void UpdateHighlight(PointerEventData eventData)
    {
        InventoryUI view = FindViewUnderPointer(eventData);

        if (view != highlightedView)
            ClearHighlight();

        if (view == null || view.Inventory == null)
            return;

        if (!view.TryGetDropOrigin(eventData.position, eventData.pressEventCamera, grabOffset, out Vector2Int origin))
            return;

        bool valid = Inventory.CanMove(sourceInventory, sourceStack, view.Inventory, origin);
        view.ShowHighlight(origin, sourceStack.Size, valid);
        highlightedView = view;
    }

    private void ClearHighlight()
    {
        if (highlightedView != null)
            highlightedView.ClearHighlight();

        highlightedView = null;
    }

    // the inventory panel under the mouse, null if the mouse is not over one
    private static InventoryUI FindViewUnderPointer(PointerEventData eventData)
    {
        GameObject hit = eventData.pointerCurrentRaycast.gameObject;
        return hit != null ? hit.GetComponentInParent<InventoryUI>() : null;
    }

    // works for both render modes, screen space overlay and camera
    /*
    DOCS: https://docs.unity3d.com/Packages/com.unity.ugui@2.0/api/UnityEngine.RectTransformUtility.html
    */
    private void MoveGhost(PointerEventData eventData)
    {
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(
                canvasRect, eventData.position, eventData.pressEventCamera, out Vector3 worldPoint))
        {
            dragGhost.rectTransform.position = worldPoint;
        }
    }
}
