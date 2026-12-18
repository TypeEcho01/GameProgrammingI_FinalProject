using System;

using GameProgrammingI_FinalProject.Util;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

using System.Collections.Generic;

namespace GameProgrammingI_FinalProject
{
    /// <summary>
    /// The military camp in the middle of the map: the player's spawn, the helicopter landing pad and,
    /// later, the evac zone survivors are led to. Purely decorative for now. GameWorld owns and draws it.
    /// </summary>
    public class Camp
    {
        private readonly List<Rectangle> keepOut = new List<Rectangle>();
        private readonly List<CampGate> gates = new List<CampGate>();

        public sealed class CampGate
        {
            public Rectangle Bounds { get; }
            public float Health { get; private set; } = 350f;
            public float MaxHealth => 350f;
            public bool IsDestroyed => Health <= 0f;
            public CampGate(Rectangle bounds) { Bounds = bounds; }
            public void Damage(float amount) { if (!IsDestroyed) Health = Math.Max(0f, Health - amount); }
            public void Repair() { Health = MaxHealth; }
        }

        public IReadOnlyList<CampGate> Gates => this.gates;
        public const int Size = 640;
        private const float GateWidth = 130f;

        public Rectangle Zone { get; private set; }
        public Vector2 Center => new Vector2(this.Zone.Center.X, this.Zone.Center.Y);
        public IReadOnlyList<Rectangle> CollisionRects => this.keepOut;
        public IReadOnlyList<Rectangle> NavigationRects
        {
            get
            {
                List<Rectangle> result = new List<Rectangle>();
                foreach (Rectangle rect in this.keepOut)
                    if (!this.IsGate(rect)) result.Add(rect);
                return result;
            }
        }

        public Camp(Point center)
        {
            this.Zone = new Rectangle(center.X - (Size / 2), center.Y - (Size / 2), Size, Size);

            // where the tents and crate piles are drawn (same positions as in Draw), so survivors don't stand on them
            int cx = center.X;
            int cy = center.Y;

            this.keepOut.Add(new Rectangle((cx - 270), (cy - 255), 140, 90));
            this.keepOut.Add(new Rectangle((cx + 130), (cy - 255), 140, 90));
            this.keepOut.Add(new Rectangle((cx - 270), (cy + 165), 140, 90));
            this.keepOut.Add(new Rectangle((cx + 130), (cy + 165), 140, 90));
            this.keepOut.Add(new Rectangle((cx + 205), (cy - 60),  56,  54));
            this.keepOut.Add(new Rectangle((cx - 250), (cy + 30),  26,  56));

            // Sandbag rows are solid cover, not decoration.
            this.keepOut.Add(new Rectangle(cx - 125, cy - 286, 50, 16));
            this.keepOut.Add(new Rectangle(cx + 75,  cy - 286, 50, 16));
            this.keepOut.Add(new Rectangle(cx - 125, cy + 270, 50, 16));
            this.keepOut.Add(new Rectangle(cx + 75,  cy + 270, 50, 16));
            this.keepOut.Add(new Rectangle(cx - 286, cy - 125, 16, 50));
            this.keepOut.Add(new Rectangle(cx - 286, cy + 75,  16, 50));
            this.keepOut.Add(new Rectangle(cx + 270, cy - 125, 16, 50));
            this.keepOut.Add(new Rectangle(cx + 270, cy + 75,  16, 50));

            // The chain-link fence is solid except for the four visible gates.
            Rectangle fence = this.Zone;
            fence.Inflate(-16, -16);
            int halfGap = (int)(GateWidth / 2f);
            int thickness = 8;
            this.keepOut.Add(new Rectangle(fence.Left, fence.Top - (thickness / 2), fence.Center.X - halfGap - fence.Left, thickness));
            this.keepOut.Add(new Rectangle(fence.Center.X + halfGap, fence.Top - (thickness / 2), fence.Right - (fence.Center.X + halfGap), thickness));
            this.keepOut.Add(new Rectangle(fence.Left, fence.Bottom - (thickness / 2), fence.Center.X - halfGap - fence.Left, thickness));
            this.keepOut.Add(new Rectangle(fence.Center.X + halfGap, fence.Bottom - (thickness / 2), fence.Right - (fence.Center.X + halfGap), thickness));
            this.keepOut.Add(new Rectangle(fence.Left - (thickness / 2), fence.Top, thickness, fence.Center.Y - halfGap - fence.Top));
            this.keepOut.Add(new Rectangle(fence.Left - (thickness / 2), fence.Center.Y + halfGap, thickness, fence.Bottom - (fence.Center.Y + halfGap)));
            this.keepOut.Add(new Rectangle(fence.Right - (thickness / 2), fence.Top, thickness, fence.Center.Y - halfGap - fence.Top));
            this.keepOut.Add(new Rectangle(fence.Right - (thickness / 2), fence.Center.Y + halfGap, thickness, fence.Bottom - (fence.Center.Y + halfGap)));

            // Four independent blast gates occupy the visual openings. They are collision
            // barriers for zombies only; humans can walk through them freely.
            this.AddGate(new Rectangle(fence.Center.X - halfGap, fence.Top - 5, (int)GateWidth, 10));
            this.AddGate(new Rectangle(fence.Center.X - halfGap, fence.Bottom - 5, (int)GateWidth, 10));
            this.AddGate(new Rectangle(fence.Left - 5, fence.Center.Y - halfGap, 10, (int)GateWidth));
            this.AddGate(new Rectangle(fence.Right - 5, fence.Center.Y - halfGap, 10, (int)GateWidth));
        }

