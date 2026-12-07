using UnityEngine;
using UnityEngine.InputSystem;

public class InventorySaveInput : MonoBehaviour
{
    [SerializeField] private SaveSystem saveSystem;
    [SerializeField] private PlayerInput playerInput;

    [SerializeField] private string saveActionName = "SaveGame";
    [SerializeField] private string loadActionName = "LoadGame";
    [SerializeField] private string resetActionName = "ResetGame";

    private InputAction saveAction;
    private InputAction loadAction;
    private InputAction resetAction;

    private void Reset()
    {
        playerInput = GetComponent<PlayerInput>();
    }

    private void Start()
    {
        if (saveSystem == null || playerInput == null)
        {
            Debug.LogError("Save system or PlayerInput is not assigned", this);
            enabled = false;
            return;
        }

        // look the actions up on PlayerInput
        saveAction = playerInput.actions.FindAction(saveActionName);
        loadAction = playerInput.actions.FindAction(loadActionName);

        if (saveAction != null)
            saveAction.performed += OnSavePerformed;
        else
            Debug.LogError($"No '{saveActionName}' action found in the input actions", this);

        if (loadAction != null)
            loadAction.performed += OnLoadPerformed;
        else
            Debug.LogError($"No '{loadActionName}' action found in the input actions", this);

        resetAction = playerInput.actions.FindAction(resetActionName);
        if (resetAction != null)
            resetAction.performed += OnResetPerformed;
        else
            Debug.LogError($"No '{resetActionName}' action found in the input actions", this);
    }

    private void OnDestroy()
    {
        if (saveAction != null)
            saveAction.performed -= OnSavePerformed;
        if (loadAction != null)
            loadAction.performed -= OnLoadPerformed;
        if (resetAction != null)
            resetAction.performed -= OnResetPerformed;
    }

    // show the on screen message
    private void OnSavePerformed(InputAction.CallbackContext context) => saveSystem.SaveGame();

    private void OnLoadPerformed(InputAction.CallbackContext context) => saveSystem.LoadGame();

    private void OnResetPerformed(InputAction.CallbackContext context) => saveSystem.ResetGame();
}
