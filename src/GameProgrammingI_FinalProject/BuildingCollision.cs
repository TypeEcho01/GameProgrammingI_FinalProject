using System;
using System.Collections.Generic;

using GameProgrammingI_FinalProject.Sprites;
using Microsoft.Xna.Framework;

namespace GameProgrammingI_FinalProject
{
    /// <summary>
    /// Walls as obstacles: collision against circular characters, line-of-sight checks, hitscan rays
    /// and the rectangle geometry behind them. It reads the buildings, it never changes them.
    /// </summary>
    public class BuildingCollision
    {
        private readonly IReadOnlyList<Building> buildings;
        private readonly Camp camp;

        public BuildingCollision(IReadOnlyList<Building> buildings, Camp camp)
        {
            this.buildings = buildings ?? throw new ArgumentNullException(nameof(buildings));
            this.camp = camp ?? throw new ArgumentNullException(nameof(camp));
        }

        private IEnumerable<Rectangle> AllWalls()
        {
            foreach (Building building in this.buildings)
            {
                foreach (Rectangle wall in building.Walls)
                {
                    yield return wall;
                }
            }

            foreach (Rectangle obstacle in this.camp.CollisionRects)
            {
                yield return obstacle;
            }
        }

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

            foreach (Rectangle wall in this.AllWalls())
            {
                if (box.Intersects(wall) && RayHitsRect(from, direction, wall, out float distance) && distance < length)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The nearest wall a ray hits closer than maxDistance (for hitscan shots).</summary>
        public bool RaycastWalls(Vector2 origin, Vector2 direction, float maxDistance, out float distance)
        {
            distance = maxDistance;
            bool hit = false;

            // Camp props, sandbags and fences stop bodies, not bullets. Only building
            // walls/closed doors block weapon line-of-fire.
            foreach (Building building in this.buildings)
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
            foreach (Rectangle wall in this.AllWalls())
            {
                if (!character.IsZombieRole && this.camp.IsGate(wall))
                {
                    continue;
                }

                Rectangle near = wall;
                near.Inflate((int)character.Radius + 2, (int)character.Radius + 2);
                if (!near.Contains(character.Location.ToPoint()))
                {
                    continue;
                }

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


        // geometry helpers
        public static float DistanceToRect(Vector2 point, Rectangle rect)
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
