using System;
using UnityEngine;
using UnityEngine.Events;

// a world container with its own inventory
// the items live on this component, not the UI, so they stay in the chest after the UI closes
// needs a collider (solid or trigger) so PlayerInteractor can find it
public class Chest : MonoBehaviour, IInteractable
{
    // save ID automatically generated, duplicated chests get a new ID
    [SerializeField] private string saveId;

    // chest grid size in cells
    [SerializeField, Min(1)] private int gridWidth = 4;
    [SerializeField, Min(1)] private int gridHeight = 3;

    // optional items placed in the chest when it is first used, handy for testing
    [SerializeField] private ItemAmount[] startingItems;

    // hook a lid animation or sound up here in the inspector
    [SerializeField] private UnityEvent onOpened;
    [SerializeField] private UnityEvent onClosed;

    private Inventory inventory;

    // the toggle currently showing this chest, null when closed
    private InventoryToggle openedBy;

    public bool IsOpen => openedBy != null;
    public string SaveId => saveId;

    // created on first use, same reason as InventoryHolder
    public Inventory Inventory
    {
        get
        {
            if (inventory == null)
            {
                inventory = new Inventory(gridWidth, gridHeight);
                AddStartingItems();
            }
            return inventory;
        }
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (interactor != null && interactor.Toggle != null)
            interactor.Toggle.OpenContainer(this);
    }

    // called by InventoryToggle when the chest UI opens / closes
    public void NotifyOpened(InventoryToggle toggle)
    {
        openedBy = toggle;
        onOpened?.Invoke();
    }

    public void NotifyClosed()
    {
        if (openedBy == null)
            return;

        openedBy = null;
        onClosed?.Invoke();
    }

    // chest destroyed or disabled while open, close the UI so it is not showing a missing chest
    // skipped while the scene unloads, the UI may already be destroyed by then
    private void OnDisable()
    {
        if (openedBy != null && gameObject.scene.isLoaded)
            openedBy.CloseContainer(this);
    }

    private void AddStartingItems()
    {
        if (startingItems == null)
            return;

        foreach (ItemAmount entry in startingItems)
        {
            if (entry.item == null || entry.quantity <= 0)
                continue;

            int leftover = inventory.Add(entry.item, entry.quantity);
            if (leftover > 0)
                Debug.LogWarning($"'{name}' is too small for its starting items, {leftover} {entry.item.DisplayName} did not fit", this);
        }
    }

#if UNITY_EDITOR
    // editor only, if chest is created, duplicated, edited or scene opens
    private void OnValidate()
    {
        // IDs only matter for chests saved in the scene, not while playing
        if (Application.isPlaying)
            return;

        // only real chests placed in a scene get an ID
        if (!gameObject.scene.IsValid() || UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(gameObject) != null)
            return;

        // new chest, or a copy made by duplicating existing chest
        if (string.IsNullOrEmpty(saveId) || IsDuplicateId())
            GenerateNewSaveId();
    }

    private bool IsDuplicateId()
    {
        foreach (Chest other in FindObjectsByType<Chest>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (other != this && other.saveId == saveId)
                return true;
        }
        return false;
    }

    [ContextMenu("Generate New Save ID")]
    private void GenerateNewSaveId()
    {
        // GUIDs are random 128 bit values, large enough so two chests will never get the same one
        saveId = Guid.NewGuid().ToString();

        // tell unity the chest changed so the new ID is saved with the scene
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
    }
#endif
}

// item + amount pair for filling chests in the inspector
[Serializable]
public struct ItemAmount
{
    public ItemDefinition item;
    public int quantity;
}
