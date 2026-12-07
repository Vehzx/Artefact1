using System;
using UnityEngine;
using UnityEngine.InputSystem;

// press interact to use closest IInteractable
public class PlayerInteractor : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private InventoryToggle inventoryToggle;

    [SerializeField] private string interactActionName = "Interact";

    [SerializeField, Min(0.1f)] private float interactRadius = 1.2f;

    // centre of check sphere
    [SerializeField] private Vector3 interactOffset = new Vector3(0f, 1f, 0.8f);

    // which layers can contain interactables
    [SerializeField] private LayerMask interactLayers = ~0;

    // how often to look for something in range for the prompt, in seconds
    [SerializeField, Min(0.02f)] private float promptCheckInterval = 0.1f;

    private InputAction interactAction;
    private float nextPromptCheck;

    // interactable currently in range, null if none (or menu is open)
    private IInteractable currentTarget;

    public InventoryToggle Toggle => inventoryToggle;
    public IInteractable CurrentTarget => currentTarget;

    // display name of interact
    public string InteractKey { get; private set; } = "E";

    // fired when the player comes into or leaves range of something
    public event Action<IInteractable> TargetChanged;

    private void Reset()
    {
        playerInput = GetComponent<PlayerInput>();
        inventoryToggle = GetComponent<InventoryToggle>();
    }

    private void Start()
    {
        if (playerInput == null || inventoryToggle == null)
        {
            Debug.LogError("PlayerInput or InventoryToggle is not assigned", this);
            enabled = false;
            return;
        }

        // look the action up on PlayerInput copy
        interactAction = playerInput.actions.FindAction(interactActionName);
        if (interactAction == null)
        {
            Debug.LogError($"No '{interactActionName}' action found, add it to the Player map in StarterAssets.inputactions", this);
            enabled = false;
            return;
        }

        interactAction.performed += OnInteractPerformed;
        InteractKey = ReadKeyName(interactAction, InteractKey);
    }

    // keep prompt up to date as player walks around
    private void Update()
    {
        if (Time.time < nextPromptCheck)
            return;

        nextPromptCheck = Time.time + promptCheckInterval;

        // no prompt when a menu is open, interact closes menu instead
        IInteractable target = inventoryToggle.IsOpen ? null : FindClosest();
        SetTarget(target);
    }

    private void OnDisable() => SetTarget(null);

    private void SetTarget(IInteractable target)
    {
        // a destroyed chest is not null in C# but its null to Unity, treat it as gone
        if (target is Component component && component == null)
            target = null;

        if (ReferenceEquals(target, currentTarget))
            return;

        currentTarget = target;
        TargetChanged?.Invoke(currentTarget);
    }

    private void OnDestroy()
    {
        if (interactAction != null)
            interactAction.performed -= OnInteractPerformed;
    }

    private void OnInteractPerformed(InputAction.CallbackContext context)
    {
        // a menu is already open, now close it
        if (inventoryToggle.IsOpen)
        {
            inventoryToggle.SetOpen(false);
            return;
        }

        IInteractable target = FindClosest();
        if (target != null)
            target.Interact(this);

        // menu now open, hide the prompt
        SetTarget(null);
    }

    // first keyboard key bound to the action
    private static string ReadKeyName(InputAction action, string fallback)
    {
        foreach (InputBinding binding in action.bindings)
        {
            string path = binding.effectivePath;
            if (!binding.isComposite && !string.IsNullOrEmpty(path) && path.StartsWith("<Keyboard>"))
                return InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
        }

        return fallback;
    }

    /*
    DOCS: https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Physics.OverlapSphere.html
    */
    private IInteractable FindClosest()
    {
        Vector3 centre = transform.TransformPoint(interactOffset);

        // collide so chests work with both solid collider or trigger
        Collider[] hits = Physics.OverlapSphere(centre, interactRadius, interactLayers, QueryTriggerInteraction.Collide);

        IInteractable closest = null;
        float closestDistance = float.MaxValue;

        foreach (Collider hit in hits)
        {
            // collider on child of the chest
            IInteractable interactable = hit.GetComponentInParent<IInteractable>();
            if (interactable == null)
                continue;

            // interfaces have no transform, cast back to component to get one
            float distance = (((Component)interactable).transform.position - centre).sqrMagnitude;
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = interactable;
            }
        }

        return closest;
    }

#if UNITY_EDITOR
    // shows interact range
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.TransformPoint(interactOffset), interactRadius);
    }
#endif
}
