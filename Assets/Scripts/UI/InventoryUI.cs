using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// draws one inventory as a grid with a layer for cells and a layer for items
public class InventoryUI : MonoBehaviour
{
    [SerializeField] private InventoryHolder holder;

    // background cell prefab
    [SerializeField] private SlotUI slotPrefab;

    // item icon prefab, one is created per item
    [SerializeField] private ItemViewUI itemViewPrefab;

    /*
     Grid layouts to automatically arrange column count
    DOCS: https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/script-GridLayoutGroup.html
    */
    [SerializeField] private RectTransform slotContainer;

    // shared by every inventory panel so items can be dragged between them
    [SerializeField] private InventoryDragController dragController;

    private readonly List<SlotUI> slotViews = new List<SlotUI>();
    private readonly List<ItemViewUI> itemViews = new List<ItemViewUI>();

    // cells currently highlighted, so they can be cleared
    private readonly List<SlotUI> highlighted = new List<SlotUI>();

    private GridLayoutGroup grid;

    private RectTransform itemLayer;

    // the inventory this panel shows
    private Inventory inventory;

    // the inventory this panel is currently listening to
    private Inventory subscribedInventory;

    public Inventory Inventory => inventory;

    // distance from one cells top left to the next
    private Vector2 Pitch => grid.cellSize + grid.spacing;

    private void OnEnable()
    {
        // safety check to not throw null references
        if (slotPrefab == null || itemViewPrefab == null || slotContainer == null || dragController == null)
        {
            Debug.LogError("Slot prefab, item view prefab, slot container or drag controller is not assigned", this);
            enabled = false;
            return;
        }

        grid = slotContainer.GetComponent<GridLayoutGroup>();
        if (grid == null)
        {
            Debug.LogError("Slot container needs a Grid Layout Group", this);
            enabled = false;
            return;
        }

        EnsureItemLayer();

        if (inventory == null && holder != null)
            inventory = holder.Inventory;

        Subscribe();
    }

    // MUST ALWAYS UNSUBSCRIBE! otherwise inventory keeps
    // reference to UI after destroyed and keeps calling it
    private void OnDisable()
    {
        // panel closed mid drag, put everything back
        if (dragController != null)
            dragController.CancelDrag();

        ClearHighlight();
        Unsubscribe();
    }

    // point this panel at a different inventory
    public void Bind(Inventory newInventory)
    {
        if (newInventory == inventory)
            return;

        Unsubscribe();
        inventory = newInventory;

        if (isActiveAndEnabled)
            Subscribe();
    }

    private void Subscribe()
    {
        if (inventory == null)
        {
            BuildSlots(0);
            Refresh();
            return;
        }

        // inventories can be different widths, so the grid is told how many columns to use
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.UpperLeft;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = inventory.Width;

        BuildSlots(inventory.Capacity);

        subscribedInventory = inventory;
        subscribedInventory.Changed += Refresh;
        Refresh();
    }

    private void Unsubscribe()
    {
        if (subscribedInventory != null)
        {
            subscribedInventory.Changed -= Refresh;
            subscribedInventory = null;
        }
    }

    // item layer is a child of the slot container, stretched to cover it exactly
    // LayoutElement.ignoreLayout stops the grid layout group treating it as a cell
    private void EnsureItemLayer()
    {
        if (itemLayer != null)
            return;

        var layerObject = new GameObject("ItemLayer", typeof(RectTransform), typeof(LayoutElement));
        layerObject.GetComponent<LayoutElement>().ignoreLayout = true;

        itemLayer = (RectTransform)layerObject.transform;
        itemLayer.SetParent(slotContainer, false);
        itemLayer.anchorMin = Vector2.zero;
        itemLayer.anchorMax = Vector2.one;
        itemLayer.offsetMin = Vector2.zero;
        itemLayer.offsetMax = Vector2.zero;
        itemLayer.pivot = new Vector2(0f, 1f);
    }

    // makes sure there is exactly one cell per grid cell
    // chests can be different sizes, so cells are rebuilt when the size changes
    private void BuildSlots(int count)
    {
        if (slotViews.Count != count)
        {
            ClearHighlight();

            foreach (SlotUI old in slotViews)
            {
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }
            slotViews.Clear();

            for (int i = 0; i < count; i++)
            {
                SlotUI view = Instantiate(slotPrefab, slotContainer);
                view.name = $"Slot {i}";
                view.Init(i);
                slotViews.Add(view);
            }
        }

        // new cells are added after the item layer, move it back on top so items draw over cells
        itemLayer.SetAsLastSibling();
    }