        private void AddGate(Rectangle bounds)
        {
            CampGate gate = new CampGate(bounds);
            this.gates.Add(gate);
            this.keepOut.Add(bounds);
        }

        public void ResetGates()
        {
            foreach (CampGate gate in this.gates)
            {
                gate.Repair();
                if (!this.keepOut.Contains(gate.Bounds)) this.keepOut.Add(gate.Bounds);
            }
        }

        public bool IsGate(Rectangle rect)
        {
            foreach (CampGate gate in this.gates)
                if (gate.Bounds == rect) return true;
            return false;
        }

        public bool DamageGateNear(Vector2 location, float damage, float reach)
        {
            foreach (CampGate gate in this.gates)
            {
                if (gate.IsDestroyed) continue;
                Rectangle area = gate.Bounds;
                area.Inflate((int)reach, (int)reach);
                if (area.Contains(location.ToPoint()))
                {
                    gate.Damage(damage);
                    if (gate.IsDestroyed) this.keepOut.Remove(gate.Bounds);
                    return true;
                }
            }
            return false;
        }

        public bool Contains(Vector2 point)
        {
            return this.Zone.Contains(point.ToPoint());
        }

        /// <summary>True if the point is in the camp or within margin pixels of it.</summary>
        public bool IsNear(Vector2 point, int margin)
        {
            Rectangle area = this.Zone;
            area.Inflate(margin, margin);
            return area.Contains(point.ToPoint());
        }

