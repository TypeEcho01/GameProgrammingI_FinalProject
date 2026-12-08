using System;
using System.Collections.Generic;

using GameProgrammingI_FinalProject.Sprites;
using GameProgrammingI_FinalProject.Util;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

using GameProgrammingI_MonoGameLibrary.Util;
using Microsoft.Xna.Framework.Input;

namespace GameProgrammingI_FinalProject
{
    /// <summary>
    /// The result of a hitscan trace.
    /// </summary>
    public struct RayHit
    {
        public Character Character;     // Character.Null if the ray hit nothing
        public float Distance;
        public Vector2 Point;           // where the ray ended (the hit point, or the end of its range)

        public bool DidHit => ((this.Character != null) && !this.Character.IsNull);
    }

    /// <summary>
    /// A short-lived line drawn when the gun fires.
    /// </summary>
    public class Tracer
    {
        public Vector2 Start;
        public Vector2 End;
        public float TimeLeft;
    }

    /// <summary>
    /// Owns every Character in the level and the rules that sit between them:
    /// spawning, collisions, the hitscan raycast, and win/lose bookkeeping.
    /// Characters are game components (like the rest of the library's sprites), so Add/Remove
    /// also register them with the Game so they update and draw themselves.
    /// </summary>
    public class GameWorld : DrawableGameComponent
    {
        // tuning
        private const int InitialZombies = 75;
        private const int MaxZombies = 120;
        private const float SpawnInterval = 1.25f;           // seconds between new zombies
        private const float MinSpawnDistance = 800f;        // farther than the screen is wide, so zombies spawn off-screen
        private const float TracerLifetime = 0.07f;

        public const int MapWidth = 4000;
        public const int MapHeight = 3000;

        private const int HoldoutZombies = 50;              // size of the first wave
        private const float HoldoutSpawnInterval = 0.8f;    // seconds between extra zombies during the holdout
        private const int HoldoutMaxZombies = 180;

        // the mission rules live in MissionManager; these forward so the HUD and Game1 don't need to know
        public MissionManager Mission { get; }
        public MissionResult Result => this.Mission.Result;
        public PlayerFate Fate => this.Mission.Fate;
        public float ElapsedTime => this.Mission.ElapsedTime;
        public float TimeLeft => this.Mission.TimeLeft;
        public bool IsGameOver => this.Mission.IsOver;
        public bool HoldoutActive => this.Mission.HoldoutActive;


        public readonly List<Character> Characters = new List<Character>();
        public readonly Random Random = new Random();

        public Character Player { get; private set; }

        public int Kills { get; private set; }

        public Rectangle Bounds => new Rectangle(0, 0, MapWidth, MapHeight);
        public Camp Camp { get; } = new Camp(new Point(MapWidth / 2, MapHeight / 2));
        public Camera Camera { get; private set; }

        // everything about buildings and doors lives in BuildingManager; these forward so the HUD and Character don't need to know
        public BuildingManager Buildings { get; }
        public NavGrid Nav => this.Buildings.Nav;
        public Building DoorTarget => this.Buildings.DoorTarget;
        public float SearchProgress => this.Buildings.SearchProgress;
        public int TotalSurvivors => this.Buildings.TotalSurvivors;
        public int BuildingCount => this.Buildings.Count;
        public int BuildingsSearched => this.Buildings.SearchedCount;

        public Color NoticeColor { get; private set; } = Color.White;

        public int SurvivorsFound { get; private set; }

        public string Notice { get; private set; } = "";
        public float NoticeTimer { get; private set; }

        private IInputHandler input;

