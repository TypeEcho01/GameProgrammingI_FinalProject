using System;
using System.Collections.Generic;

namespace GameProgrammingI_FinalProject
{
    /// <summary>
    /// The roguelike layer above the missions: the current run, the best mission ever reached,
    /// the perk choices between missions, and saving. It knows nothing about drawing or input;
    /// Game1 asks it things and tells it what happened.
    /// </summary>
    public class Campaign
    {
        private readonly Random random = new Random();
        private readonly List<PerkType> perkChoices = new List<PerkType>();

        public SaveData Save { get; private set; }
        public RunState Run { get; private set; } = new RunState();
        public IReadOnlyList<PerkType> PerkChoices => this.perkChoices;

        public bool HasSavedRun => (this.Save.ActiveRun != null);
        public int SavedMissionNumber => (this.HasSavedRun ? this.Save.ActiveRun.MissionNumber : 1);
        public int BestMission => this.Save.BestMission;

        public Campaign()
        {
            this.Save = SaveManager.Load();
        }

        public void StartNewRun()
        {
            this.Run = new RunState();
            this.Save.ActiveRun = this.Run;
            SaveManager.Save(this.Save);
        }

        public void ContinueRun()
        {
            this.Run = (this.Save.ActiveRun ?? new RunState());
            if (this.Run.MissionNumber <= 1 && this.Run.Garrison < 2)
            {
                this.Run.Garrison = 2;       // compatibility with saves made before the starting garrison was persisted
            }
        }

        /// <summary>
        /// Call once when a mission ends. Clearing it (escape with at least one survivor) advances the run and saves it.
        /// Anything else ends the run: the save is cleared, but the best mission reached is kept.
        /// </summary>
        public void OnMissionEnded(GameWorld world)
        {
            int played = this.Run.MissionNumber;
            this.Save.BestMission = Math.Max(this.Save.BestMission, played);

            if (world.MissionCleared)
            {
                this.Run.TotalRescued += world.SurvivorsRescued;
                this.Run.TotalKills += world.Kills;
                this.Run.Garrison = Math.Min(8, world.GuardsAlive + 1);
                this.Run.MissionNumber = (played + 1);
                this.Run.PerkPending = true;
                this.Save.ActiveRun = this.Run;
            }
            else
            {
                this.Save.ActiveRun = null;
            }

            SaveManager.Save(this.Save);
        }

        /// <summary>Picks three different perks to offer.</summary>
        public void RollPerkChoices()
        {
            List<PerkType> pool = new List<PerkType>();
            foreach (PerkInfo info in PerkCatalog.All)
            {
                pool.Add(info.Type);
            }

            this.perkChoices.Clear();
            while (this.perkChoices.Count < 3 && pool.Count > 0)
            {
                int index = this.random.Next(pool.Count);
                this.perkChoices.Add(pool[index]);
                pool.RemoveAt(index);
            }
        }

        public void ChoosePerk(int index)
        {
            if (index < 0 || index >= this.perkChoices.Count)
            {
                return;
            }

            this.Run.Perks.Add(this.perkChoices[index]);
            this.Run.PerkPending = false;
            this.Save.ActiveRun = this.Run;
            SaveManager.Save(this.Save);
        }
    }
}
