using System;
using System.Collections.Generic;

using Microsoft.Xna.Framework;

namespace GameProgrammingI_FinalProject
{
    /// <summary>
    /// Creates the buildings for a mission: works out how many of each outcome are guaranteed,
    /// shuffles them, and places one building per outcome without overlapping or touching the camp.
    /// It only generates. Owning and operating the buildings is BuildingManager's job.
    /// </summary>
    public class BuildingGenerator
    {
        private readonly Random random;
        private readonly Rectangle mapBounds;

        public BuildingGenerator(Random random, Rectangle mapBounds)
        {
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            this.mapBounds = mapBounds;
        }

        /// <param name="keepClear">an area no building may touch (the camp, plus a margin)</param>
        /// <param name="settings">says how many buildings hold each outcome (the table in MissionSettings)</param>
        public List<Building> Generate(Rectangle keepClear, MissionSettings settings)
        {
            List<Building> buildings = new List<Building>();

            // 1. one plan (outcome + group size) per building, straight from the rules, then shuffled
            List<KeyValuePair<SearchOutcome, int>> plans = new List<KeyValuePair<SearchOutcome, int>>();
            foreach (KeyValuePair<SearchOutcome, OutcomeRule> rule in settings.OutcomeRules)
            {
                if (rule.Key == SearchOutcome.Recruits)
                {
                    // Both layouts total eight recruits, and every building contains one or two.
                    int[] groups = (this.random.Next(2) == 0)
                        ? new int[] { 2, 2, 1, 1, 1, 1 }
                        : new int[] { 2, 2, 2, 1, 1 };
                    foreach (int group in groups)
                    {
                        plans.Add(new KeyValuePair<SearchOutcome, int>(rule.Key, group));
                    }
                    continue;
                }

                for (int i = 0; i < rule.Value.Count; i++)
                {
                    int group = this.random.Next(rule.Value.MinGroup, rule.Value.MaxGroup + 1);
                    plans.Add(new KeyValuePair<SearchOutcome, int>(rule.Key, group));
                }
            }

            for (int i = plans.Count - 1; i > 0; i--)
            {
                int j = this.random.Next(i + 1);
                KeyValuePair<SearchOutcome, int> swap = plans[i];
                plans[i] = plans[j];
                plans[j] = swap;
            }

            // 2. place one building per plan
            int planIndex = 0;
            int attempts = 0;
            while (planIndex < plans.Count && attempts < 1000)
            {
                attempts++;

                int w = this.random.Next(220, 321);
                int h = this.random.Next(180, 261);
                int x = this.random.Next(100, this.mapBounds.Width - 100 - w);
                int y = this.random.Next(100, this.mapBounds.Height - 100 - h);
                Rectangle area = new Rectangle(x, y, w, h);

                Rectangle padded = area;
                padded.Inflate(120, 120);       // leave a gap between buildings
                if (padded.Intersects(keepClear))
                {
                    continue;
                }

                bool overlaps = false;
                foreach (Building other in buildings)
                {
                    if (padded.Intersects(other.Bounds))
                    {
                        overlaps = true;
                        break;
                    }
                }
                if (overlaps)
                {
                    continue;
                }

                KeyValuePair<SearchOutcome, int> plan = plans[planIndex];
                buildings.Add(new Building(area, (DoorSide)this.random.Next(4), plan.Key, plan.Value));

                planIndex++;
            }

            return buildings;
        }
    }
}