        public void Draw(SpriteBatch sb, Texture2D pixel, Texture2D disc)
        {
            Vector2 c = this.Center;
            int cx = (int)c.X;
            int cy = (int)c.Y;

            // trampled dirt
            Shapes.DrawRect(sb, pixel, this.Zone, new Color(88, 80, 60));
            Rectangle ground = this.Zone;
            ground.Inflate(-10, -10);
            Shapes.DrawRect(sb, pixel, ground, new Color(102, 93, 70));

            // helipad: painted ring, concrete, then the H
            DrawDisc(sb, disc, c, 252f, new Color(235, 235, 235));
            DrawDisc(sb, disc, c, 236f, new Color(74, 78, 84));
            Color paint = new Color(235, 235, 235);
            Shapes.DrawRect(sb, pixel, new Rectangle(cx - 42, cy - 55, 16, 110), paint);
            Shapes.DrawRect(sb, pixel, new Rectangle(cx + 26, cy - 55, 16, 110), paint);
            Shapes.DrawRect(sb, pixel, new Rectangle(cx - 34, cy - 8, 68, 16), paint);

            // tents in the four corners (top-right is the medical tent)
            Color canvas = new Color(78, 96, 52);
            Color canvasEdge = new Color(48, 60, 32);
            DrawTent(sb, pixel, new Rectangle(cx - 270, cy - 255, 140, 90), canvas, canvasEdge, false);
            DrawTent(sb, pixel, new Rectangle(cx + 130, cy - 255, 140, 90), new Color(205, 210, 205), new Color(140, 145, 140), true);
            DrawTent(sb, pixel, new Rectangle(cx - 270, cy + 165, 140, 90), canvas, canvasEdge, false);
            DrawTent(sb, pixel, new Rectangle(cx + 130, cy + 165, 140, 90), canvas, canvasEdge, false);

            // supply crates
            DrawCrate(sb, pixel, cx + 205, cy - 60);
            DrawCrate(sb, pixel, cx + 235, cy - 60);
            DrawCrate(sb, pixel, cx + 220, cy - 32);
            DrawCrate(sb, pixel, cx - 250, cy + 30);
            DrawCrate(sb, pixel, cx - 250, cy + 60);

            // chain-link fence with a gate in the middle of each side
            Rectangle fence = this.Zone;
            fence.Inflate(-16, -16);
            Vector2 topLeft = new Vector2(fence.Left, fence.Top);
            Vector2 topRight = new Vector2(fence.Right, fence.Top);
            Vector2 bottomRight = new Vector2(fence.Right, fence.Bottom);
            Vector2 bottomLeft = new Vector2(fence.Left, fence.Bottom);
            DrawFence(sb, pixel, topLeft, topRight);
            DrawFence(sb, pixel, topRight, bottomRight);
            DrawFence(sb, pixel, bottomRight, bottomLeft);
            DrawFence(sb, pixel, bottomLeft, topLeft);

            foreach (CampGate gate in this.gates)
            {
                if (gate.IsDestroyed) continue;
                Rectangle b = gate.Bounds;
                Color gateColor = (gate.Health < gate.MaxHealth * 0.35f) ? Color.OrangeRed : new Color(210, 180, 95);
                Shapes.DrawRect(sb, pixel, b, gateColor);
                Shapes.DrawRect(sb, pixel, new Rectangle(b.X + 3, b.Y + 3, Math.Max(1, b.Width - 6), Math.Max(1, b.Height - 6)), new Color(90, 75, 48));
                float ratio = gate.Health / gate.MaxHealth;
                Rectangle health = b.Width > b.Height
                    ? new Rectangle(b.X, b.Y - 9, (int)(b.Width * ratio), 4)
                    : new Rectangle(b.X - 9, b.Y, 4, (int)(b.Height * ratio));
                Shapes.DrawRect(sb, pixel, health, Color.LimeGreen);
            }

            // sandbags flanking each gate
            DrawSandbags(sb, pixel, new Rectangle(cx - 125, fence.Top + 18, 50, 16));
            DrawSandbags(sb, pixel, new Rectangle(cx + 75, fence.Top + 18, 50, 16));
            DrawSandbags(sb, pixel, new Rectangle(cx - 125, fence.Bottom - 34, 50, 16));
            DrawSandbags(sb, pixel, new Rectangle(cx + 75, fence.Bottom - 34, 50, 16));
            DrawSandbags(sb, pixel, new Rectangle(fence.Left + 18, cy - 125, 16, 50));
            DrawSandbags(sb, pixel, new Rectangle(fence.Left + 18, cy + 75, 16, 50));
            DrawSandbags(sb, pixel, new Rectangle(fence.Right - 34, cy - 125, 16, 50));
            DrawSandbags(sb, pixel, new Rectangle(fence.Right - 34, cy + 75, 16, 50));

            // floodlights at the corners
            DrawFloodlight(sb, disc, topLeft + new Vector2(24f, 24f));
            DrawFloodlight(sb, disc, topRight + new Vector2(-24f, 24f));
            DrawFloodlight(sb, disc, bottomRight + new Vector2(-24f, -24f));
            DrawFloodlight(sb, disc, bottomLeft + new Vector2(24f, -24f));
        }

        // drawing helpers
        private static void DrawDisc(SpriteBatch sb, Texture2D disc, Vector2 center, float diameter, Color color)
        {
            Vector2 origin = new Vector2(Shapes.CircleSize / 2f, Shapes.CircleSize / 2f);
            sb.Draw(disc, center, null, color, 0f, origin, diameter / Shapes.CircleSize, SpriteEffects.None, 0f);
        }

