using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// owns the drag state for EVERY inventory panel
public class InventoryDragController : MonoBehaviour
{
    // icon that follows the cursor while dragging, resized to the dragged item
    [SerializeField] private Image dragGhost;

    // items released over the game world spawn in front of this player
    [SerializeField] private InventoryHolder playerHolder;

    // rotate while dragging turns 90 degrees
    [SerializeField] private PlayerInput playerInput;

    [SerializeField] private string rotateActionName = "RotateItem";

    private RectTransform canvasRect;
    private InputAction rotateAction;

    // where the drag started, null when nothing is being dragged
    private InventoryUI sourceView;
    private Inventory sourceInventory;
    private ItemStack sourceStack;

    // where on the item it was grabbed, in pixels from the items top left (y down)
    // measured on the item the way round it is currently being dragged
    private Vector2 grabOffset;

    // which way round the dragged item will land
    private bool dragRotated;

    // latest pointer data, so pressing rotate can update the ghost without the mouse moving
    private PointerEventData lastEventData;

    // panel currently showing a highlight
    private InventoryUI highlightedView;

    public bool IsDragging => sourceStack != null;

    public bool IsDraggingStack(ItemStack stack) => IsDragging && sourceStack == stack;

    // size in cells of the dragged item, the way round it is now
    private Vector2Int DraggedSize => ItemStack.SizeFor(sourceStack.Item, dragRotated);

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

    // Start instead of Awake so PlayerInput has finished setting up its actions first
    private void Start()
    {
        if (playerInput == null)
        {
            Debug.LogWarning("No PlayerInput assigned, items cannot be rotated", this);
            return;
        }

        // look the action up on PlayerInput copy of the asset (same as InventoryToggle)
        rotateAction = playerInput.actions.FindAction(rotateActionName);
        if (rotateAction == null)
        {
            Debug.LogWarning($"No '{rotateActionName}' action found, add it to the Player map in StarterAssets.inputactions", this);
            return;
        }

        rotateAction.performed += OnRotatePerformed;
    }

    private void OnDestroy()
    {
        if (rotateAction != null)
            rotateAction.performed -= OnRotatePerformed;
    }

    private void OnRotatePerformed(InputAction.CallbackContext context) => RotateDraggedItem();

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
        dragRotated = stack.Rotated;
        lastEventData = eventData;

        // ghost is the same size and rotation as the item
        dragGhost.sprite = stack.Item.Icon;
        ApplyGhostShape();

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

        lastEventData = eventData;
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
        bool rotated = dragRotated;

        InventoryUI targetView = FindViewUnderPointer(eventData);

        // over some other UI (not a panel), cancel
        bool releasedOverUI = eventData.pointerCurrentRaycast.gameObject != null;

        CancelDrag();

        // released over an inventory panel, try to place it the way round it was dragged
        // Move refuses anything invalid (off the grid, two items in the way) so the item just stays put
        if (targetView != null && targetView.Inventory != null)
        {
            if (targetView.TryGetDropOrigin(eventData.position, eventData.pressEventCamera, offset, out Vector2Int origin))
                Inventory.Move(from, stack, targetView.Inventory, origin, rotated);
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
        dragRotated = false;
        lastEventData = null;

        if (dragGhost != null)
            dragGhost.gameObject.SetActive(false);

        ClearHighlight();

        // redraw so the item is no longer faded
        if (view != null)
            view.Refresh();
    }

    // turn the dragged item 90 degrees
    // the grab point turns with it, so the item spins around the cursor instead of jumping
    private void RotateDraggedItem()
    {
        if (!IsDragging || sourceView == null || !sourceStack.Item.CanRotate)
            return;

        // footprint in pixels the way round it is BEFORE turning
        Vector2 footprint = sourceView.FootprintSize(DraggedSize);

        // y goes down, so turning clockwise will move a point (x, y) to (height - y, x)
        // and turning back anticlockwise moves it to (y, width - x)
        grabOffset = dragRotated
            ? new Vector2(grabOffset.y, footprint.x - grabOffset.x)
            : new Vector2(footprint.y - grabOffset.y, grabOffset.x);

        dragRotated = !dragRotated;
        ApplyGhostShape();

        if (lastEventData != null)
        {
            MoveGhost(lastEventData);
            UpdateHighlight(lastEventData);
        }
    }

    // pivot is the centre so it turns in place
    private void ApplyGhostShape()
    {
        Vector2 footprint = sourceView.FootprintSize(DraggedSize);
        RectTransform ghost = dragGhost.rectTransform;

        ghost.pivot = new Vector2(0.5f, 0.5f);
        ghost.sizeDelta = dragRotated ? new Vector2(footprint.y, footprint.x) : footprint;
        ghost.localRotation = Quaternion.Euler(0f, 0f, dragRotated ? -90f : 0f);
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

        bool valid = Inventory.CanMove(sourceInventory, sourceStack, view.Inventory, origin, dragRotated);
        view.ShowHighlight(origin, DraggedSize, valid);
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
        if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(
                canvasRect, eventData.position, eventData.pressEventCamera, out Vector3 worldPoint))
            return;

        // the ghost pivot is its centre, so move it from the cursor to where the centre should be
        Vector2 footprint = sourceView.FootprintSize(DraggedSize);
        Vector2 cursorToCentre = footprint * 0.5f - grabOffset;
        dragGhost.rectTransform.position = worldPoint + sourceView.GridVectorToWorld(cursorToCentre);
    }
}
