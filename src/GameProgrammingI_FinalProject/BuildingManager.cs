using System;
using System.Collections.Generic;

using GameProgrammingI_FinalProject.Sprites;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GameProgrammingI_FinalProject
{
    /// <summary>
    /// Owns the buildings for the current mission and coordinates the player's interaction with them
    /// (finding the nearest door, the hold-to-open timer). The heavy lifting is delegated:
    /// BuildingGenerator creates them, BuildingCollision handles walls, BuildingRenderer draws them.
    /// It never spawns anything: when a door is opened it raises DoorOpened and the world decides what happens.
    /// </summary>
    public class BuildingManager
    {
        // tuning
        private const float DoorReach = 50f;            // how close the player must be to a door to open it
        private const float SearchTime = 3f;            // seconds holding E to open a door

        private readonly List<Building> buildings = new List<Building>();
        private readonly BuildingGenerator generator;
        private readonly BuildingCollision collision;
        private readonly BuildingRenderer renderer;
        private readonly Camp camp;

        public IReadOnlyList<Building> All => this.buildings;
        public NavGrid Nav { get; }

        public float SearchTimeMultiplier { get; set; } = 1f;      // perks make doors open faster (below 1)

        public Building DoorTarget { get; private set; }    // closed door the player is close enough to open, or null
        public float SearchProgress { get; private set; }   // 0 to 1
        public int TotalSurvivors { get; private set; }     // how many survivors the outcomes hide in total
        public int TotalRecruits { get; private set; }      // how many recruits the outcomes hide in total

        /// <summary>Raised when a door finishes opening; the building's outcome is what's inside.</summary>
        public event Action<Building> DoorOpened;

        public int Count => this.buildings.Count;

        public int SearchedCount
        {
            get
            {
                int count = 0;
                foreach (Building building in this.buildings)
                {
                    if (building.Searched)
                    {
                        count++;
                    }
                }
                return count;
            }
        }


        public BuildingManager(Random random, Rectangle mapBounds, Camp camp)
        {
            this.camp = camp ?? throw new ArgumentNullException(nameof(camp));
            this.generator = new BuildingGenerator(random, mapBounds);
            this.collision = new BuildingCollision(this.buildings, this.camp);
            this.renderer = new BuildingRenderer(this.buildings);
            this.Nav = new NavGrid(mapBounds.Width, mapBounds.Height);
        }


        // setup
        /// <param name="keepClear">an area no building may touch (the camp, plus a margin)</param>
        public void Generate(Rectangle keepClear, MissionSettings settings)
        {
            this.buildings.Clear();
            this.buildings.AddRange(this.generator.Generate(keepClear, settings));

            this.DoorTarget = null;
            this.SearchProgress = 0f;

            this.TotalSurvivors = 0;
            this.TotalRecruits = 0;
            foreach (Building building in this.buildings)
            {
                if (building.Outcome == SearchOutcome.Survivors)
                {
                    this.TotalSurvivors += building.GroupSize;
                }
                else if (building.Outcome == SearchOutcome.Recruits)
                {
                    this.TotalRecruits += building.GroupSize;
                }
            }

            this.Nav.Rebuild(this.buildings, this.camp.NavigationRects);
        }


        // doors
        public void Update(float dt, Vector2 playerLocation, bool playerAlive, bool interactHeld)
        {
            Building nearest = null;
            float nearestDistance = DoorReach;

            if (playerAlive)
            {
                foreach (Building building in this.buildings)
                {
                    if (building.DoorOpen)
                    {
                        continue;
                    }

                    float distance = BuildingCollision.DistanceToRect(playerLocation, building.DoorRect);
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        nearest = building;
                    }
                }
            }

            if (nearest != this.DoorTarget)
            {
                this.SearchProgress = 0f;       // moved to a different door (or away): start over
            }
            this.DoorTarget = nearest;

            if ((nearest != null) && (interactHeld))
            {
                this.SearchProgress += (dt / (SearchTime * this.SearchTimeMultiplier));

                if (this.SearchProgress >= 1f)
                {
                    nearest.OpenDoor();
                    nearest.MarkSearched();
                    this.Nav.Rebuild(this.buildings, this.camp.NavigationRects);         // the open door is now a gap

                    this.DoorTarget = null;
                    this.SearchProgress = 0f;

                    this.DoorOpened?.Invoke(nearest);
                }
            }
            else
            {
                this.SearchProgress = 0f;
            }
        }


        // queries
        public bool IsNear(Vector2 location, int margin = 30)
        {
            Point point = location.ToPoint();

            foreach (Building building in this.buildings)
            {
                Rectangle area = building.Bounds;
                area.Inflate(margin, margin);
                if (area.Contains(point))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The closest building whose door hasn't been opened, or null when they're all done.</summary>
        public Building NearestUnsearched(Vector2 from)
        {
            Building nearest = null;
            float nearestSquared = float.MaxValue;

            foreach (Building building in this.buildings)
            {
                if (building.Searched)
                {
                    continue;
                }

                float distanceSquared = Vector2.DistanceSquared(from, building.Center);
                if (distanceSquared < nearestSquared)
                {
                    nearestSquared = distanceSquared;
                    nearest = building;
                }
            }

            return nearest;
        }


        // walls as obstacles (BuildingCollision does the work)
        public bool IsWallBetween(Vector2 from, Vector2 to)
        {
            return this.collision.IsWallBetween(from, to);
        }

        public bool RaycastWalls(Vector2 origin, Vector2 direction, float maxDistance, out float distance)
        {
            return this.collision.RaycastWalls(origin, direction, maxDistance, out distance);
        }

        public void PushOutOfWalls(Character character)
        {
            this.collision.PushOutOfWalls(character);
        }


        // drawing (call inside a SpriteBatch that already has the camera transform)
        public void Draw(SpriteBatch sb, Texture2D pixel)
        {
            this.renderer.Draw(sb, pixel);
        }
    }
}
