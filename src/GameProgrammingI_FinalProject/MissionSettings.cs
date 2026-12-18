using System;
using System.Collections.Generic;

using GameProgrammingI_FinalProject.Sprites;

namespace GameProgrammingI_FinalProject
{
    /// <summary>How many buildings are guaranteed to hold an outcome, and how big the group inside is.</summary>
    public struct OutcomeRule
    {
        public int Count { get; }           // how many buildings are guaranteed to have this outcome
        public int MinGroup { get; }        // group size is rolled between these (inclusive)
        public int MaxGroup { get; }

        public OutcomeRule(int count, int minGroup, int maxGroup)
        {
            this.Count = count;
            this.MinGroup = minGroup;
            this.MaxGroup = maxGroup;
        }
    }

    /// <summary>
    /// Every number that changes from mission to mission, in one place. Mission 1 is the baseline and
    /// each later mission turns the dials up: more zombies, faster spawns, more runners and brutes,
    /// bigger hordes. Zombie health is deliberately NOT scaled: the fun is mowing down crowds, so the
    /// challenge comes from numbers and pressure, not from bullet sponges.
    /// </summary>
    public class MissionSettings
    {
        public int MissionNumber { get; }

        // the clock
        public float TimeLimit { get; }                 // total mission length in seconds
        public float HoldoutTime { get; }               // the final holdout starts when this many seconds are left

        // the zombies on the map
        public int InitialZombies { get; }
        public int MaxZombies { get; }
        public float SpawnInterval { get; }             // seconds between new zombies
        public float RunnerChance { get; }
        public float BruteChance { get; }
        public float SpitterChance { get; }

        // the final holdout
        public int HoldoutZombies { get; }              // size of the first wave
        public float HoldoutSpawnInterval { get; }      // seconds between extra zombies during the holdout
        public int HoldoutMaxZombies { get; }

        // random events
        public float FirstEventDelay { get; }
        public float EventIntervalMin { get; }
        public float EventIntervalMax { get; }
        public int SurgeBrutesPerTick { get; }
        public int StampedeRunners { get; }

        // what's inside the buildings
        public IReadOnlyDictionary<SearchOutcome, OutcomeRule> OutcomeRules { get; }

        private MissionSettings(int missionNumber)
        {
            this.MissionNumber = missionNumber;
            int m = (missionNumber - 1);        // how many missions deeper than the first this is

            this.TimeLimit = 270f;              // 4:30 total, including the final holdout
            this.HoldoutTime = 30f;

            this.InitialZombies = Math.Min(60 + (8 * m), 120);
            this.MaxZombies = Math.Min(110 + (12 * m), 200);
            this.SpawnInterval = Math.Max(0.5f, 1.1f - (0.07f * m));
            this.RunnerChance = Math.Min(0.20f + (0.02f * m), 0.35f);
            this.BruteChance = Math.Min(0.15f + (0.015f * m), 0.28f);
            this.SpitterChance = Math.Min(0.06f + (0.008f * m), 0.14f);

            this.HoldoutZombies = Math.Min(40 + (10 * m), 100);
            this.HoldoutSpawnInterval = Math.Max(0.35f, 0.6f - (0.03f * m));
            this.HoldoutMaxZombies = Math.Min(170 + (10 * m), 220);

            this.FirstEventDelay = 35f;
            this.EventIntervalMin = Math.Max(35f, 50f - (3f * m));
            this.EventIntervalMax = Math.Max(45f, 65f - (3f * m));
            this.SurgeBrutesPerTick = (1 + (m / 3));
            this.StampedeRunners = Math.Min(18 + (3 * m), 40);

            // Recruits total exactly eight per mission. BuildingGenerator chooses one of
            // the two allowed group layouts (six groups or five groups), then shuffles them.
            // Zombie houses hold two to three times what they used to, and get fuller as missions go on.
            this.OutcomeRules = new Dictionary<SearchOutcome, OutcomeRule>
            {
                { SearchOutcome.Nothing,   new OutcomeRule(3, 0, 0) },
                { SearchOutcome.Survivors, new OutcomeRule(6, 1, 2) },
                { SearchOutcome.Recruits,  new OutcomeRule(5, 1, 2) },
                { SearchOutcome.Zombies,   new OutcomeRule(6, Math.Min(5 + (m / 2), 8), Math.Min(10 + m, 14)) },
                { SearchOutcome.PowerUp,   new OutcomeRule(3, 1, 2) },
            };
        }

        /// <summary>The chance (0 to 1) that a zombie of this type drops a power-up when the player kills it.</summary>
        public float DropChance(ZombieType type)
        {
            switch (type)
            {
                case ZombieType.Brute: return 0.18f;
                case ZombieType.Runner: return 0.03f;
                case ZombieType.Spitter: return 0.10f;
                default: return 0.04f;
            }
        }

        public static MissionSettings ForMission(int missionNumber)
        {
            return new MissionSettings(Math.Max(1, missionNumber));
        }

        /// <summary>Turns a random number from 0 to 1 into a zombie type, using this mission's runner and brute chances.</summary>
        public ZombieType RollZombieType(double roll)
        {
            if (roll < this.RunnerChance) { return ZombieType.Runner; }
            if (roll < (this.RunnerChance + this.BruteChance)) { return ZombieType.Brute; }
            if (roll < (this.RunnerChance + this.BruteChance + this.SpitterChance)) { return ZombieType.Spitter; }
            return ZombieType.Normal;
        }
    }
}
