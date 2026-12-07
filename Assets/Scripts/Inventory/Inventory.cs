using System;
using System.Collections.Generic;
using UnityEngine;

public class Inventory
{
    private readonly int width;
    private readonly int height;
    private readonly ItemStack[,] cells;
    private readonly List<ItemStack> items = new List<ItemStack>();

    // instead of checking inventory every frame, UI listens to this
    public event Action Changed;

    public int Width => width;
    public int Height => height;

    // total number of cells
    public int Capacity => width * height;

    // every stack in the inventory, once each
    public IReadOnlyList<ItemStack> Items => items;

    public Inventory(int width, int height)
    {
        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Inventory width minimum must be 1");
        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height), "Inventory height minimum must be 1");

        this.width = width;
        this.height = height;
        cells = new ItemStack[width, height];
    }

    // cells and indexes

    public Vector2Int IndexToCell(int index) => new Vector2Int(index % width, index / width);

    public int CellToIndex(Vector2Int cell) => cell.y * width + cell.x;

    public bool IsInside(Vector2Int cell) => cell.x >= 0 && cell.y >= 0 && cell.x < width && cell.y < height;

    // return the stack covering a cell, null if empty
    public ItemStack GetAt(Vector2Int cell)
    {
        if (!IsInside(cell))
            throw new ArgumentOutOfRangeException(nameof(cell));

        return cells[cell.x, cell.y];
    }

    // a 1x2 item is returned for BOTH cells it covers
    public ItemStack GetSlot(int index)
    {
        if (index < 0 || index >= Capacity)
            throw new ArgumentOutOfRangeException(nameof(index));

        return GetAt(IndexToCell(index));
    }

    // true if the item fits with its top left cell at origin
    // ignore lets a stack that is being moved not block itself
    // rotated checks the item width and height swapped
    public bool CanPlace(ItemDefinition item, Vector2Int origin, ItemStack ignore = null, bool rotated = false)
    {
        if (item == null)
            return false;

        Vector2Int size = ItemStack.SizeFor(item, rotated);
        if (!FitsInBounds(size, origin))
            return false;

        for (int x = origin.x; x < origin.x + size.x; x++)
        {
            for (int y = origin.y; y < origin.y + size.y; y++)
            {
                ItemStack occupant = cells[x, y];
                if (occupant != null && occupant != ignore)
                    return false;
            }
        }

        return true;
    }

    // first space the item fits, scanning each column top to bottom then moving right
    // if it does not fit upright anywhere, scan again with the item rotated
    public bool TryFindSpace(ItemDefinition item, out Vector2Int origin, out bool rotated)
    {
        rotated = false;
        if (ScanForSpace(item, false, out origin))
            return true;

        rotated = item.CanRotate;
        return rotated && ScanForSpace(item, true, out origin);
    }

    private bool ScanForSpace(ItemDefinition item, bool rotated, out Vector2Int origin)
    {
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                var candidate = new Vector2Int(x, y);
                if (CanPlace(item, candidate, null, rotated))
                {
                    origin = candidate;
                    return true;
                }
            }
        }

        origin = default;
        return false;
    }

    // adding and removing

    // add items, top up existing stacks then place new stacks wherever they fit
    // return how many cannot be added
    public int Add(ItemDefinition item, int amount)
    {
        if (item == null)
            throw new ArgumentNullException(nameof(item));
        if (amount <= 0)
            return 0;

        int remaining = amount;

        // first pass, fill stacks that are not full (multi cell items have max stack 1, so are always full)
        foreach (ItemStack stack in items)
        {
            if (remaining <= 0)
                break;

            if (stack.Item == item && !stack.IsFull)
            {
                int toAdd = Math.Min(remaining, stack.SpaceRemaining);
                stack.Quantity += toAdd;
                remaining -= toAdd;
            }
        }

        // second pass, create new stacks in the first space each one fits
        while (remaining > 0 && TryFindSpace(item, out Vector2Int origin, out bool rotated))
        {
            int toAdd = Math.Min(remaining, item.MaxStack);
            Occupy(new ItemStack(item, toAdd, rotated), origin);
            remaining -= toAdd;
        }

        if (remaining != amount)
            Changed?.Invoke();

        return remaining;
    }

    // remove up to an amount from whatever covers the cell at index, return amount removed
    public int RemoveFromSlot(int index, int amount) => Remove(GetSlot(index), amount);

    // remove up to an amount from a stack, return amount removed
    public int Remove(ItemStack stack, int amount)
    {
        if (stack == null || amount <= 0 || !Holds(stack))
            return 0;

        int removed = Math.Min(amount, stack.Quantity);
        stack.Quantity -= removed;

        // stack is empty, free up every cell it covered
        if (stack.Quantity == 0)
            Vacate(stack);

        Changed?.Invoke();
        return removed;
    }

    // moving

    // rearrange items inside this inventory
    public bool MoveOrSwap(int from, int to) => Move(this, from, this, to);

    // index version used by the current UI
    // from = any cell the item covers, to = where the items top left cell should go
    public static bool Move(Inventory fromInventory, int from, Inventory toInventory, int to)
    {
        if (fromInventory == null)
            throw new ArgumentNullException(nameof(fromInventory));
        if (toInventory == null)
            throw new ArgumentNullException(nameof(toInventory));
        if (to < 0 || to >= toInventory.Capacity)
            throw new ArgumentOutOfRangeException(nameof(to));

        return Move(fromInventory, fromInventory.GetSlot(from), toInventory, toInventory.IndexToCell(to));
    }

    // moves a stack so its top left cell is at targetOrigin, keeping its current rotation
    public static bool Move(Inventory fromInventory, ItemStack stack, Inventory toInventory, Vector2Int targetOrigin) =>
        Move(fromInventory, stack, toInventory, targetOrigin, stack != null && stack.Rotated);

    // moves a stack so its top left cell is at targetOrigin, turned to the given rotation
    public static bool Move(Inventory fromInventory, ItemStack stack, Inventory toInventory, Vector2Int targetOrigin, bool rotated)
    {
        if (fromInventory == null)
            throw new ArgumentNullException(nameof(fromInventory));
        if (toInventory == null)
            throw new ArgumentNullException(nameof(toInventory));

        // since world isnt frozen while inventory open, the stack
        // could have been emptied or removed mid drag, just ignore it
        if (stack == null || !fromInventory.Holds(stack))
            return false;

        // square items look the same both ways, so they never rotate
        if (!stack.Item.CanRotate)
            rotated = false;

        bool sameInventory = fromInventory == toInventory;

        // dropped back where it already is, the same way round
        if (sameInventory && targetOrigin == stack.Position && rotated == stack.Rotated)
            return false;

        // size the item will have once it lands
        Vector2Int newSize = ItemStack.SizeFor(stack.Item, rotated);

        // item would hang off the edge of the grid
        if (!toInventory.FitsInBounds(newSize, targetOrigin))
            return false;

        // what is in the way at the target, ignoring the dragged stack itself
        ItemStack other = toInventory.FindSingleOverlap(newSize, targetOrigin, stack, out bool blocked);

        // more than one item in the way, cannot swap with two things at once
        if (blocked)
            return false;

        // target area is empty, move the stack there
        if (other == null)
        {
            // vacate BEFORE changing rotation, so the cells it covered the old way round are freed
            fromInventory.Vacate(stack);
            stack.Rotated = rotated;
            toInventory.Occupy(stack, targetOrigin);
        }

        // same stackable item, merge until max stack, leave remainder where it was
        else if (other.Item == stack.Item && !other.IsFull)
        {
            int moved = Math.Min(stack.Quantity, other.SpaceRemaining);
            other.Quantity += moved;
            stack.Quantity -= moved;

            if (stack.Quantity == 0)
                fromInventory.Vacate(stack);
        }

        // a different item or a full stack of the same one, try to swap them
        else if (!TrySwap(fromInventory, stack, toInventory, other, targetOrigin, rotated))
        {
            return false;
        }

        // both inventories changed, so both UIs need to redraw
        fromInventory.Changed?.Invoke();
        if (!sameInventory)
            toInventory.Changed?.Invoke();

        return true;
    }

    // dragged stack goes to targetOrigin (turned to rotated), the other stack goes where the dragged one came from
    // if either does not fit, both are put back as they were
    private static bool TrySwap(Inventory fromInventory, ItemStack stack, Inventory toInventory, ItemStack other, Vector2Int targetOrigin, bool rotated)
    {
        Vector2Int stackOldOrigin = stack.Position;
        Vector2Int otherOldOrigin = other.Position;
        bool stackOldRotated = stack.Rotated;

        // lift both out of the grid so they do not block each other
        fromInventory.Vacate(stack);
        toInventory.Vacate(other);

        if (toInventory.CanPlace(stack.Item, targetOrigin, null, rotated))
        {
            stack.Rotated = rotated;
            toInventory.Occupy(stack, targetOrigin);

            // the other stack keeps its own rotation
            if (fromInventory.CanPlace(other.Item, stackOldOrigin, null, other.Rotated))
            {
                fromInventory.Occupy(other, stackOldOrigin);
                return true;
            }

            // other item does not fit in the gap, undo the first placement
            toInventory.Vacate(stack);
        }

        // put both back where they started, the same way round
        stack.Rotated = stackOldRotated;
        fromInventory.Occupy(stack, stackOldOrigin);
        toInventory.Occupy(other, otherOldOrigin);
        return false;
    }

    // same rules as Move but changes nothing, used by the UI to colour the drop preview
    public static bool CanMove(Inventory fromInventory, ItemStack stack, Inventory toInventory, Vector2Int targetOrigin, bool rotated)
    {
        if (fromInventory == null || toInventory == null || stack == null || !fromInventory.Holds(stack))
            return false;

        // square items never rotate, same as Move
        if (!stack.Item.CanRotate)
            rotated = false;

        bool sameInventory = fromInventory == toInventory;

        // dropping back where it already is, the same way round
        if (sameInventory && targetOrigin == stack.Position && rotated == stack.Rotated)
            return true;

        Vector2Int newSize = ItemStack.SizeFor(stack.Item, rotated);

        if (!toInventory.FitsInBounds(newSize, targetOrigin))
            return false;

        ItemStack other = toInventory.FindSingleOverlap(newSize, targetOrigin, stack, out bool blocked);

        if (blocked)
            return false;

        // empty, or a stack it can merge into
        if (other == null || (other.Item == stack.Item && !other.IsFull))
            return true;

        // the other stack must fit where the dragged one came from, with both lifted out
        // in the same inventory the dragged stacks new spot also blocks it
        RectInt? draggedNewArea = sameInventory ? new RectInt(targetOrigin, newSize) : (RectInt?)null;
        return fromInventory.CanPlaceForSwap(other, stack.Position, stack, draggedNewArea);
    }

    // takes part of a stack and puts it at targetOrigin, for splitting stacks
    public static bool Split(Inventory fromInventory, ItemStack stack, Inventory toInventory, Vector2Int targetOrigin, int amount)
    {
        if (fromInventory == null)
            throw new ArgumentNullException(nameof(fromInventory));
        if (toInventory == null)
            throw new ArgumentNullException(nameof(toInventory));

        // stack could have been emptied or removed mid drag
        if (stack == null || !fromInventory.Holds(stack))
            return false;

        // never take more than the stack has (in case its changed mid drag)
        amount = Math.Min(amount, stack.Quantity);
        if (amount <= 0)
            return false;

        if (amount == stack.Quantity)
            return Move(fromInventory, stack, toInventory, targetOrigin);

        if (!toInventory.FitsInBounds(stack.Size, targetOrigin))
            return false;

        // the original stack is NOT ignored, dropping a split back onto itself does nothing
        ItemStack other = toInventory.FindSingleOverlap(stack.Size, targetOrigin, null, out bool blocked);

        if (blocked || other == stack)
            return false;

        // empty cell, the split becomes a new stack
        if (other == null)
        {
            stack.Quantity -= amount;
            toInventory.Occupy(new ItemStack(stack.Item, amount, stack.Rotated), targetOrigin);
        }

        // same stackable item, merge as many that fit
        else if (other.Item == stack.Item && !other.IsFull)
        {
            int moved = Math.Min(amount, other.SpaceRemaining);
            other.Quantity += moved;
            stack.Quantity -= moved;
        }

        // a different item or a full stack
        else
        {
            return false;
        }

        fromInventory.Changed?.Invoke();
        if (fromInventory != toInventory)
            toInventory.Changed?.Invoke();

        return true;
    }

    // same as Split but changes nothing, for UI to colour drop preview
    public static bool CanSplit(Inventory fromInventory, ItemStack stack, Inventory toInventory, Vector2Int targetOrigin, int amount)
    {
        if (fromInventory == null || toInventory == null || stack == null || !fromInventory.Holds(stack))
            return false;

        amount = Math.Min(amount, stack.Quantity);
        if (amount <= 0)
            return false;

        if (amount == stack.Quantity)
            return CanMove(fromInventory, stack, toInventory, targetOrigin, stack.Rotated);

        if (!toInventory.FitsInBounds(stack.Size, targetOrigin))
            return false;

        ItemStack other = toInventory.FindSingleOverlap(stack.Size, targetOrigin, null, out bool blocked);

        if (blocked || other == stack)
            return false;

        return other == null || (other.Item == stack.Item && !other.IsFull);
    }

    // total number of a given item across the whole inventory
    public int CountOf(ItemDefinition item)
    {
        int total = 0;
        foreach (ItemStack stack in items)
        {
            if (stack.Item == item)
                total += stack.Quantity;
        }
        return total;
    }

    public void Clear()
    {
        Array.Clear(cells, 0, cells.Length);
        items.Clear();
        Changed?.Invoke();
    }

    // convert to plain data so json utility can write it
    // index is the items top left cell
    public InventorySaveData ToSaveData()
    {
        var data = new InventorySaveData();

        foreach (ItemStack stack in items)
        {
            data.slots.Add(new SlotSaveData
            {
                index = CellToIndex(stack.Position),
                itemId = stack.Item.Id,
                quantity = stack.Quantity,
                rotated = stack.Rotated
            });
        }

        return data;
    }

    // replaces current contents with saved data
    // skip any invalid entries and return how many were skipped
    public int LoadFrom(InventorySaveData data, ItemRegistry registry)
    {
        if (data == null)
            throw new ArgumentNullException(nameof(data));
        if (registry == null)
            throw new ArgumentNullException(nameof(registry));

        Array.Clear(cells, 0, cells.Length);
        items.Clear();
        int skipped = 0;

        if (data.slots != null)
        {
            foreach (SlotSaveData saved in data.slots)
            {
                bool validIndex = saved.index >= 0 && saved.index < Capacity;

                if (!validIndex || saved.quantity <= 0 || !registry.TryGet(saved.itemId, out ItemDefinition item))
                {
                    skipped++;
                    continue;
                }

                // square items never rotate
                bool rotated = saved.rotated && item.CanRotate;

                // item could hang off the grid or overlap another
                Vector2Int origin = IndexToCell(saved.index);
                if (!CanPlace(item, origin, null, rotated))
                {
                    skipped++;
                    continue;
                }

                // never trust the save file to respect the stack limit
                int quantity = Math.Min(saved.quantity, item.MaxStack);
                Occupy(new ItemStack(item, quantity, rotated), origin);
            }
        }

        Changed?.Invoke();
        return skipped;
    }

    // true if a stack really is in this inventory (it could have been moved or removed mid drag)
    public bool Contains(ItemStack stack) => stack != null && Holds(stack);

    private bool Holds(ItemStack stack) =>
        IsInside(stack.Position) && cells[stack.Position.x, stack.Position.y] == stack;

    // both swapping stacks count as lifted out, draggedNewArea counts as taken
    private bool CanPlaceForSwap(ItemStack other, Vector2Int origin, ItemStack dragged, RectInt? draggedNewArea)
    {
        if (!FitsInBounds(other.Size, origin))
            return false;

        for (int x = origin.x; x < origin.x + other.Size.x; x++)
        {
            for (int y = origin.y; y < origin.y + other.Size.y; y++)
            {
                if (draggedNewArea.HasValue && draggedNewArea.Value.Contains(new Vector2Int(x, y)))
                    return false;

                ItemStack occupant = cells[x, y];
                if (occupant != null && occupant != other && occupant != dragged)
                    return false;
            }
        }

        return true;
    }

    // true if an item of this size placed at origin stays inside the grid
    private bool FitsInBounds(Vector2Int size, Vector2Int origin) =>
        origin.x >= 0 && origin.y >= 0 && origin.x + size.x <= width && origin.y + size.y <= height;

    // returns the one stack an area overlaps, or null if it is empty
    // blocked is true if the area overlaps two or more different stacks
    private ItemStack FindSingleOverlap(Vector2Int size, Vector2Int origin, ItemStack ignore, out bool blocked)
    {
        ItemStack found = null;
        blocked = false;

        for (int x = origin.x; x < origin.x + size.x; x++)
        {
            for (int y = origin.y; y < origin.y + size.y; y++)
            {
                ItemStack occupant = cells[x, y];
                if (occupant == null || occupant == ignore || occupant == found)
                    continue;

                if (found != null)
                {
                    blocked = true;
                    return null;
                }

                found = occupant;
            }
        }

        return found;
    }

    // put a stack into the grid with its top left at origin
    private void Occupy(ItemStack stack, Vector2Int origin)
    {
        stack.Position = origin;

        for (int x = origin.x; x < origin.x + stack.Size.x; x++)
            for (int y = origin.y; y < origin.y + stack.Size.y; y++)
                cells[x, y] = stack;

        items.Add(stack);
    }

    // take a stack out of the grid, free every cell it covered
    private void Vacate(ItemStack stack)
    {
        Vector2Int origin = stack.Position;

        for (int x = origin.x; x < origin.x + stack.Size.x; x++)
        {
            for (int y = origin.y; y < origin.y + stack.Size.y; y++)
            {
                if (IsInside(new Vector2Int(x, y)) && cells[x, y] == stack)
                    cells[x, y] = null;
            }
        }

        items.Remove(stack);
    }
}