        public int ZombieCount
        {
            get
            {
                int count = 0;
                foreach (Character character in this.Characters)
                {
                    if (character.IsZombieRole && character.IsNormalStatus)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public int SurvivorsAlive
        {
            get
            {
                int count = 0;
                foreach (Character character in this.Characters)
                {
                    if (character.IsSurvivorRole && character.IsNormalStatus)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public int SurvivorsDead
        {
            get
            {
                int count = 0;
                foreach (Character character in this.Characters)
                {
                    if (character.IsSurvivorRole && character.IsDeadStatus)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        /// <summary>Living survivors that are not in the camp yet. Drives the camp waypoint.</summary>
        public int SurvivorsFollowing
        {
            get
            {
                int count = 0;
                foreach (Character character in this.Characters)
                {
                    if (character.IsSurvivorRole && character.IsNormalStatus && !this.Camp.Contains(character.Location))
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public int SurvivorsRescued
        {
            get
            {
                int count = 0;
                foreach (Character character in this.Characters)
                {
                    if (character.IsSurvivorRole && character.IsNormalStatus && character.IsRescued)
                    {
                        count++;
                    }
                }
                return count;
            }
        }


        private readonly List<Tracer> tracers = new List<Tracer>();
        private float spawnTimer;

        private SpriteBatch spriteBatch;
        private Texture2D pixel;

        private int survivorsDeadSeen;

        private int rescuedSeen;


        public GameWorld(Game game) : base(game)
        {
            this.Player = Character.Null;

            this.UpdateOrder = -50;     // after input, before the characters move
            this.DrawOrder = 0;         // under the characters

            this.Mission = new MissionManager(this);
            this.Mission.HoldoutBegan += this.StartHoldout;

            this.Buildings = new BuildingManager(this.Random, this.Bounds);
            this.Buildings.DoorOpened += this.OnDoorOpened;
        }

        protected override void LoadContent()
        {
            this.spriteBatch = new SpriteBatch(this.GraphicsDevice);
            this.pixel = Shapes.Pixel(this.GraphicsDevice);

            Viewport viewport = this.GraphicsDevice.Viewport;
            this.Camera = new Camera(new Point(viewport.Width, viewport.Height), this.Bounds);

            this.input = this.Game.Services.GetService<IInputHandler>();

            base.LoadContent();
        }


        // setup
        /// <summary>
        /// Clears the level and starts a fresh run.
        /// </summary>
        public void Reset()
        {
            for (int i = (this.Characters.Count - 1); (i >= 0); i--)
            {
                this.Remove(this.Characters[i]);
            }
            this.tracers.Clear();

            this.NoticeTimer = 0f;

            Rectangle keepClear = this.Camp.Zone;
            keepClear.Inflate(150, 150);        // no building touches the camp or its surroundings
            this.Buildings.Generate(keepClear);

            this.SurvivorsFound = 0;
            this.survivorsDeadSeen = 0;
            this.rescuedSeen = 0;

            this.Mission.Reset();

            this.Kills = 0;
            this.spawnTimer = SpawnInterval;

            this.Player = this.Add(Character.NewPlayer(this.Game, this, this.Camp.Center));
            this.Camera.SnapTo(this.Player.Location);

            this.SpawnSoldiers();

            for (int i = 0; i < InitialZombies; i++)
            {
                this.SpawnZombie();
            }
        }

        public Character Add(Character character)
        {
            this.Characters.Add(character);
            this.Game.Components.Add(character);
            return character;
        }

        public void Remove(Character character)
        {
            this.Characters.Remove(character);
            this.Game.Components.Remove(character);
            character.Dispose();
        }

        private ZombieType RollZombieType()
        {
            double roll = this.Random.NextDouble();

            if (roll < 0.20) { return ZombieType.Runner; }
            if (roll < 0.35) { return ZombieType.Brute; }
            return ZombieType.Normal;
        }

        private void SpawnZombie()
        {
            Rectangle bounds = this.Bounds;

            for (int attempt = 0; attempt < 20; attempt++)
            {
                Vector2 location = new Vector2
                (
                    x: this.Random.Next((bounds.Left + 20), (bounds.Right - 20)),
                    y: this.Random.Next((bounds.Top + 20), (bounds.Bottom - 20))
                );

                if
                (
                    (Vector2.Distance(location, this.Player.Location) >= MinSpawnDistance)
                    && (!this.IsNearBuilding(location))
                    && (!this.IsInCamp(location))
                )
                {
                    this.Add(Character.NewZombie(this.Game, this, location, this.RollZombieType()));
                    return;
                }
            }
        }


        // queries
        public Character FindNearestEnemy(Character from, float maxRange)
        {
            Character nearest = Character.Null;
            float nearestSquared = (maxRange * maxRange);

            foreach (Character other in this.Characters)
            {
                if (other == from || !other.IsNormalStatus || other.IsNoneTeam || other.Team == from.Team)
                {
                    continue;
                }

                float distanceSquared = Vector2.DistanceSquared(from.Location, other.Location);
                if (distanceSquared <= nearestSquared)
                {
                    nearest = other;
                    nearestSquared = distanceSquared;
                }
            }

            return nearest;
        }

        /// <summary>
        /// Hitscan: finds the closest living enemy of the shooter along the ray.
        /// Characters are circles, so this is a ray-vs-circle test for each one.
        /// </summary>
        /// <param name="direction">must be a unit vector</param>
        public RayHit Raycast(Vector2 origin, Vector2 direction, float range, Character shooter)
        {
            RayHit best = new RayHit();
            best.Character = Character.Null;
            best.Distance = range;
            best.Point = origin + (direction * range);

            foreach (Character target in this.Characters)
            {
                if (target == shooter || !target.IsNormalStatus || target.IsNoneTeam || target.Team == shooter.Team)
                {
                    continue;
                }

                Vector2 toCenter = (target.Location - origin);
                float along = Vector2.Dot(toCenter, direction);                         // distance to the point closest to the circle's center
                float missSquared = toCenter.LengthSquared() - (along * along);         // how far the ray passes from the center, squared
                float radiusSquared = (target.Radius * target.Radius);

                if (missSquared > radiusSquared)
                {
                    continue;
                }

                float half = (float)Math.Sqrt(radiusSquared - missSquared);
                if ((along + half) < 0f)
                {
                    continue;       // circle is entirely behind the muzzle
                }

                float distance = Math.Max(0f, along - half);    // where the ray enters the circle (0 if we start inside it)
                if (distance < best.Distance)
                {
                    best.Character = target;
                    best.Distance = distance;
                    best.Point = origin + (direction * distance);
                }
            }

            if (this.Buildings.RaycastWalls(origin, direction, best.Distance, out float wallDistance))
            {
                best.Character = Character.Null;
                best.Distance = wallDistance;
                best.Point = origin + (direction * wallDistance);
            }

            return best;
        }

        public void AddTracer(Vector2 start, Vector2 end)
        {
            Tracer tracer = new Tracer();
            tracer.Start = start;
            tracer.End = end;
            tracer.TimeLeft = TracerLifetime;
            this.tracers.Add(tracer);
        }


        // game loop
        public override void Update(GameTime gameTime)
        {
            float dt = (float)(gameTime.ElapsedGameTime.TotalSeconds);

            for (int i = (this.tracers.Count - 1); (i >= 0); i--)
            {
                this.tracers[i].TimeLeft -= dt;
                if (this.tracers[i].TimeLeft <= 0f)
                {
                    this.tracers.RemoveAt(i);
                }
            }

            if (!this.IsGameOver)
            {
                this.spawnTimer -= dt;
                if (this.spawnTimer <= 0f)
                {
                    if (this.Mission.HoldoutStarted)
                    {
                        this.spawnTimer = HoldoutSpawnInterval;
                        if (this.ZombieCount < HoldoutMaxZombies)
                        {
                            this.SpawnHordeZombie();
                        }
                    }
                    else
                    {
                        this.spawnTimer = SpawnInterval;
                        if (this.ZombieCount < MaxZombies)
                        {
                            this.SpawnZombie();
                        }
                    }
                }

                this.Buildings.Update(dt, this.Player.Location, this.Player.IsNormalStatus, this.input.KeyboardState.IsKeyDown(Keys.E));

                if (this.NoticeTimer > 0f)
                {
                    this.NoticeTimer -= dt;
                }
            }

            this.ResolveCollisions();
            this.RemoveDeadZombies();

            int survivorsDead = this.SurvivorsDead;
            if (survivorsDead > this.survivorsDeadSeen)
            {
                this.ShowNotice("A survivor was killed!", Color.OrangeRed);
            }
            this.survivorsDeadSeen = survivorsDead;

            int rescued = this.SurvivorsRescued;
            if (rescued > this.rescuedSeen)
            {
                this.ShowNotice("Survivor rescued!", Color.Cyan);
            }
            this.rescuedSeen = rescued;

            this.Mission.Update(dt);

            Viewport viewport = this.GraphicsDevice.Viewport;
            this.Camera.ViewSize = new Point(viewport.Width, viewport.Height);

            if (!this.Player.IsNull)
            {
                this.Camera.Follow(this.Player.Location, dt);
            }

            base.Update(gameTime);
        }

        /// <summary>
        /// Keeps bodies from overlapping. The player is never pushed; zombies get shoved out of
        /// the player and out of each other, so a horde spreads around you instead of stacking.
        /// </summary>
        private void ResolveCollisions()
        {
            for (int i = 0; i < this.Characters.Count; i++)
            {
                Character a = this.Characters[i];
                if (!a.IsNormalStatus)
                {
                    continue;
                }

                for (int j = i + 1; j < this.Characters.Count; j++)
                {
                    Character b = this.Characters[j];
                    if (!b.IsNormalStatus)
                    {
                        continue;
                    }

                    Vector2 delta = (b.Location - a.Location);
                    float distance = delta.Length();
                    float minDistance = (a.Radius + b.Radius);

                    if (distance >= minDistance)
                    {
                        continue;
                    }

                    Vector2 normal = (distance > 0.0001f) ? (delta / distance) : Vector2.UnitX;
                    float overlap = (minDistance - distance);

                    bool aMoves = ((!a.IsPlayerRole) && (!a.IsSoldierRole));
                    bool bMoves = ((!b.IsPlayerRole) && (!b.IsSoldierRole));

                    // player vs. soldier: the soldier holds their ground, so you're the one who gets shoved
                    if (!aMoves && !bMoves)
                    {
                        if (a.IsSoldierRole) { bMoves = true; }
                        else { aMoves = true; }
                    }

                    if (aMoves && bMoves)
                    {
                        a.Location -= (normal * (overlap / 2f));
                        b.Location += (normal * (overlap / 2f));
                    }
                    else if (aMoves)
                    {
                        a.Location -= (normal * overlap);
                    }
                    else if (bMoves)
                    {
                        b.Location += (normal * overlap);
                    }
                }
            }

            foreach (Character character in this.Characters)
            {
                if (character.IsNormalStatus)
                {
                    this.PushOutOfWalls(character);
                }
            }
        }

        private void RemoveDeadZombies()
        {
            for (int i = this.Characters.Count - 1; i >= 0; i--)
            {
                Character character = this.Characters[i];

                if (character.IsZombieRole && character.IsDeadStatus)
                {
                    if (character.LastAttacker == this.Player)
                    {
                        this.Kills++;       // only zombies you finished off; soldier kills don't count
                    }
                    this.Remove(character);
                }
            }
        }

        public override void Draw(GameTime gameTime)
        {
            this.spriteBatch.Begin(transformMatrix: this.Camera.Transform);

            // ground grid
            Color gridColor = (Color.White * 0.06f);

            for (int x = 0; x <= MapWidth; x += 100)
            {
                Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(x, 0, 1, MapHeight), gridColor);
            }

            for (int y = 0; y <= MapHeight; y += 100)
            {
                Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(0, y, MapWidth, 1), gridColor);
            }

            this.Camp.Draw(this.spriteBatch, this.pixel, Shapes.Circle(this.GraphicsDevice));

            // buildings: floor first, then walls
            this.Buildings.Draw(this.spriteBatch, this.pixel);

            // arena border
            Rectangle bounds = this.Bounds;
            Color border = new Color(80, 90, 80);
            int thickness = 4;

            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(bounds.Left, bounds.Top, bounds.Width, thickness), border);
            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(bounds.Left, bounds.Bottom - thickness, bounds.Width, thickness), border);
            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(bounds.Left, bounds.Top, thickness, bounds.Height), border);
            Shapes.DrawRect(this.spriteBatch, this.pixel, new Rectangle(bounds.Right - thickness, bounds.Top, thickness, bounds.Height), border);

            // laser sight: shows where the gun is actually pointing right now (it lags the mouse because of TurnRate)
            if (this.Player.IsNormalStatus)
            {
                Vector2 muzzle = this.Player.Muzzle;
                RayHit aim = this.Raycast(muzzle, this.Player.FacingDirection, this.Player.Weapon.Range, this.Player);
                Shapes.DrawLine(this.spriteBatch, this.pixel, muzzle, aim.Point, Color.Red * 0.25f, 1f);
            }

            // shot tracers
            foreach (Tracer tracer in this.tracers)
            {
                Color color = Color.Yellow * (tracer.TimeLeft / TracerLifetime);
                Shapes.DrawLine(this.spriteBatch, this.pixel, tracer.Start, tracer.End, color, 3f);
            }

            // characters, back to front: zombies, then friendlies, then the player on top
            foreach (Character character in this.Characters)
            {
                if (character.IsZombieRole) { character.Draw(this.spriteBatch); }
            }
            foreach (Character character in this.Characters)
            {
                if (character.IsSurvivorRole || character.IsSoldierRole) { character.Draw(this.spriteBatch); }
            }
            foreach (Character character in this.Characters)
            {
                if (character.IsPlayerRole) { character.Draw(this.spriteBatch); }
            }

            this.spriteBatch.End();

            base.Draw(gameTime);
        }

        // building/wall queries (the work happens in BuildingManager)
        private bool IsNearBuilding(Vector2 location)
        {
            return this.Buildings.IsNear(location);
        }

        public Building NearestUnsearchedBuilding()
        {
            return this.Buildings.NearestUnsearched(this.Player.Location);
        }

        public bool IsWallBetween(Vector2 from, Vector2 to)
        {
            return this.Buildings.IsWallBetween(from, to);
        }

        public void PushOutOfWalls(Character character)
        {
            this.Buildings.PushOutOfWalls(character);
        }


        // search results
        private void OnDoorOpened(Building building)
        {
            switch (building.Outcome)
            {
                case SearchOutcome.Survivors:
                    for (int i = 0; i < building.GroupSize; i++)
                    {
                        this.Add(Character.NewSurvivor(this.Game, this, GameWorld.PointInside(building, i, building.GroupSize)));
                    }
                    this.SurvivorsFound += building.GroupSize;
                    this.ShowNotice((building.GroupSize == 1) ? "Survivor found!" : ("Found " + building.GroupSize + " survivors!"), Color.Gold);
                    break;

                case SearchOutcome.Zombies:
                    for (int i = 0; i < building.GroupSize; i++)
                    {
                        this.Add(Character.NewZombie(this.Game, this, GameWorld.PointInside(building, i, building.GroupSize), this.RollZombieType()));
                    }
                    this.ShowNotice("Zombies!", Color.Red);
                    break;

                default:
                    this.ShowNotice("Nothing here...", Color.White);
                    break;
            }
        }

        /// <summary>Spreads a group out in a ring around the middle of the building.</summary>
        private static Vector2 PointInside(Building building, int index, int count)
        {
            if (count <= 1)
            {
                return building.Center;
            }

            float angle = (MathHelper.TwoPi * index / count);
            float radius = (Math.Min(building.Interior.Width, building.Interior.Height) * 0.25f);
            return building.Center + (new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * radius);
        }

        private void ShowNotice(string text, Color color)
        {
            this.Notice = text;
            this.NoticeColor = color;
            this.NoticeTimer = 2.5f;
        }

        private bool IsInCamp(Vector2 location)
        {
            Rectangle area = this.Camp.Zone;
            area.Inflate(100, 100);
            return area.Contains(location.ToPoint());
        }

        /// <summary>One soldier beside each gate of the camp, facing outward (a pinwheel, so every approach is covered).</summary>
        private void SpawnSoldiers()
        {
            Vector2 c = this.Camp.Center;

            this.Add(Character.NewSoldier(this.Game, this, (c + new Vector2(-100f, -245f)), -MathHelper.PiOver2));      // top gate - left position
            this.Add(Character.NewSoldier(this.Game, this, (c + new Vector2(+100f, -245f)), -MathHelper.PiOver2));      // top gate - right position

            this.Add(Character.NewSoldier(this.Game, this, (c + new Vector2(+245f, -100f)), 0f));                       // right gate - top position
            this.Add(Character.NewSoldier(this.Game, this, (c + new Vector2(+245f, +100f)), 0f));                       // right gate - bottom position

            this.Add(Character.NewSoldier(this.Game, this, (c + new Vector2(-100f, +245f)), MathHelper.PiOver2));       // bottom gate - left position
            this.Add(Character.NewSoldier(this.Game, this, (c + new Vector2(+100f, +245f)), MathHelper.PiOver2));       // bottom gate - right position

            this.Add(Character.NewSoldier(this.Game, this, (c + new Vector2(-245f, -100f)), MathHelper.Pi));            // left gate - top position
            this.Add(Character.NewSoldier(this.Game, this, (c + new Vector2(-245f, +100f)), MathHelper.Pi));            // left gate - bottom position
        }

        private void StartHoldout()
        {
            this.spawnTimer = HoldoutSpawnInterval;

            for (int i = 0; i < HoldoutZombies; i++)
            {
                this.SpawnHordeZombie();
            }

            this.ShowNotice
            (
                (
                    (this.Mission.EvacCalledEarly)
                    ? ("All survivors found! Hold out for the evac!")
                    : ("FINAL HOLDOUT! Survive until the evac!")
                ),

                Color.Red
            );
        }

        /// <summary>Spawns a zombie in a ring around the camp (off-screen), already marching on the player or the camp.</summary>
        private bool SpawnHordeZombie()
        {
            Rectangle inner = this.Bounds;
            inner.Inflate(-40, -40);

            for (int attempt = 0; attempt < 30; attempt++)
            {
                float angle = (float)(this.Random.NextDouble() * MathHelper.TwoPi);
                float distance = 1000f + (float)(this.Random.NextDouble() * 400f);
                Vector2 location = this.Camp.Center + (new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * distance);

                if (!inner.Contains(location.ToPoint()) || this.IsNearBuilding(location))
                {
                    continue;       // the ring runs off the map at the top and bottom: try another angle
                }

                float speedMultiplier = (0.9f + (float)(this.Random.NextDouble() * 0.4f));       // varied, so they arrive in a stream, not a wall
                Character zombie = Character.NewZombie(this.Game, this, location, this.RollZombieType(), speedMultiplier);
                zombie.StartHunting(this.Random.Next(2) == 0);
                this.Add(zombie);
                return true;
            }

            return false;
        }
    }
}
