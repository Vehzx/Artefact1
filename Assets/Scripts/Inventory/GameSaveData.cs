using System;
using System.Collections.Generic;

// everything written to the save file
// plain serializable classes only, so JsonUtility can read and write them
[Serializable]
public class GameSaveData
{
    public InventorySaveData player = new InventorySaveData();
    public List<ChestSaveData> chests = new List<ChestSaveData>();
}

// one chest contents, matched back to the chest in the scene by its save ID
[Serializable]
public class ChestSaveData
{
    public string chestId;
    public InventorySaveData inventory = new InventorySaveData();
}
