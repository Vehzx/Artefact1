using UnityEngine;

public class InventorySaveInput : MonoBehaviour
{
    [SerializeField] private SaveSystem saveSystem;
    [SerializeField] private KeyCode saveKey = KeyCode.F5;
    [SerializeField] private KeyCode loadKey = KeyCode.F9;

    private void Update()
    {
        // nothing to call without a save system
        if (saveSystem == null)
            return;

        // true only on the frame the key is first pressed, so holding it does not save every frame
        if (Input.GetKeyDown(saveKey))
            saveSystem.Save();

        if (Input.GetKeyDown(loadKey))
            saveSystem.Load();
    }
}