        private static void DrawTent(SpriteBatch sb, Texture2D pixel, Rectangle tent, Color body, Color edge, bool medical)
        {
            Shapes.DrawRect(sb, pixel, tent, edge);
            Rectangle fill = tent;
            fill.Inflate(-3, -3);
            Shapes.DrawRect(sb, pixel, fill, body);

            // ridge line along the length
            Shapes.DrawRect(sb, pixel, new Rectangle(tent.X + 3, tent.Center.Y - 1, tent.Width - 6, 3), edge);

            if (medical)
            {
                Color red = new Color(190, 40, 40);
                Shapes.DrawRect(sb, pixel, new Rectangle(tent.Center.X - 4, tent.Center.Y - 16, 8, 32), red);
                Shapes.DrawRect(sb, pixel, new Rectangle(tent.Center.X - 16, tent.Center.Y - 4, 32, 8), red);
            }
            else
            {
                Shapes.DrawRect(sb, pixel, new Rectangle(tent.Center.X - 12, tent.Bottom - 16, 24, 13), edge);   // door flap
            }
        }

        private static void DrawCrate(SpriteBatch sb, Texture2D pixel, int x, int y)
        {
            Shapes.DrawRect(sb, pixel, new Rectangle(x, y, 26, 26), new Color(86, 60, 34));
            Shapes.DrawRect(sb, pixel, new Rectangle(x + 3, y + 3, 20, 20), new Color(128, 92, 52));
        }

        private static void DrawSandbags(SpriteBatch sb, Texture2D pixel, Rectangle area)
        {
            Shapes.DrawRect(sb, pixel, area, new Color(178, 152, 102));

            // stitch lines so it reads as a row of bags
            Color seam = new Color(130, 108, 70);
            if (area.Width >= area.Height)
            {
                for (int x = area.X + 12; x < area.Right - 4; x += 12)
                {
                    Shapes.DrawRect(sb, pixel, new Rectangle(x, area.Y, 1, area.Height), seam);
                }
            }
            else
            {
                for (int y = area.Y + 12; y < area.Bottom - 4; y += 12)
                {
                    Shapes.DrawRect(sb, pixel, new Rectangle(area.X, y, area.Width, 1), seam);
                }
            }
        }

        private static void DrawFence(SpriteBatch sb, Texture2D pixel, Vector2 a, Vector2 b)
        {
            Vector2 edge = (b - a);
            float length = edge.Length();
            Vector2 direction = (edge / length);
            float half = ((length - GateWidth) / 2f);

            // two pieces with the gate gap between them
            DrawFenceSegment(sb, pixel, a, a + (direction * half));
            DrawFenceSegment(sb, pixel, b - (direction * half), b);
        }

        private static void DrawFenceSegment(SpriteBatch sb, Texture2D pixel, Vector2 a, Vector2 b)
        {
            Shapes.DrawLine(sb, pixel, a, b, new Color(170, 175, 180), 2f);

            Vector2 edge = (b - a);
            float length = edge.Length();
            Vector2 direction = (edge / length);

            for (float distance = 0f; distance < length; distance += 40f)
            {
                DrawPost(sb, pixel, a + (direction * distance));
            }
            DrawPost(sb, pixel, b);
        }

        private static void DrawPost(SpriteBatch sb, Texture2D pixel, Vector2 point)
        {
            Shapes.DrawRect(sb, pixel, new Rectangle((int)point.X - 3, (int)point.Y - 3, 6, 6), new Color(215, 215, 220));
        }

        private static void DrawFloodlight(SpriteBatch sb, Texture2D disc, Vector2 point)
        {
            DrawDisc(sb, disc, point, 130f, new Color(255, 235, 160) * 0.10f);      // soft glow
            DrawDisc(sb, disc, point, 14f, new Color(60, 60, 66));                  // pole
            DrawDisc(sb, disc, point, 7f, new Color(255, 240, 170));                // lamp
        }

        /// <summary>A random spot inside the camp that isn't on the helipad, a tent or a crate.</summary>
        public Vector2 RandomRestPoint(Random random)
        {
            Rectangle area = this.Zone;
            area.Inflate(-90, -90);

            for (int attempt = 0; attempt < 50; attempt++)
            {
                Vector2 point = new Vector2(random.Next(area.Left, area.Right), random.Next(area.Top, area.Bottom));

                if (Vector2.Distance(point, this.Center) < 150f)
                {
                    continue;       // keep the helipad clear
                }

                bool blocked = false;
                foreach (Rectangle rect in this.keepOut)
                {
                    Rectangle padded = rect;
                    padded.Inflate(20, 20);
                    if (padded.Contains(point.ToPoint()))
                    {
                        blocked = true;
                        break;
                    }
                }

                if (!blocked)
                {
                    return point;
                }
            }

            return (this.Center + new Vector2(0f, 120f - (Size / 2f)));
        }
    }
}