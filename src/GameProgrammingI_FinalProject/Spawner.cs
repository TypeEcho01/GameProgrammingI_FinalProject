using System;
using System.Collections.Generic;

using GameProgrammingI_FinalProject.Sprites;
using Microsoft.Xna.Framework;

namespace GameProgrammingI_FinalProject
{
    /// <summary>
    /// Decides when and where characters appear: the starting zombies, the steady trickle during a mission,
    /// the final holdout horde and the camp's guards. It only creates characters (through GameWorld.Add);
    /// it never decides when the holdout starts. MissionManager tells GameWorld, which tells the Spawner.
    /// </summary>
    public class Spawner
    {
        private const float MinSpawnDistance = 800f;        // farther than the screen is wide, so zombies spawn off-screen
        private const int GuardPostCount = 8;

        private static readonly Vector2[] GuardOffsets =
        {
            new Vector2(-245f, -100f), new Vector2(245f, -100f),
            new Vector2(-245f, 100f), new Vector2(245f, 100f),
            new Vector2(-100f, -245f), new Vector2(100f, -245f),
            new Vector2(-100f, 245f), new Vector2(100f, 245f)
        };

        // Guards face outward, away from the camp: left posts face left, right posts
        // face right, top posts face up, and bottom posts face down.
        private static readonly float[] GuardAngles =
        {
            MathHelper.Pi, 0f, MathHelper.Pi, 0f,
            -MathHelper.PiOver2, -MathHelper.PiOver2, MathHelper.PiOver2, MathHelper.PiOver2
        };

        private readonly GameWorld world;
        private float spawnTimer;

