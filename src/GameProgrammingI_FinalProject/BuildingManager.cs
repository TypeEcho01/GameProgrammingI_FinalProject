using System;
using System.Collections.Generic;

using GameProgrammingI_FinalProject.Sprites;
using GameProgrammingI_FinalProject.Util;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GameProgrammingI_FinalProject
{
    /// <summary>
    /// Everything about the buildings: generating them (with their guaranteed outcomes), the boarded-up
    /// doors and the hold-to-open interaction, walls as obstacles (collision, line-of-sight) and drawing.
    /// It never spawns anything: when a door is opened it raises DoorOpened and the world decides what happens.
    /// </summary>
    public class BuildingManager
    {
        // tuning
        private const float DoorReach = 50f;            // how close the player must be to a door to open it
        private const float SearchTime = 3f;            // seconds holding E to open a door

        private struct OutcomeRule
        {
            public int Count;           // how many buildings are guaranteed to have this outcome
            public int MinGroup;        // group size is rolled between these (inclusive)
            public int MaxGroup;

            public OutcomeRule(int count, int minGroup, int maxGroup)
            {
                this.Count = count;
                this.MinGroup = minGroup;
                this.MaxGroup = maxGroup;
            }
        }

        // The number of buildings is the sum of the Count column.
        private static readonly Dictionary<SearchOutcome, OutcomeRule> OutcomeRules = new()
        {
            { SearchOutcome.Nothing,   new OutcomeRule(6, 0, 0) },
            { SearchOutcome.Survivors, new OutcomeRule(8, 1, 3) },
            { SearchOutcome.Zombies,   new OutcomeRule(6, 2, 5) },
        };


        private readonly Random random;
        private readonly Rectangle mapBounds;

        public readonly List<Building> All = new List<Building>();
        public NavGrid Nav { get; }

        public Building DoorTarget { get; private set; }    // closed door the player is close enough to open, or null
        public float SearchProgress { get; private set; }   // 0 to 1
        public int TotalSurvivors { get; private set; }     // how many survivors the outcomes hide in total

        /// <summary>Raised when a door finishes opening; the building's outcome is what's inside.</summary>
        public event Action<Building> DoorOpened;

        public int Count => this.All.Count;

        public int SearchedCount
        {
            get
            {
                int count = 0;
                foreach (Building building in this.All)
                {
                    if (building.Searched)
                    {
                        count++;
                    }
                }
                return count;
            }
        }


        public BuildingManager(Random random, Rectangle mapBounds)
        {
            this.random = random;
            this.mapBounds = mapBounds;
            this.Nav = new NavGrid(mapBounds.Width, mapBounds.Height);
        }


        // setup
        /// <param name="keepClear">an area no building may touch (the camp, plus a margin)</param>
        public void Generate(Rectangle keepClear)
        {
            this.All.Clear();
            this.DoorTarget = null;
            this.SearchProgress = 0f;
            this.TotalSurvivors = 0;

            // 1. one plan (outcome + group size) per building, straight from the rules, then shuffled
            List<KeyValuePair<SearchOutcome, int>> plans = new List<KeyValuePair<SearchOutcome, int>>();
            foreach (KeyValuePair<SearchOutcome, OutcomeRule> rule in OutcomeRules)
            {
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
                foreach (Building other in this.All)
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
                this.All.Add(new Building(area, (DoorSide)this.random.Next(4), plan.Key, plan.Value));

                if (plan.Key == SearchOutcome.Survivors)
                {
                    this.TotalSurvivors += plan.Value;
                }

                planIndex++;
            }

            this.Nav.Rebuild(this.All);
        }


        // doors
        public void Update(float dt, Vector2 playerLocation, bool playerAlive, bool interactHeld)
        {
            Building nearest = null;
            float nearestDistance = DoorReach;

            if (playerAlive)
            {
                foreach (Building building in this.All)
                {
                    if (building.DoorOpen)
                    {
                        continue;
                    }

                    float distance = DistanceToRect(playerLocation, building.DoorRect);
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
                this.SearchProgress += (dt / SearchTime);

                if (this.SearchProgress >= 1f)
                {
                    nearest.OpenDoor();
                    nearest.Searched = true;
                    this.Nav.Rebuild(this.All);         // the open door is now a gap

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

            foreach (Building building in this.All)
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

            foreach (Building building in this.All)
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


        // walls as obstacles
        /// <summary>True if any wall (or closed door) crosses the straight line between two points.</summary>
        public bool IsWallBetween(Vector2 from, Vector2 to)
        {
            Vector2 delta = (to - from);
            float length = delta.Length();
            if (length < 0.001f)
            {
                return false;
            }

            Vector2 direction = (delta / length);
            Rectangle box = SegmentBox(from, to);

            foreach (Building building in this.All)
            {
                if (!box.Intersects(building.Bounds))
                {
                    continue;
                }

                foreach (Rectangle wall in building.Walls)
                {
                    if (RayHitsRect(from, direction, wall, out float distance) && distance < length)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>The nearest wall a ray hits closer than maxDistance (for hitscan shots).</summary>
        public bool RaycastWalls(Vector2 origin, Vector2 direction, float maxDistance, out float distance)
        {
            distance = maxDistance;
            bool hit = false;

            foreach (Building building in this.All)
            {
                foreach (Rectangle wall in building.Walls)
                {
                    if (RayHitsRect(origin, direction, wall, out float wallDistance) && wallDistance < distance)
                    {
                        distance = wallDistance;
                        hit = true;
                    }
                }
            }

            return hit;
        }

        /// <summary>Pushes a circular character out of any wall it overlaps. Call after moving it.</summary>
        public void PushOutOfWalls(Character character)
        {
            foreach (Building building in this.All)
            {
                // cheap rejection: skip buildings the character isn't near
                Rectangle near = building.Bounds;
                near.Inflate((int)character.Radius + 2, (int)character.Radius + 2);
                if (!near.Contains(character.Location.ToPoint()))
                {
                    continue;
                }

                foreach (Rectangle wall in building.Walls)
                {
                    Vector2 location = character.Location;
                    Vector2 closest = new Vector2
                    (
                        x: MathHelper.Clamp(location.X, wall.Left, wall.Right),
                        y: MathHelper.Clamp(location.Y, wall.Top, wall.Bottom)
                    );

                    Vector2 delta = (location - closest);
                    float distanceSquared = delta.LengthSquared();

                    if (distanceSquared >= (character.Radius * character.Radius))
                    {
                        continue;
                    }

                    if (distanceSquared > 0.0001f)
                    {
                        float distance = (float)Math.Sqrt(distanceSquared);
                        character.Location = location + ((delta / distance) * (character.Radius - distance));
                    }
                    else
                    {
                        // center is inside the wall: leave through the nearest side
                        float left = location.X - wall.Left;
                        float right = wall.Right - location.X;
                        float top = location.Y - wall.Top;
                        float bottom = wall.Bottom - location.Y;
                        float nearest = Math.Min(Math.Min(left, right), Math.Min(top, bottom));

                        if (nearest == left) { character.Location = new Vector2(wall.Left - character.Radius, location.Y); }
                        else if (nearest == right) { character.Location = new Vector2(wall.Right + character.Radius, location.Y); }
                        else if (nearest == top) { character.Location = new Vector2(location.X, wall.Top - character.Radius); }
                        else { character.Location = new Vector2(location.X, wall.Bottom + character.Radius); }
                    }
                }
            }
        }


        // drawing (call inside a SpriteBatch that already has the camera transform)
        public void Draw(SpriteBatch sb, Texture2D pixel)
        {
            // floor first, then walls
            foreach (Building building in this.All)
            {
                Color floor =
                (
                    (building.Searched)
                    ? (new Color(38, 42, 48))
                    : (new Color(62, 68, 80))
                );

                Shapes.DrawRect(sb, pixel, building.Interior, floor);

                foreach (Rectangle wall in building.Walls)
                {
                    if (wall == building.DoorRect)
                    {
                        // closed door: boarded-up wood
                        Shapes.DrawRect(sb, pixel, wall, new Color(139, 90, 43));

                        Rectangle plank = (wall.Width > wall.Height)
                            ? new Rectangle(wall.X, wall.Center.Y - 1, wall.Width, 2)
                            : new Rectangle(wall.Center.X - 1, wall.Y, 2, wall.Height);
                        Shapes.DrawRect(sb, pixel, plank, new Color(95, 60, 28));
                    }
                    else
                    {
                        Shapes.DrawRect(sb, pixel, wall, new Color(150, 155, 165));
                    }
                }
            }
        }


        // geometry helpers
        private static float DistanceToRect(Vector2 point, Rectangle rect)
        {
            float dx = Math.Max(Math.Max(rect.Left - point.X, 0f), point.X - rect.Right);
            float dy = Math.Max(Math.Max(rect.Top - point.Y, 0f), point.Y - rect.Bottom);
            return (float)Math.Sqrt((dx * dx) + (dy * dy));
        }

        private static Rectangle SegmentBox(Vector2 a, Vector2 b)
        {
            return new Rectangle((int)Math.Min(a.X, b.X), (int)Math.Min(a.Y, b.Y), (int)Math.Abs(b.X - a.X) + 1, (int)Math.Abs(b.Y - a.Y) + 1);
        }

        /// <summary>Ray vs. axis-aligned rectangle (the "slab" method). distance is how far along the ray it enters.</summary>
        private static bool RayHitsRect(Vector2 origin, Vector2 direction, Rectangle rect, out float distance)
        {
            float tMin = 0f;
            float tMax = float.MaxValue;
            distance = 0f;

            if (Math.Abs(direction.X) < 0.00001f)
            {
                if (origin.X < rect.Left || origin.X > rect.Right) { return false; }
            }
            else
            {
                float t1 = ((rect.Left - origin.X) / direction.X);
                float t2 = ((rect.Right - origin.X) / direction.X);
                tMin = Math.Max(tMin, Math.Min(t1, t2));
                tMax = Math.Min(tMax, Math.Max(t1, t2));
            }

            if (Math.Abs(direction.Y) < 0.00001f)
            {
                if (origin.Y < rect.Top || origin.Y > rect.Bottom) { return false; }
            }
            else
            {
                float t1 = ((rect.Top - origin.Y) / direction.Y);
                float t2 = ((rect.Bottom - origin.Y) / direction.Y);
                tMin = Math.Max(tMin, Math.Min(t1, t2));
                tMax = Math.Min(tMax, Math.Max(t1, t2));
            }

            if (tMin > tMax)
            {
                return false;
            }

            distance = tMin;
            return true;
        }
    }
}