    // when inventory changes, redraw every item
    // item views are pooled so they can be reused, extra ones are hidden
    public void Refresh()
    {
        int count = inventory != null ? inventory.Items.Count : 0;

        while (itemViews.Count < count)
            itemViews.Add(Instantiate(itemViewPrefab, itemLayer));

        for (int i = 0; i < itemViews.Count; i++)
        {
            ItemViewUI view = itemViews[i];

            if (i >= count)
            {
                view.gameObject.SetActive(false);
                continue;
            }

            ItemStack stack = inventory.Items[i];
            view.gameObject.SetActive(true);
            view.name = $"Item {stack.Item.DisplayName}";

            // the controller says which stack is being dragged, so the fade survives a redraw mid drag
            view.Show(this, stack, CellToLocal(stack.Position), FootprintSize(stack.Size), dragController.IsDraggingStack(stack));
        }
    }

    /*
    NOTE TO SELF:
    local is the pixels from the grids top left corner, with y going DOWN like rows do
    */

    // top left corner of a cell
    public Vector2 CellToLocal(Vector2Int cell) =>
        new Vector2(grid.padding.left + cell.x * Pitch.x, grid.padding.top + cell.y * Pitch.y);

    // pixel size of an item covering size cells, including the spacing between them
    public Vector2 FootprintSize(Vector2Int size) =>
        new Vector2(size.x * grid.cellSize.x + (size.x - 1) * grid.spacing.x,
                    size.y * grid.cellSize.y + (size.y - 1) * grid.spacing.y);

    // a distance in grid pixels (y down) as a world space vector, to place the drag ghost
    public Vector3 GridVectorToWorld(Vector2 gridVector) =>
        slotContainer.TransformVector(new Vector3(gridVector.x, -gridVector.y, 0f));

    // screen position (the mouse) to local grid pixels
    /*
    DOCS: https://docs.unity3d.com/Packages/com.unity.ugui@2.0/api/UnityEngine.RectTransformUtility.html
    */
    public bool TryScreenToLocal(Vector2 screenPoint, Camera eventCamera, out Vector2 local)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(slotContainer, screenPoint, eventCamera, out Vector2 point))
        {
            local = default;
            return false;
        }

        // point is measured from the containers pivot, convert it to 'from the top left corner, y down'
        Rect containerRect = slotContainer.rect;
        local = new Vector2(point.x - containerRect.xMin, containerRect.yMax - point.y);
        return true;
    }

    // which cell an items top left would snap to if dropped now
    // grabOffset is where on the item the player grabbed it, so the item lands where it looks like it will
    public bool TryGetDropOrigin(Vector2 screenPoint, Camera eventCamera, Vector2 grabOffset, out Vector2Int origin)
    {
        if (!TryScreenToLocal(screenPoint, eventCamera, out Vector2 local))
        {
            origin = default;
            return false;
        }

        Vector2 itemTopLeft = local - grabOffset - new Vector2(grid.padding.left, grid.padding.top);

        // round to the NEAREST cell, so it snaps to wherever most of the item is
        origin = new Vector2Int(Mathf.RoundToInt(itemTopLeft.x / Pitch.x), Mathf.RoundToInt(itemTopLeft.y / Pitch.y));
        return true;
    }

    // highlight

    // colour the cells an item would cover, cells off the edge of the grid are just skipped
    public void ShowHighlight(Vector2Int origin, Vector2Int size, bool valid)
    {
        ClearHighlight();

        if (inventory == null)
            return;

        for (int x = origin.x; x < origin.x + size.x; x++)
        {
            for (int y = origin.y; y < origin.y + size.y; y++)
            {
                var cell = new Vector2Int(x, y);
                if (!inventory.IsInside(cell))
                    continue;

                SlotUI slot = slotViews[inventory.CellToIndex(cell)];
                slot.SetHighlight(valid);
                highlighted.Add(slot);
            }
        }
    }

    public void ClearHighlight()
    {
        foreach (SlotUI slot in highlighted)
        {
            if (slot != null)
                slot.SetHighlight(null);
        }
        highlighted.Clear();
    }

    // forward drag events to the controller

    public void BeginItemDrag(ItemStack stack, PointerEventData eventData, int amount) => dragController.BeginDrag(this, stack, eventData, amount);

    public void UpdateDrag(PointerEventData eventData) => dragController.UpdateDrag(eventData);

    public void EndDrag(PointerEventData eventData) => dragController.EndDrag(eventData);
}
