using System;

using GameProgrammingI_FinalProject.Sprites;
using GameProgrammingI_FinalProject.Util;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GameProgrammingI_FinalProject
{
    /// <summary>
    /// On-screen text and the player's health bar. Drawn above everything else.
    /// </summary>
    public class Hud : DrawableGameComponent
    {
        private readonly GameWorld world;

        private SpriteBatch spriteBatch;
        private SpriteFont font;
        private Texture2D pixel;

        private static readonly Color BuildingWaypointColor = Color.Orange;
        private static readonly Color CampWaypointColor = Color.Cyan;
        private const float WaypointMargin = 60f;       // how far in from the screen edge the arrows sit
        private const float PixelsPerMeter = 16f;       // only used for the distance readout

        public GameState State { get; set; } = GameState.Title;
        public Campaign Campaign { get; set; }
        public int HoveredPerkIndex { get; set; } = -1;

        public Hud(Game game, GameWorld world) : base(game)
        {
            this.world = world;
            this.DrawOrder = 90;
        }

        protected override void LoadContent()
        {
            this.spriteBatch = new SpriteBatch(this.GraphicsDevice);
            this.font = this.Game.Content.Load<SpriteFont>("Arial");
            this.pixel = Shapes.Pixel(this.GraphicsDevice);

            base.LoadContent();
        }

        public override void Draw(GameTime gameTime)
        {
            Viewport viewport = this.GraphicsDevice.Viewport;

            this.spriteBatch.Begin();

            if (this.State == GameState.Title)
            {
                this.DrawTitleScreen(gameTime, viewport);
                this.spriteBatch.End();
                base.Draw(gameTime);
                return;
            }

            if (this.State == GameState.PerkSelect)
            {
                this.DrawPerkScreen(viewport);
                this.spriteBatch.End();
                base.Draw(gameTime);
                return;
            }

            this.DrawBlackout(viewport);
            this.DrawWaypoints(gameTime, viewport);
            this.DrawPickupLabels();
            this.DrawPerkHud(viewport);

            // top-left: compact, high-contrast mission and squad dashboard
            this.DrawRunStats(viewport);

            // evac countdown (top center)
            if (!this.world.IsGameOver && !this.world.MissionStarted)
            {
                this.DrawCentered("LEAVE THE CAMP TO START THE MISSION", viewport, 12f, Color.LightGreen);
            }
            else if (!this.world.IsGameOver)
            {
                TimeSpan left = TimeSpan.FromSeconds(Math.Ceiling(this.world.TimeLeft));

                // the colors follow the holdout length, so they still make sense if the mission length is tuned
                float holdoutTime = this.world.Settings.HoldoutTime;

                Color timerColor = Color.White;
                if (this.world.TimeLeft <= holdoutTime) { timerColor = Color.Red; }
                else if (this.world.TimeLeft <= (holdoutTime + 30f)) { timerColor = Color.Orange; }
                else if (this.world.TimeLeft <= (holdoutTime + 60f)) { timerColor = Color.Yellow; }

                this.DrawCentered(string.Format("EVAC IN {0:00}:{1:00}", (int)left.TotalMinutes, left.Seconds), viewport, 12f, timerColor);

                if (this.world.HoldoutActive)
                {
                    string message =
                    (
                        (this.world.Camp.Contains(this.world.Player.Location))
                        ? ("FINAL HOLDOUT: Survive!")
                        : ("FINAL HOLDOUT: Get to the camp!")
                    );

                    this.DrawCentered(message, viewport, 36f, Color.Red);
                }
            }

            // random event banner
            if (!this.world.IsGameOver && this.world.Events.Current != null)
            {
                this.DrawCentered(string.Format("EVENT: {0} ({1:0}s)", EventManager.NameOf(this.world.Events.Current.Value), Math.Ceiling(this.world.Events.TimeLeft)), viewport, 84f, Color.Orange);
            }

            // bottom-left: player health
            float ratio = (this.world.Player.MaxHealth > 0f) ? (this.world.Player.Health / this.world.Player.MaxHealth) : 0f;
            Rectangle bar = new Rectangle(16, viewport.Height - 34, 240, 18);

            Shapes.DrawRect(this.spriteBatch, this.pixel, bar, Color.Black * 0.6f);

            Shapes.DrawRect
            (
                this.spriteBatch, this.pixel,
                new Rectangle(bar.X, bar.Y, (int)(bar.Width * ratio), bar.Height),
                Color.Lerp(Color.Red, Color.LimeGreen, ratio)
            );

            this.spriteBatch.DrawString(this.font, "HP", new Vector2(bar.Right + 8, bar.Y), Color.White);

            if (this.world.Player.IsNormalStatus)
            {
                this.spriteBatch.DrawString(this.font, "Gun: " + this.world.Player.Weapon.Name, new Vector2(bar.Right + 48, bar.Y), Color.White);
            }

            this.DrawActivePowerUps(viewport);

            // controls hint
            this.spriteBatch.DrawString
            (
                this.font, "WASD: move   Mouse: aim   Hold LMB: shoot   Esc: pause   ~: debug",
                new Vector2(16f, viewport.Height - 56f), (Color.White * 0.6f)
            );

            // door prompt and progress bar (bottom center)
            if (this.world.DoorTarget != null)
            {
                string prompt = "Hold E to open door";
                Vector2 promptSize = this.font.MeasureString(prompt);
                float promptY = viewport.Height - 110f;
                this.spriteBatch.DrawString(this.font, prompt, new Vector2((viewport.Width - promptSize.X) / 2f, promptY), Color.White);

                Rectangle searchBar = new Rectangle((viewport.Width / 2) - 100, ((int)(promptY) + 28), 200, 14);
                Shapes.DrawRect(this.spriteBatch, this.pixel, searchBar, Color.Black * 0.6f);
                Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(searchBar.X, searchBar.Y, (int)(searchBar.Width * this.world.SearchProgress), searchBar.Height), Color.Gold);
            }

            // "Survivor found!" / "Nothing here..."
            if (this.world.NoticeTimer > 0f)
            {
                this.DrawCentered(this.world.Notice, viewport, 108f, this.world.NoticeColor);
            }

            if (this.world.IsGameOver)
            {
                this.DrawResults(viewport);
            }

            if (this.State == GameState.Paused)
            {
                this.DrawPauseScreen(viewport);
            }

            this.spriteBatch.End();

            base.Draw(gameTime);
        }


        /// <summary>Readable combat and squad counters, grouped into a persistent dashboard.</summary>
        private void DrawRunStats(Viewport viewport)
        {
            int panelX = 12;
            int panelY = 12;
            int panelWidth = 440;
            int panelHeight = 94;
            Rectangle panel = new Rectangle(panelX, panelY, panelWidth, panelHeight);

            Shapes.DrawRect(this.spriteBatch, this.pixel, panel, Color.Black * 0.78f);
            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(panel.X, panel.Y, panel.Width, 3), Color.LimeGreen);

            string heading = string.Format("MISSION {0}", this.world.Settings.MissionNumber);
            this.spriteBatch.DrawString(this.font, heading, new Vector2(panel.X + 9, panel.Y + 7), Color.White, 0f, Vector2.Zero, 0.9f, SpriteEffects.None, 0f);

            int following = this.world.SurvivorsFollowing + this.world.RecruitsFollowing;
            int tileWidth = 102;
            int tileHeight = 39;
            int startX = panel.X + 8;
            int rowY = panel.Y + 29;
            int stepX = 106;

            // Immediate combat/squad information stays prominent.
            this.DrawStatTile(startX + (0 * stepX), rowY, tileWidth, tileHeight, "KILLS", this.world.Kills.ToString(), Color.Gold);
            this.DrawStatTile(startX + (1 * stepX), rowY, tileWidth, tileHeight, "SOLDIERS", this.world.GuardsAlive + "/8", this.world.GuardsAlive <= 2 ? Color.OrangeRed : Color.LightGreen);
            this.DrawStatTile(startX + (2 * stepX), rowY, tileWidth, tileHeight, "FOLLOWING", following.ToString(), Color.LightGreen,
                string.Format("S:{0} R:{1}", this.world.SurvivorsFollowing, this.world.RecruitsFollowing));
            this.DrawStatTile(startX + (3 * stepX), rowY, tileWidth, tileHeight, "RESCUED", this.world.SurvivorsRescued.ToString(), Color.Cyan);

            // Secondary mission bookkeeping is deliberately smaller and visually quieter.
            float gateHealth = 0f;
            float gateMaximum = 0f;
            foreach (Camp.CampGate gate in this.world.Camp.Gates)
            {
                gateHealth += gate.Health;
                gateMaximum += gate.MaxHealth;
            }
            int gatePercent = gateMaximum > 0f ? (int)Math.Round(100f * gateHealth / gateMaximum) : 100;
            string details = string.Format("Z {0} | Recruits {1}/{2} | Buildings {3}/{4} | Lost {5} | Gates {6}%",
                this.world.ZombieCount, this.world.RecruitsRemaining, this.world.TotalRecruits,
                this.world.BuildingsSearched, this.world.BuildingCount, this.world.SurvivorsDead, gatePercent);
            this.spriteBatch.DrawString(this.font, details, new Vector2(panel.X + 10, panel.Y + 72), Color.LightGray,
                0f, Vector2.Zero, 0.62f, SpriteEffects.None, 0f);
        }

        private void DrawStatTile(int x, int y, int width, int height, string label, string value, Color valueColor, string detail = null)
        {
            Rectangle tile = new Rectangle(x, y, width, height);
            Shapes.DrawRect(this.spriteBatch, this.pixel, tile, Color.White * 0.09f);
            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(x, y, 2, height), valueColor * 0.9f);

            this.spriteBatch.DrawString(this.font, label, new Vector2(x + 6, y + 2), Color.LightGray,
                0f, Vector2.Zero, 0.62f, SpriteEffects.None, 0f);
            this.spriteBatch.DrawString(this.font, value, new Vector2(x + 6, y + 14), valueColor,
                0f, Vector2.Zero, 0.95f, SpriteEffects.None, 0f);

            if (!string.IsNullOrEmpty(detail))
            {
                this.spriteBatch.DrawString(this.font, detail, new Vector2(x + 55, y + 19), Color.LightGray,
                    0f, Vector2.Zero, 0.58f, SpriteEffects.None, 0f);
            }
        }


        private void DrawCentered(string message, Viewport viewport, float y, Color color)
        {
            // Remove characters that are not supported by the loaded font.
            string safeMessage = "";

            foreach (char c in message)
            {
                if (this.font.Characters.Contains(c))
                {
                    safeMessage += c;
                }
            }

            Vector2 size = this.font.MeasureString(safeMessage);

            this.spriteBatch.DrawString(
                this.font,
                safeMessage,
                new Vector2((viewport.Width - size.X) / 2f, y),
                color
            );
        }


        /// <summary>Compact, persistent display of permanent perks collected this run.</summary>
        private void DrawPerkHud(Viewport viewport)
        {
            if (this.Campaign == null || this.Campaign.Run.Perks.Count == 0)
            {
                return;
            }

            System.Collections.Generic.Dictionary<PerkType, int> counts = new System.Collections.Generic.Dictionary<PerkType, int>();
            foreach (PerkType perk in this.Campaign.Run.Perks)
            {
                counts[perk] = counts.ContainsKey(perk) ? counts[perk] + 1 : 1;
            }

            int width = 370;
            int height = 30 + (counts.Count * 39);
            Rectangle panel = new Rectangle(viewport.Width - width - 14, 14, width, height);
            Shapes.DrawRect(this.spriteBatch, this.pixel, panel, Color.Black * 0.68f);
            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(panel.X, panel.Y, panel.Width, 3), Color.Gold);
            this.spriteBatch.DrawString(this.font, "RUN PERKS", new Vector2(panel.X + 9, panel.Y + 7), Color.Gold);

            int row = 0;
            foreach (System.Collections.Generic.KeyValuePair<PerkType, int> pair in counts)
            {
                PerkInfo info = PerkCatalog.Get(pair.Key);
                string count = pair.Value > 1 ? " x" + pair.Value : "";
                float rowY = panel.Y + 29 + (row * 39);
                this.spriteBatch.DrawString(this.font, info.Name + count, new Vector2(panel.X + 10, rowY), Color.White);
                this.spriteBatch.DrawString(this.font, info.Description, new Vector2(panel.X + 10, rowY + 17), Color.LightGray);
                row++;
            }
        }

        /// <summary>The power-ups running on the player, each with a bar that drains as it runs out (bottom right).</summary>
        private void DrawActivePowerUps(Viewport viewport)
        {
            float y = (viewport.Height - 34f);

            foreach (ActivePowerUp power in this.world.Player.PowerUps.Active)
            {
                PowerUpInfo info = PowerUpCatalog.Get(power.Type);
                Rectangle area = new Rectangle(viewport.Width - 236, (int)y, 220, 22);

                Shapes.DrawRect(this.spriteBatch, this.pixel, area, Color.Black * 0.6f);
                Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(area.X, area.Y, (int)(area.Width * (power.TimeLeft / power.Duration)), area.Height), info.Color * 0.75f);
                this.spriteBatch.DrawString(this.font, string.Format("{0}  {1:0}s", info.Name, Math.Ceiling(power.TimeLeft)), new Vector2(area.X + 6, area.Y + 1), Color.White);

                y -= 26f;
            }
        }

        /// <summary>Names above power-ups lying on the ground, so you know what's worth running for.</summary>
        private void DrawPickupLabels()
        {
            foreach (Pickup pickup in this.world.Pickups.All)
            {
                Vector2 screen = this.world.Camera.WorldToScreen(pickup.Location);
                if (screen.X < 0f || screen.Y < 0f || screen.X > this.GraphicsDevice.Viewport.Width || screen.Y > this.GraphicsDevice.Viewport.Height)
                {
                    continue;
                }

                PowerUpInfo info = PowerUpCatalog.Get(pickup.Type);
                this.DrawLabel(info.Name, screen + new Vector2(0f, -34f), info.Color);
            }
        }

        /// <summary>The blackout event: everything is dark except a pool of light around the player.</summary>
        private void DrawBlackout(Viewport viewport)
        {
            if (!this.world.Events.BlackoutActive || !this.world.Player.IsNormalStatus)
            {
                return;
            }

            Vector2 center = this.world.Camera.WorldToScreen(this.world.Player.Location);
            int size = 760;
            Rectangle light = new Rectangle((int)center.X - (size / 2), (int)center.Y - (size / 2), size, size);
            Color dark = (Color.Black * 0.93f);

            this.spriteBatch.Draw(Shapes.SoftLight(this.GraphicsDevice), light, Color.White);

            // cover the rest of the screen outside the light's square
            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(0, 0, viewport.Width, Math.Max(0, light.Top)), dark);
            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(0, light.Bottom, viewport.Width, Math.Max(0, viewport.Height - light.Bottom)), dark);
            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(0, light.Top, Math.Max(0, light.Left), light.Height), dark);
            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(light.Right, light.Top, Math.Max(0, viewport.Width - light.Right), light.Height), dark);
        }

        private void DrawWaypoints(GameTime gameTime, Viewport viewport)
        {
            if (this.world.IsGameOver)
            {
                return;
            }

            Building building = this.world.NearestUnsearchedBuilding();
            if (building != null)
            {
                this.DrawWaypoint(gameTime, viewport, building.Center, ((building.Bounds.Height / 2f) + 30f), "Building", BuildingWaypointColor);
            }

            Character recruit = this.world.NearestRecruit;
            if (!recruit.IsNull)
            {
                this.DrawWaypoint(gameTime, viewport, recruit.Location, 34f, "Recruit", Color.LightGreen);
            }

            if
            (
                (this.world.SurvivorsFollowing > 0)
                || (this.world.RecruitsFollowing > 0)
                || ((this.world.HoldoutActive) && (!this.world.Camp.Contains(this.world.Player.Location)))
            )
            {
                this.DrawWaypoint(gameTime, viewport, this.world.Camp.Center, (Camp.Size / 2f) + 30f, "Camp", CampWaypointColor);
            }

            if (this.world.Events.SupplyDropLocation.HasValue)
            {
                this.DrawWaypoint(gameTime, viewport, this.world.Events.SupplyDropLocation.Value, 60f, "Supply Drop", Color.Gold);
            }
        }

        private void DrawWaypoint(GameTime gameTime, Viewport viewport, Vector2 worldTarget, float markerHeight, string name, Color color)
        {
            Vector2 screenTarget = this.world.Camera.WorldToScreen(worldTarget);
            Vector2 center = new Vector2(viewport.Width / 2f, viewport.Height / 2f);
            float meters = (Vector2.Distance(this.world.Player.Location, worldTarget) / PixelsPerMeter);
            string text = string.Format("{0} {1:0}m", name, meters);

            int margin = (int)WaypointMargin;
            Rectangle safe = new Rectangle(margin, margin, viewport.Width - (2 * margin), viewport.Height - (2 * margin));

            if (safe.Contains(screenTarget.ToPoint()))
            {
                // target is on screen: a bobbing arrow above it, pointing down
                float bob = ((float)Math.Sin(gameTime.TotalGameTime.TotalSeconds * 4.0) * 4f);
                Vector2 marker = new Vector2(screenTarget.X, Math.Max((screenTarget.Y - markerHeight), 50f) + bob);

                this.DrawArrow(marker, MathHelper.PiOver2, color);
                this.DrawLabel(text, marker + new Vector2(0f, -30f), color);
                return;
            }

            // target is off screen: slide an arrow along the screen edge toward it
            Vector2 direction = (screenTarget - center);
            if (direction == Vector2.Zero)
            {
                return;
            }

            float scale = Math.Min
            (
                (center.X - WaypointMargin) / Math.Max(Math.Abs(direction.X), 0.001f),
                (center.Y - WaypointMargin) / Math.Max(Math.Abs(direction.Y), 0.001f)
            );

            Vector2 position = (center + (direction * scale));
            Vector2 unit = Vector2.Normalize(direction);

            this.DrawArrow(position, (float)Math.Atan2(direction.Y, direction.X), color);
            this.DrawLabel(text, position - (unit * 40f), color);
        }

        private void DrawArrow(Vector2 position, float angle, Color color)
        {
            float size = 16f;
            Vector2 direction = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));

            Vector2 tip = (position + (direction * size));
            Vector2 tail = (position - (direction * size));
            Vector2 barbA = (tip - (Vector2.Transform(direction, Matrix.CreateRotationZ(0.55f)) * size));
            Vector2 barbB = (tip - (Vector2.Transform(direction, Matrix.CreateRotationZ(-0.55f)) * size));

            // a dark outline first so the arrow reads against any background
            Shapes.DrawLine(this.spriteBatch, this.pixel, tail, tip, Color.Black * 0.6f, 7f);
            Shapes.DrawLine(this.spriteBatch, this.pixel, tip, barbA, Color.Black * 0.6f, 7f);
            Shapes.DrawLine(this.spriteBatch, this.pixel, tip, barbB, Color.Black * 0.6f, 7f);

            Shapes.DrawLine(this.spriteBatch, this.pixel, tail, tip, color, 4f);
            Shapes.DrawLine(this.spriteBatch, this.pixel, tip, barbA, color, 4f);
            Shapes.DrawLine(this.spriteBatch, this.pixel, tip, barbB, color, 4f);
        }

        private void DrawLabel(string text, Vector2 center, Color color)
        {
            Vector2 size = this.font.MeasureString(text);
            Vector2 position = (center - (size / 2f));

            this.spriteBatch.DrawString(this.font, text, position + new Vector2(1f, 1f), Color.Black);
            this.spriteBatch.DrawString(this.font, text, position, color);
        }

        private void DrawResults(Viewport viewport)
        {
            string title;
            Color color;
            switch (this.world.Result)
            {
                case MissionResult.FullSuccess: title = "MISSION COMPLETE"; color = Color.LimeGreen; break;
                case MissionResult.Success: title = "SUCCESS"; color = Color.GreenYellow; break;
                case MissionResult.Partial: title = "PARTIAL SUCCESS"; color = Color.Orange; break;
                default: title = "MISSION FAILED"; color = Color.Red; break;
            }

            string fate;
            switch (this.world.Fate)
            {
                case PlayerFate.Escaped: fate = "You escaped on the helicopter."; break;
                case PlayerFate.LeftBehind: fate = "You missed the helicopter and were left behind."; break;
                default: fate = "You died."; break;
            }

            TimeSpan time = TimeSpan.FromSeconds(this.world.ElapsedTime);

            Rectangle panel = new Rectangle((viewport.Width - 560) / 2, (viewport.Height - 320) / 2, 560, 320);
            Shapes.DrawRect(this.spriteBatch, this.pixel, panel, Color.Black * 0.8f);

            float y = (panel.Y + 24f);
            this.DrawCentered(title, viewport, y, color);
            this.DrawCentered(fate, viewport, (y + 40f), Color.White);

            this.DrawCentered(string.Format("Survivors rescued: {0} / {1}", this.world.SurvivorsRescued, this.world.TotalSurvivors), viewport, (y + 90f), Color.White);

            this.DrawCentered(string.Format("Survivors lost: {0}    Guards remaining: {1}/8", this.world.SurvivorsDead, this.world.GuardsAlive), viewport, (y + 120f), Color.White);

            this.DrawCentered(string.Format("Zombies killed: {0}", this.world.Kills), viewport, (y + 150f), Color.White);

            this.DrawCentered(string.Format("Mission time: {0:00}:{1:00}", (int)time.TotalMinutes, time.Seconds), viewport, (y + 180f), Color.White);

            if (this.world.MissionCleared)
            {
                this.DrawCentered(string.Format("Mission {0} cleared. Progress saved.", this.world.Settings.MissionNumber), viewport, (y + 215f), Color.LimeGreen);
                this.DrawCentered("ENTER: Next mission      T: Title      Q: Quit", viewport, y + 250f, Color.Gold);
            }
            else
            {
                int best = ((this.Campaign != null) ? this.Campaign.BestMission : this.world.Settings.MissionNumber);
                this.DrawCentered(string.Format("RUN OVER. You reached mission {0} (best: {1}).", this.world.Settings.MissionNumber, best), viewport, (y + 215f), Color.Red);
                this.DrawCentered("R: New run      T: Title      Q: Quit", viewport, y + 250f, Color.Gold);
            }
        }

        // menus
        private void DrawCenteredScaled(string text, Viewport viewport, float y, Color color, float scale)
        {
            Vector2 size = (this.font.MeasureString(text) * scale);
            Vector2 position = new Vector2((viewport.Width - size.X) / 2f, y);

            this.spriteBatch.DrawString(this.font, text, position, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        private void DrawTitleScreen(GameTime gameTime, Viewport viewport)
        {
            // the camp stays visible behind a dark wash
            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.75f);

            this.DrawCenteredScaled("Zombie Outbreak Response Team", viewport, 70f, Color.LimeGreen, 2.6f);
            this.DrawCentered("Find the survivors. Bring them to the camp. Be there when the helicopter leaves.", viewport, 160f, Color.White);

            float y = 230f;
            string[] controls =
            [
                "WASD / Arrow keys  -  Move",
                "Mouse  -  Aim (the gun turns toward the cursor at a fixed speed)",
                "Hold Left Click  -  Shoot",
                "Hold E at a boarded door  -  Open it and see what's inside",
                "Esc / P  -  Pause"
            ];

            foreach (string line in controls)
            {
                this.DrawCentered(line, viewport, y, Color.White);
                y += 30f;
            }

            this.DrawCentered("Find survivors in buildings and lead them into the camp to rescue them.", viewport, y + 20f, Color.Gold);
            this.DrawCentered("Find recruits inside buildings; they follow you and provide covering fire.", viewport, y + 50f, Color.LightGreen);
            this.DrawCentered("When time is nearly up (or every survivor is found), the horde arrives. Hold out!", viewport, y + 80f, Color.OrangeRed);

            // blinking prompt
            if (((int)(gameTime.TotalGameTime.TotalSeconds * 2.0) % 2) == 0)
            {
                string prompt = ((this.Campaign != null) && this.Campaign.HasSavedRun)
                    ? string.Format("ENTER: Continue run (mission {0})", this.Campaign.SavedMissionNumber)
                    : "Press ENTER to start";
                this.DrawCenteredScaled(prompt, viewport, viewport.Height - 130f, Color.White, 1.5f);
            }

            if (this.Campaign != null)
            {
                string second = (this.Campaign.HasSavedRun ? "N: New run      " : "") + string.Format("Best: mission {0}", this.Campaign.BestMission);
                this.DrawCentered(second, viewport, viewport.Height - 100f, Color.Gold);
            }
            this.DrawCentered("Q: quit", viewport, viewport.Height - 70f, Color.White * 0.6f);
        }

        private void DrawPauseScreen(Viewport viewport)
        {
            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.6f);

            this.DrawCenteredScaled("PAUSED", viewport, (viewport.Height / 2f) - 90f, Color.White, 2.5f);
            this.DrawCentered("Esc / P: Resume Carnage", viewport, (viewport.Height / 2f) + 10f, Color.White);
            this.DrawCentered("R: New Run (back to mission 1)", viewport, (viewport.Height / 2f) + 40f, Color.White);
            this.DrawCentered("T: Return to Title", viewport, (viewport.Height / 2f) + 70f, Color.White);
            this.DrawCentered("Q: Quit", viewport, (viewport.Height / 2f) + 100f, Color.White);
        }

        private void DrawPerkScreen(Viewport viewport)
        {
            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.88f);

            int next = ((this.Campaign != null) ? this.Campaign.Run.MissionNumber : 2);
            this.DrawCenteredScaled(string.Format("MISSION {0} CLEARED", next - 1), viewport, 42f, Color.LimeGreen, 2.1f);
            this.DrawCentered("Choose one permanent upgrade for the rest of your run", viewport, 104f, Color.White);
            this.DrawCentered("Hover to review  •  Click a card or press 1, 2 or 3 to select", viewport, 137f, Color.LightGray);

            if (this.Campaign == null)
            {
                return;
            }

            int cardWidth = Math.Min(330, (viewport.Width - 100) / 3);
            int cardHeight = 250;
            int gap = 22;
            int totalWidth = (cardWidth * 3) + (gap * 2);
            int startX = (viewport.Width - totalWidth) / 2;
            int top = 190;

            for (int i = 0; i < this.Campaign.PerkChoices.Count; i++)
            {
                PerkInfo info = PerkCatalog.Get(this.Campaign.PerkChoices[i]);
                Rectangle card = new Rectangle(startX + (i * (cardWidth + gap)), top, cardWidth, cardHeight);
                bool hovered = (this.HoveredPerkIndex == i);
                Color fill = hovered ? new Color(48, 73, 62) : new Color(28, 40, 36);
                Color accent = hovered ? Color.LimeGreen : Color.Gold;
                Shapes.DrawRect(this.spriteBatch, this.pixel, card, fill);
                Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(card.X, card.Y, card.Width, 5), accent);
                Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(card.X, card.Y, 3, card.Height), accent);

                // Simple icon tile keeps the cards readable without requiring extra art assets.
                Rectangle icon = new Rectangle(card.X + 18, card.Y + 24, 48, 48);
                Shapes.DrawRect(this.spriteBatch, this.pixel, icon, accent * 0.22f);
                string symbol = info.Name.Substring(0, 1).ToUpperInvariant();
                Vector2 symbolSize = this.font.MeasureString(symbol);
                this.spriteBatch.DrawString(this.font, symbol, new Vector2(icon.Center.X - (symbolSize.X / 2f), icon.Center.Y - (symbolSize.Y / 2f)), accent);

                this.spriteBatch.DrawString(this.font, string.Format("{0}. {1}", i + 1, info.Name), new Vector2(card.X + 80, card.Y + 37), accent);
                string[] lines = WrapText(info.Description, Math.Max(22, cardWidth / 9));
                for (int line = 0; line < lines.Length; line++)
                {
                    this.spriteBatch.DrawString(this.font, lines[line], new Vector2(card.X + 20, card.Y + 105 + (line * 27)), Color.White);
                }

                string action = hovered ? "CLICK TO CHOOSE" : "SELECT UPGRADE";
                this.spriteBatch.DrawString(this.font, action, new Vector2(card.X + 20, card.Bottom - 38), hovered ? Color.LimeGreen : Color.LightGray);
                if (hovered)
                {
                    Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(card.X, card.Bottom - 4, card.Width, 4), Color.LimeGreen);
                }
            }

            if (this.Campaign.Run.Perks.Count > 0)
            {
                System.Collections.Generic.Dictionary<PerkType, int> counts = new System.Collections.Generic.Dictionary<PerkType, int>();
                foreach (PerkType perk in this.Campaign.Run.Perks)
                {
                    counts[perk] = counts.ContainsKey(perk) ? counts[perk] + 1 : 1;
                }

                System.Collections.Generic.List<string> parts = new System.Collections.Generic.List<string>();
                foreach (System.Collections.Generic.KeyValuePair<PerkType, int> pair in counts)
                {
                    parts.Add(PerkCatalog.Get(pair.Key).Name + (pair.Value > 1 ? " x" + pair.Value : ""));
                }
                this.DrawCentered("Already owned: " + string.Join("   •   ", parts), viewport, top + cardHeight + 48, Color.LightGray);
            }
        }

        private static string[] WrapText(string text, int maxChars)
        {
            System.Collections.Generic.List<string> lines = new System.Collections.Generic.List<string>();
            string current = "";

            foreach (string word in text.Split(' '))
            {
                if (current.Length > 0 && (current.Length + 1 + word.Length) > maxChars)
                {
                    lines.Add(current);
                    current = word;
                }
                else
                {
                    current = ((current.Length == 0) ? word : (current + " " + word));
                }
            }

            if (current.Length > 0)
            {
                lines.Add(current);
            }

            return lines.ToArray();
        }
    }
}