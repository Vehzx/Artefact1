using UnityEngine;

public class ItemStack
{
    public ItemDefinition Item { get; }

    // internal setter because only inventory changes quantity
    public int Quantity { get; internal set; }

    // top left cell this stack covers in the inventory grid, set by Inventory when it is placed
    public Vector2Int Position { get; internal set; }

    // how many cells wide and tall this stack is
    public Vector2Int Size => Item.Size;

    public bool IsFull => Quantity >= Item.MaxStack;
    public int SpaceRemaining => Item.MaxStack - Quantity;

    public ItemStack(ItemDefinition item, int quantity)
    {
        Item = item;
        Quantity = quantity;
    }
}
