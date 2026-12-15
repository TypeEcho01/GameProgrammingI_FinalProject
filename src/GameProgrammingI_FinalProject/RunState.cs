using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace GameProgrammingI_FinalProject
{
    /// <summary>One roguelike run: the missions cleared so far and the perks picked along the way.</summary>
    public class RunState
    {
        public int MissionNumber { get; set; } = 1;                 // the mission you are about to play
        public List<PerkType> Perks { get; set; } = new List<PerkType>();
        public bool PerkPending { get; set; }                       // a mission was cleared but its perk hasn't been picked yet
        public int TotalRescued { get; set; }
        public int TotalKills { get; set; }
        public int Garrison { get; set; } = 2;         // living guards carried forward (0-8); a new run starts with two
    }

    /// <summary>Everything written to the save file.</summary>
    public class SaveData
    {
        public int BestMission { get; set; }                        // the deepest mission ever reached (survives dying)
        public RunState ActiveRun { get; set; }                     // null when there is no run to continue
    }

    /// <summary>
    /// Reads and writes the save file (a small JSON file in the user's AppData folder).
    /// Any problem with the file is ignored: the game just starts without a save.
    /// </summary>
    public static class SaveManager
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true };

        private static string FilePath
        {
            get
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZombieOutbreakResponseTeam");
                return Path.Combine(folder, "save.json");
            }
        }

        public static SaveData Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    SaveData data = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(FilePath), Options);
                    if (data != null)
                    {
                        return data;
                    }
                }
            }
            catch (Exception)
            {
                // corrupt or unreadable save: start fresh
            }

            return new SaveData();
        }

        public static void Save(SaveData data)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonSerializer.Serialize(data, Options));
            }
            catch (Exception)
            {
                // can't write (read-only folder, etc.): the game still works, it just won't remember
            }
        }
    }
}
