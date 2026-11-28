using System;
using UnityEngine;

public class InventoryHolder : MonoBehaviour
{
    // inventory grid size in cells
    [SerializeField, Min(1)] private int gridWidth = 5;
    [SerializeField, Min(1)] private int gridHeight = 4;

    [Header("Dropping")]

    // how far in front of the player dropped items spawn
    [SerializeField, Min(0.5f)] private float dropDistance = 1.2f;

    // spawn height (roughly chest height)
    [SerializeField, Min(0f)] private float dropHeight = 1f;

    // closest an item can spawn when a wall is in the way, any closer and drop is refused
    [SerializeField, Min(0f)] private float minDropDistance = 0.7f;

    // gap kept between the item and a wall in front
    [SerializeField, Min(0f)] private float wallPadding = 0.25f;

    // what counts as a wall for the drop check
    [SerializeField] private LayerMask dropBlockingLayers = ~0;

    // text shown to the player when a wall stops the drop
    [SerializeField] private string dropBlockedMessage = "You cannot drop that here";

    private Inventory inventory;

    // when a drop is refused because of a wall, fire
    // UI listens to this, so the holder never needs to know the UI exists
    public event Action<string> DropBlocked;

    // do not create in awake, this avoids the UI finding null inventory sometimes
    public Inventory Inventory
    {
        get
        {
            if (inventory == null)
                inventory = new Inventory(gridWidth, gridHeight);
            return inventory;
        }
    }

    // drop the whole stack into the world in front of the player
    // returns false if nothing was dropped
    public bool DropSlot(int index) => DropFromInventory(Inventory, index);

    // same as DropSlot but works for any inventory, like chests
    public bool DropFromInventory(Inventory source, int index) =>
        source != null && DropStack(source, source.GetSlot(index));

    // drop a specific stack, used by the drag controller which knows the stack rather than an index
    public bool DropStack(Inventory source, ItemStack stack)
    {
        // stack may have been removed or moved mid drag
        if (source == null || stack == null || !source.Contains(stack))
            return false;

        ItemDefinition item = stack.Item;

        if (item.PickupPrefab == null)
        {
            Debug.LogWarning($"'{item.name}' has no pickup prefab, cannot drop it", item);
            return false;
        }

        // wall in the way, tell listeners
        if (!TryGetDropPosition(out Vector3 position))
        {
            DropBlocked?.Invoke(dropBlockedMessage);
            return false;
        }

        GameObject spawned = Instantiate(item.PickupPrefab, position, Quaternion.identity);

        if (!spawned.TryGetComponent(out ItemPickup pickup))
        {
            Debug.LogError($"Pickup prefab for '{item.name}' has no ItemPickup component", item.PickupPrefab);
            Destroy(spawned);
            return false;
        }

        // remove from inventory only once the pickup definitely exists, so items are never lost
        int removed = source.Remove(stack, stack.Quantity);

        // nothing was removed, do not leave a free item in the world
        if (removed == 0)
        {
            Destroy(spawned);
            return false;
        }

        pickup.Initialise(item, removed);
        return true;
    }

    /*
    DOCS: https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Physics.Raycast.html
    */

    // spawn point in front of the player, pulled back if a wall is in the way
    private bool TryGetDropPosition(out Vector3 position)
    {
        Vector3 origin = transform.position + Vector3.up * dropHeight;
        Vector3 forward = transform.forward;
        float distance = dropDistance;

        // start ray inside the character controller so it will not hit the player
        // ignore triggers so other pickups do not block the drop
        if (Physics.Raycast(origin, forward, out RaycastHit hit, dropDistance, dropBlockingLayers, QueryTriggerInteraction.Ignore))
            distance = hit.distance - wallPadding;

        position = origin + forward * distance;
        return distance >= minDropDistance;
    }

#if UNITY_EDITOR
    // shows where items will drop when the player is selected
    private void OnDrawGizmosSelected()
    {
        Vector3 origin = transform.position + Vector3.up * dropHeight;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(origin, origin + transform.forward * dropDistance);
        Gizmos.DrawWireSphere(origin + transform.forward * dropDistance, 0.15f);
    }
#endif
}
