using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// saves and loads player inventory AND chests in the scene to one json file
public class SaveSystem : MonoBehaviour
{
    [SerializeField] private InventoryHolder player;

    // used to turn saved item IDs back into ItemDefinitions
    [SerializeField] private ItemRegistry registry;

    // save to persistent data folder
    [SerializeField] private string saveFileName = "save.json";

    // tells player whether saving & loading worked
    [SerializeField] private ScreenMessage screenMessage;

    // full save path, path combine to add each folder seperator
    private string SavePath => Path.Combine(Application.persistentDataPath, saveFileName);

    // used by save key and button
    public void SaveGame()
    {
        ShowMessage(Save() ? "Game saved" : "Save failed");
    }

    // used by load key and button
    public void LoadGame()
    {
        if (!File.Exists(SavePath))
        {
            ShowMessage("No save to load yet");
            return;
        }

        ShowMessage(Load() ? "Game loaded" : "Load failed");
    }

    // used by reset key and button (save file is kept)
    /*
    DOCS: https://docs.unity3d.com/6000.3/Documentation/ScriptReference/SceneManagement.SceneManager.LoadScene.html
    */
    public void ResetGame()
    {
        Scene scene = SceneManager.GetActiveScene();

        // scene can only be loaded by index if its in the build scene list
        if (scene.buildIndex < 0)
        {
            Debug.LogError($"Cannot reset, add '{scene.name}' to the scene list in Build Profiles", this);
            ShowMessage("Reset failed");
            return;
        }

        SceneManager.LoadScene(scene.buildIndex);
    }

    private void ShowMessage(string message)
    {
        if (screenMessage != null)
            screenMessage.Show(message);
    }

    public bool Save()
    {
        if (player == null)
        {
            return false;
        }

        // try and catch to stop crashes if no write permission
        try
        {
            var data = new GameSaveData();

            // convert the players slots into plain save data (empty slots are skipped)
            data.player = player.Inventory.ToSaveData();

            // track IDs already written so a duplicated chest cannot overwrite another chests data
            var savedIds = new HashSet<string>();

            // every chest in the scene, inactive ones included
            foreach (Chest chest in FindChests())
            {
                // no ID means it cant be matched on load, so skip it
                if (string.IsNullOrEmpty(chest.SaveId))
                {
                    continue;
                }

                // duplicate id, return false
                if (!savedIds.Add(chest.SaveId))
                {
                    Debug.LogError($"Chest '{chest.name}' has a duplicate save ID", chest);
                    continue;
                }

                // store the chests ID with its contents
                data.chests.Add(new ChestSaveData
                {
                    chestId = chest.SaveId,
                    inventory = chest.Inventory.ToSaveData()
                });
            }

            // turn all the save data into formatted json text (true = pretty print)
            /*
            DOCS: https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/jsonutility/tojson
            */
            string json = JsonUtility.ToJson(data, true);

            // write the text to save.json, replacing any old save
            File.WriteAllText(SavePath, json);

            Debug.Log($"Saved player and {data.chests.Count} chest(s) to {SavePath}");
            return true;
        }
        // anything above failed, log why instead of crashing
        catch (Exception e)
        {
            Debug.LogError($"Save failed {e.Message}");
            return false;
        }
    }

    public bool Load()
    {
        // need the player to load into, and the registry to turn item IDs back into items
        if (player == null || registry == null)
        {
            Debug.LogError("Cannot load, player or item registry is not assigned", this);
            return false;
        }

        // nothing saved yet
        if (!File.Exists(SavePath))
        {
            return false;
        }

        // try and catch to stop crashes on unreadable or broken files
        try
        {
            // read the whole file as text
            string json = File.ReadAllText(SavePath);

            // turn the json text back into save data classes
            GameSaveData data = JsonUtility.FromJson<GameSaveData>(json);

            // log if data is corrupt
            if (data == null)
            {
                Debug.LogError("Save file is empty or unreadable");
                return false;
            }

            // count of saved slots that could not be loaded (bad index, unknown item etc.)
            int skipped = 0;

            // replace the players inventory with the saved one, return any entries skipped
            if (data.player != null)
                skipped += player.Inventory.LoadFrom(data.player, registry);

            // look up every chest in the scene by its ID once, instead of searching for each saved chest
            var chestsById = new Dictionary<string, Chest>();
            foreach (Chest chest in FindChests())
            {
                if (!string.IsNullOrEmpty(chest.SaveId))
                    chestsById.TryAdd(chest.SaveId, chest);
            }

            // saved chests that no longer exist in the scene (deleted from the level)
            int missingChests = 0;

            if (data.chests != null)
            {
                foreach (ChestSaveData saved in data.chests)
                {
                    // broken entry in the file, skip it
                    if (saved == null || saved.inventory == null)
                    {
                        skipped++;
                        continue;
                    }

                    // find the chest in the scene with this saved ID, skip if none
                    if (string.IsNullOrEmpty(saved.chestId) || !chestsById.TryGetValue(saved.chestId, out Chest chest))
                    {
                        missingChests++;
                        continue;
                    }

                    // replaces the chest contents, including its starting items
                    skipped += chest.Inventory.LoadFrom(saved.inventory, registry);
                }
            }

            // temporary debugging, report how the load went
            if (skipped == 0 && missingChests == 0)
                Debug.Log("Loaded");

            return true;
        }
        // anything above failed, log why instead of crashing
        catch (Exception e)
        {
            Debug.LogError($"Load failed {e.Message}");
            return false;
        }
    }

    // include inactive chests, so a chest switched off in the level still keeps its items
    /*
    DOCS: https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Object.FindObjectsByType.html
    */
    private static Chest[] FindChests() =>
        FindObjectsByType<Chest>(FindObjectsInactive.Include, FindObjectsSortMode.None);
}