        public Spawner(GameWorld world)
        {
            this.world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public void Reset()
        {
            this.spawnTimer = this.world.Settings.SpawnInterval;
        }

        /// <summary>Spawns the surviving garrison (with two starting guards) and the starting zombie population.</summary>
        public void SpawnStartingForces(int garrison)
        {
            // Mission one supplies two. Later missions pass surviving guards plus one new soldier.
            int guards = Math.Max(0, Math.Min(GuardPostCount, garrison));
            this.SpawnGuards(guards);

            // Initial zombies are intentionally delayed until the player leaves camp.
        }

        public void SpawnInitialZombies()
        {
            for (int i = 0; i < this.world.Settings.InitialZombies; i++)
            {
                this.SpawnZombie();
            }
        }

        /// <summary>The steady trickle of new zombies (faster during the holdout).</summary>
        public void Update(float dt, bool holdoutStarted)
        {
            this.spawnTimer -= dt;
            if (this.spawnTimer > 0f)
            {
                return;
            }

            MissionSettings settings = this.world.Settings;

            if (holdoutStarted)
            {
                this.spawnTimer = settings.HoldoutSpawnInterval;
                if (this.world.ZombieCount < settings.HoldoutMaxZombies)
                {
                    this.SpawnHordeZombie();
                }
            }
            else
            {
                this.spawnTimer = settings.SpawnInterval;
                if (this.world.ZombieCount < settings.MaxZombies)
                {
                    this.SpawnZombie();
                }
            }
        }

        /// <summary>The first wave of the final holdout.</summary>
        public void BeginHoldout()
        {
            this.spawnTimer = this.world.Settings.HoldoutSpawnInterval;

            for (int i = 0; i < this.world.Settings.HoldoutZombies; i++)
            {
                this.SpawnHordeZombie();
            }
        }

        public ZombieType RollZombieType()
        {
            return this.world.Settings.RollZombieType(this.world.Random.NextDouble());
        }

        private void SpawnZombie()
        {
            Rectangle bounds = this.world.Bounds;

            for (int attempt = 0; attempt < 20; attempt++)
            {
                Vector2 location = new Vector2
                (
                    x: this.world.Random.Next((bounds.Left + 20), (bounds.Right  - 20)),
                    y: this.world.Random.Next((bounds.Top  + 20), (bounds.Bottom - 20))
                );

                if
                (
                    (Vector2.Distance(location, this.world.Player.Location) >= MinSpawnDistance )
                    && (!this.world.Buildings.IsNear(location))
                    && (!this.world.Camp.IsNear(location, 100))
                )
                {
                    this.world.Add(Character.NewZombie(this.world.Game, this.world, location, this.RollZombieType()));
                    return;
                }
            }
        }

        /// <summary>Spawns a zombie in a ring around the camp (off-screen), already marching on the player or the camp.</summary>
        private bool SpawnHordeZombie()
        {
            Rectangle inner = this.world.Bounds;
            inner.Inflate(-40, -40);

            for (int attempt = 0; attempt < 30; attempt++)
            {
                float angle = (float)(this.world.Random.NextDouble() * MathHelper.TwoPi);
                float distance = 1000f + (float)(this.world.Random.NextDouble() * 400f);
                Vector2 location = this.world.Camp.Center + (new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * distance);

                if (!inner.Contains(location.ToPoint()) || this.world.Buildings.IsNear(location))
                {
                    continue;       // the ring runs off the map at the top and bottom: try another angle
                }

                float speedMultiplier = (0.9f + (float)(this.world.Random.NextDouble() * 0.4f));       // varied, so they arrive in a stream, not a wall
                Character zombie = Character.NewZombie(this.world.Game, this.world, location, this.RollZombieType(), speedMultiplier);
                zombie.StartHunting(this.world.Random.Next(2) == 0);
                this.world.Add(zombie);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Spawns one hunting zombie off-screen in a ring around a point. Pass an angle to make it come from one
        /// direction (with a little scatter), otherwise it can come from anywhere.
        /// </summary>
        public bool SpawnHordeAround(Vector2 around, float minDistance, float maxDistance, ZombieType type, bool huntPlayer, float? angle = null)
        {
            Rectangle inner = this.world.Bounds;
            inner.Inflate(-40, -40);

            for (int attempt = 0; attempt < 30; attempt++)
            {
                float a = (angle.HasValue)
                    ? (angle.Value + (float)((this.world.Random.NextDouble() - 0.5) * 0.5))
                    : (float)(this.world.Random.NextDouble() * MathHelper.TwoPi);
                float distance = minDistance + (float)(this.world.Random.NextDouble() * (maxDistance - minDistance));
                Vector2 location = around + (new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * distance);

                if (!inner.Contains(location.ToPoint()) || this.world.Buildings.IsNear(location) || this.world.Camp.IsNear(location, 60))
                {
                    continue;
                }

                float speedMultiplier = (0.9f + (float)(this.world.Random.NextDouble() * 0.4f));
                Character zombie = Character.NewZombie(this.world.Game, this.world, location, type, speedMultiplier);
                zombie.StartHunting(huntPlayer);
                this.world.Add(zombie);
                return true;
            }

            return false;
        }

        /// <summary>Zombies standing around a spot (not hunting yet): the guards of a supply drop.</summary>
        public void SpawnZombiesAround(Vector2 center, float minRadius, float maxRadius, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (float)(this.world.Random.NextDouble() * MathHelper.TwoPi);
                float distance = minRadius + (float)(this.world.Random.NextDouble() * (maxRadius - minRadius));
                Vector2 location = center + (new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * distance);

                if (this.world.Bounds.Contains(location.ToPoint()) && !this.world.Buildings.IsNear(location) && !this.world.Camp.IsNear(location, 60))
                {
                    this.world.Add(Character.NewZombie(this.world.Game, this.world, location, this.RollZombieType()));
                }
            }
        }

        private void SpawnGuards(int count)
        {
            Vector2 center = this.world.Camp.Center;
            List<int> slots = new List<int>();

            // Start with a mirrored pair, then use a farthest-point strategy: each
            // additional guard takes the post farthest from the posts already chosen.
            float widestSeparation = -1f;
            List<(int First, int Second)> widestPairs = new List<(int, int)>();
            for (int first = 0; first < GuardPostCount; first++)
            {
                for (int second = first + 1; second < GuardPostCount; second++)
                {
                    float separation = Vector2.DistanceSquared(GuardOffsets[first], GuardOffsets[second]);
                    if (separation > widestSeparation + 0.01f)
                    {
                        widestSeparation = separation;
                        widestPairs.Clear();
                        widestPairs.Add((first, second));
                    }
                    else if (Math.Abs(separation - widestSeparation) <= 0.01f)
                    {
                        widestPairs.Add((first, second));
                    }
                }
            }
            (int firstSlot, int secondSlot) = widestPairs[this.world.Random.Next(widestPairs.Count)];
            slots.Add(firstSlot);
            slots.Add(secondSlot);

            while (slots.Count < GuardPostCount)
            {
                float bestDistance = -1f;
                List<int> bestSlots = new List<int>();
                for (int candidate = 0; candidate < GuardPostCount; candidate++)
                {
                    if (slots.Contains(candidate)) { continue; }
                    float nearest = float.MaxValue;
                    foreach (int chosen in slots)
                    {
                        float distance = Vector2.DistanceSquared(GuardOffsets[candidate], GuardOffsets[chosen]);
                        nearest = Math.Min(nearest, distance);
                    }
                    if (nearest > bestDistance + 0.01f)
                    {
                        bestDistance = nearest;
                        bestSlots.Clear();
                        bestSlots.Add(candidate);
                    }
                    else if (Math.Abs(nearest - bestDistance) <= 0.01f)
                    {
                        bestSlots.Add(candidate);
                    }
                }
                slots.Add(bestSlots[this.world.Random.Next(bestSlots.Count)]);
            }

            for (int i = 0; i < count; i++)
            {
                int slot = slots[i % GuardPostCount];
                this.world.Add(Character.NewSoldier(this.world.Game, this.world, center + GuardOffsets[slot], GuardAngles[slot]));
            }
        }

        /// <summary>Promotes a recruit at camp, preferring an unused guard post and doubling up only when needed.</summary>
        public bool TryAssignGuardPost(Character recruit)
        {
            if (recruit == null || !recruit.IsRecruitRole || !recruit.IsNormalStatus)
            {
                return false;
            }

            Vector2 center = this.world.Camp.Center;
            int chosenSlot = -1;
            int lowestOccupancy = int.MaxValue;

            for (int i = 0; i < GuardPostCount; i++)
            {
                Vector2 post = center + GuardOffsets[i];
                int occupancy = 0;
                foreach (Character character in this.world.Characters)
                {
                    if (character != recruit && character.IsSoldierRole && character.IsNormalStatus
                        && Vector2.DistanceSquared(character.GuardPost, post) < (1f * 1f))
                    {
                        occupancy++;
                    }
                }

                if (occupancy == 0)
                {
                    chosenSlot = i;
                    break;
                }
                if (occupancy < lowestOccupancy)
                {
                    lowestOccupancy = occupancy;
                    chosenSlot = i;
                }
            }

            if (chosenSlot < 0) { return false; }
            recruit.BecomeSoldier(center + GuardOffsets[chosenSlot], GuardAngles[chosenSlot]);
            return true;
        }

    }
}
