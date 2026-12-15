using System;
using System.Collections.Generic;

using Microsoft.Xna.Framework;

namespace GameProgrammingI_FinalProject
{
    /// <summary>
    /// A coarse grid over the map for pathfinding (A*). Cells touching a wall are blocked, so a
    /// closed door is a wall and an open door is a gap. Rebuild() after any door opens.
    /// </summary>
    public class NavGrid
    {
        public const int CellSize = 20;
        private const int Clearance = 8;            // cells this close to a wall count as blocked
        private const int MaxExpansions = 8000;     // give up on unreachable targets instead of searching the whole map

        private readonly int cols;
        private readonly int rows;
        private readonly bool[] blocked;

        // A* scratch space, reused every search (the game is single-threaded)
        private readonly float[] gScore;
        private readonly int[] cameFrom;
        private readonly int[] openStamp;
        private readonly int[] closedStamp;
        private int stamp;
        private readonly PriorityQueue<int, float> open = new PriorityQueue<int, float>();
        private readonly List<int> cells = new List<int>();

        public NavGrid(int mapWidth, int mapHeight)
        {
            this.cols = (mapWidth / CellSize) + 1;
            this.rows = (mapHeight / CellSize) + 1;

            int count = (this.cols * this.rows);
            this.blocked = new bool[count];
            this.gScore = new float[count];
            this.cameFrom = new int[count];
            this.openStamp = new int[count];
            this.closedStamp = new int[count];
        }

        public void Rebuild(IReadOnlyList<Building> buildings, IReadOnlyList<Rectangle> extraObstacles)
        {
            Array.Clear(this.blocked, 0, this.blocked.Length);

            foreach (Building building in buildings)
            {
                foreach (Rectangle wall in building.Walls)
                {
                    this.MarkBlocked(wall);
                }
            }

            if (extraObstacles != null)
            {
                foreach (Rectangle obstacle in extraObstacles)
                {
                    this.MarkBlocked(obstacle);
                }
            }
        }

        private void MarkBlocked(Rectangle obstacle)
        {
            int x0 = (Math.Max(0, obstacle.Left - Clearance) / CellSize);
            int x1 = Math.Min(this.cols - 1, (obstacle.Right + Clearance - 1) / CellSize);
            int y0 = (Math.Max(0, obstacle.Top - Clearance) / CellSize);
            int y1 = Math.Min(this.rows - 1, (obstacle.Bottom + Clearance - 1) / CellSize);

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    this.blocked[(y * this.cols) + x] = true;
                }
            }
        }

        /// <summary>
        /// Finds a route and fills result with waypoints to walk through, in order.
        /// Returns false if there's no route (e.g. the target is inside a closed building).
        /// </summary>
        public bool FindPath(Vector2 from, Vector2 to, List<Vector2> result)
        {
            result.Clear();

            int start = this.NearestFree(this.CellOf(from));
            int goal = this.NearestFree(this.CellOf(to));
            if (start < 0 || goal < 0)
            {
                return false;
            }

            if (start == goal)
            {
                result.Add(to);
                return true;
            }

            this.stamp++;
            this.open.Clear();

            this.gScore[start] = 0f;
            this.cameFrom[start] = -1;
            this.openStamp[start] = this.stamp;
            this.open.Enqueue(start, this.Heuristic(start, goal));

            int found = -1;
            int expansions = 0;

            while (this.open.TryDequeue(out int current, out float priority))
            {
                if (this.closedStamp[current] == this.stamp)
                {
                    continue;
                }
                this.closedStamp[current] = this.stamp;

                if (current == goal)
                {
                    found = current;
                    break;
                }

                expansions++;
                if (expansions > MaxExpansions)
                {
                    break;
                }

                int cx = (current % this.cols);
                int cy = (current / this.cols);

                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0)
                        {
                            continue;
                        }

                        int nx = (cx + dx);
                        int ny = (cy + dy);
                        if (nx < 0 || ny < 0 || nx >= this.cols || ny >= this.rows)
                        {
                            continue;
                        }

                        int n = ((ny * this.cols) + nx);
                        if (this.blocked[n] || this.closedStamp[n] == this.stamp)
                        {
                            continue;
                        }

                        bool diagonal = (dx != 0 && dy != 0);
                        if (diagonal && (this.blocked[(cy * this.cols) + nx] || this.blocked[(ny * this.cols) + cx]))
                        {
                            continue;       // don't cut corners
                        }

                        float tentative = (this.gScore[current] + (diagonal ? 1.4142f : 1f));
                        if (this.openStamp[n] != this.stamp || tentative < this.gScore[n])
                        {
                            this.openStamp[n] = this.stamp;
                            this.gScore[n] = tentative;
                            this.cameFrom[n] = current;
                            this.open.Enqueue(n, tentative + this.Heuristic(n, goal));
                        }
                    }
                }
            }

            if (found < 0)
            {
                return false;
            }

            // walk back from the goal, then flip into start-to-goal order
            this.cells.Clear();
            for (int c = found; c != -1; c = this.cameFrom[c])
            {
                this.cells.Add(c);
            }
            this.cells.Reverse();

            // smoothing: from each point, jump to the farthest cell still in a clear straight line
            Vector2 anchor = from;
            int i = 0;
            while (i < this.cells.Count)
            {
                int farthest = i;
                for (int j = this.cells.Count - 1; j > i; j--)
                {
                    if (this.HasLineOfSight(anchor, this.CenterOf(this.cells[j])))
                    {
                        farthest = j;
                        break;
                    }
                }

                Vector2 point = this.CenterOf(this.cells[farthest]);
                result.Add(point);
                anchor = point;
                i = (farthest + 1);
            }

            return true;
        }

        private bool HasLineOfSight(Vector2 a, Vector2 b)
        {
            Vector2 delta = (b - a);
            int steps = ((int)(delta.Length() / 8f) + 1);

            for (int i = 1; i <= steps; i++)
            {
                Vector2 point = (a + (delta * (i / (float)steps)));
                if (this.blocked[this.CellOf(point)])
                {
                    return false;
                }
            }

            return true;
        }

        private int CellOf(Vector2 point)
        {
            int x = MathHelper.Clamp((int)(point.X / CellSize), 0, this.cols - 1);
            int y = MathHelper.Clamp((int)(point.Y / CellSize), 0, this.rows - 1);
            return ((y * this.cols) + x);
        }

        private Vector2 CenterOf(int cell)
        {
            return new Vector2(((cell % this.cols) + 0.5f) * CellSize, ((cell / this.cols) + 0.5f) * CellSize);
        }

        /// <summary>The cell itself if it's open, otherwise the first open cell found in a few rings around it.</summary>
        private int NearestFree(int cell)
        {
            if (!this.blocked[cell])
            {
                return cell;
            }

            int cx = (cell % this.cols);
            int cy = (cell / this.cols);

            for (int radius = 1; radius <= 4; radius++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
                        {
                            continue;
                        }

                        int nx = (cx + dx);
                        int ny = (cy + dy);
                        if (nx < 0 || ny < 0 || nx >= this.cols || ny >= this.rows)
                        {
                            continue;
                        }

                        int candidate = ((ny * this.cols) + nx);
                        if (!this.blocked[candidate])
                        {
                            return candidate;
                        }
                    }
                }
            }

            return -1;
        }

        private float Heuristic(int a, int b)
        {
            int dx = Math.Abs((a % this.cols) - (b % this.cols));
            int dy = Math.Abs((a / this.cols) - (b / this.cols));
            return ((dx + dy) + ((1.4142f - 2f) * Math.Min(dx, dy)));
        }
    }
}