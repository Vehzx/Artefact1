using UnityEngine;

[CreateAssetMenu(fileName = "New Item", menuName = "Inventory/Item Definition")]
public class ItemDefinition : ScriptableObject
{
    [SerializeField] private string id;

    [SerializeField] private string displayName;
    [SerializeField] private Sprite icon;
    [SerializeField, TextArea(3, 8)] private string description;

    // only 1x1 items can stack, multi cell items are always max stack 1
    [SerializeField, Min(1)] private int maxStack = 1;

    // how many cells wide (x) and tall (y) the item is in the inventory grid
    [SerializeField] private Vector2Int size = Vector2Int.one;

    [SerializeField] private GameObject pickupPrefab;

    public string Id => id;
    public string DisplayName => displayName;
    public Sprite Icon => icon;
    public string Description => description;
    // never smaller than 1x1, even if the asset has bad values
    public Vector2Int Size => new Vector2Int(Mathf.Max(1, size.x), Mathf.Max(1, size.y));

    // takes up more than one cell
    public bool IsMultiCell => Size != Vector2Int.one;

    // square items take the same space no matter the rotation, so only non square items rotate
    public bool CanRotate => Size.x != Size.y;

    // stacking rule enforced, so nothing else needs to check it
    public int MaxStack => IsMultiCell ? 1 : maxStack;
    public GameObject PickupPrefab => pickupPrefab;

#if UNITY_EDITOR
    private void OnValidate()
    {
        // fill ID automatically when creating item
        if (string.IsNullOrWhiteSpace(id))
            id = name.Trim().ToLowerInvariant().Replace(' ', '_');

        if (string.IsNullOrWhiteSpace(displayName))
            displayName = name;

        // size can never be below 1x1
        size = new Vector2Int(Mathf.Max(1, size.x), Mathf.Max(1, size.y));

        // show the real stack limit in the inspector for multi cell items
        if (size != Vector2Int.one && maxStack != 1)
        {
            Debug.LogWarning($"'{name}' is bigger than 1x1 so it cannot stack, max stack set to 1", this);
            maxStack = 1;
        }
    }
#endif
}
