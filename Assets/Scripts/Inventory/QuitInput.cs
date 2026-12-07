using UnityEngine;
using UnityEngine.InputSystem;

// escape closes the inventory if its open, otherwise quits the game
public class QuitInput : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private InventoryToggle inventoryToggle;
    [SerializeField] private string quitActionName = "Quit";

    private InputAction quitAction;

    private void Reset()
    {
        playerInput = GetComponent<PlayerInput>();
        inventoryToggle = GetComponent<InventoryToggle>();
    }

    private void Start()
    {
        if (playerInput == null)
        {
            Debug.LogError("PlayerInput is not assigned", this);
            enabled = false;
            return;
        }

        quitAction = playerInput.actions.FindAction(quitActionName);
        if (quitAction == null)
        {
            Debug.LogError($"No '{quitActionName}' action found in the input actions", this);
            enabled = false;
            return;
        }

        quitAction.performed += OnQuitPerformed;
    }

    private void OnDestroy()
    {
        if (quitAction != null)
            quitAction.performed -= OnQuitPerformed;
    }

    private void OnQuitPerformed(InputAction.CallbackContext context)
    {
        // first press closes an open menu
        if (inventoryToggle != null && inventoryToggle.IsOpen)
        {
            inventoryToggle.SetOpen(false);
            return;
        }

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
