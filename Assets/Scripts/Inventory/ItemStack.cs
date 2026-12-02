using UnityEngine;

public class ItemStack
{
    public ItemDefinition Item { get; }

    // internal setter because only inventory changes quantity
    public int Quantity { get; internal set; }

    // top left cell this stack covers in the inventory grid, set by Inventory when it is placed
    public Vector2Int Position { get; internal set; }

    // true when the item is turned 90 degrees, its width and height swap (a 1x2 becomes 2x1)
    public bool Rotated { get; internal set; }

    // how many cells wide and tall this stack is
    public Vector2Int Size => SizeFor(Item, Rotated);

    public bool IsFull => Quantity >= Item.MaxStack;
    public int SpaceRemaining => Item.MaxStack - Quantity;

    public ItemStack(ItemDefinition item, int quantity, bool rotated = false)
    {
        Item = item;
        Quantity = quantity;
        Rotated = rotated;
    }

    // size of an item one way round or the other, used before a stack is actually turned
    public static Vector2Int SizeFor(ItemDefinition item, bool rotated) =>
        rotated ? new Vector2Int(item.Size.y, item.Size.x) : item.Size;
}
