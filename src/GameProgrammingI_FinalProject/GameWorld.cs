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
    public sealed class Tracer
    {
        public Vector2 Start { get; }
        public Vector2 End { get; }
        public float TimeLeft { get; set; }

        public Tracer(Vector2 start, Vector2 end, float timeLeft)
        {
            this.Start = start;
            this.End = end;
            this.TimeLeft = timeLeft;
        }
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
        private const float TracerLifetime = 0.07f;

        public const int MapWidth = 4000;
        public const int MapHeight = 3000;

        // the mission rules live in MissionManager; these forward so the HUD and Game1 don't need to know
        public MissionManager Mission { get; }
        public MissionSettings Settings { get; private set; } = MissionSettings.ForMission(1);
        public float DropChanceMultiplier { get; set; } = 1f;      // perks raise this
        public Spawner Spawner { get; }
        public PickupManager Pickups { get; } = new PickupManager();
        public EventManager Events { get; }
        public PerkEffects Perks { get; private set; } = PerkEffects.None;
        public MissionResult Result => this.Mission.Result;
        public PlayerFate Fate => this.Mission.Fate;
        public float ElapsedTime => this.Mission.ElapsedTime;
        public float TimeLeft => this.Mission.TimeLeft;
        public bool IsGameOver => this.Mission.IsOver;

        /// <summary>You got on the helicopter with at least one survivor: the run continues to the next mission.</summary>
        public bool MissionCleared => (this.IsGameOver && (this.Fate == PlayerFate.Escaped) && (this.SurvivorsRescued >= 1));
        public bool HoldoutActive => this.Mission.HoldoutActive;
        public bool MissionStarted => this.Mission.HasStarted;


        private readonly List<Character> characters = new List<Character>();

        public IReadOnlyList<Character> Characters => this.characters;

        public Random Random { get; } = new Random();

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
        public int TotalRecruits => this.Buildings.TotalRecruits;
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
                foreach (Character character in this.characters)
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
                foreach (Character character in this.characters)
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
                foreach (Character character in this.characters)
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
                foreach (Character character in this.characters)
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
                foreach (Character character in this.characters)
                {
                    if (character.IsSurvivorRole && character.IsNormalStatus && character.IsRescued)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public int GuardsAlive
        {
            get
            {
                int count = 0;
                foreach (Character character in this.characters)
                {
                    if (character.IsSoldierRole && character.IsNormalStatus) { count++; }
                }
                return count;
            }
        }

        public int RecruitsRemaining
        {
            get
            {
                int count = 0;
                foreach (Character character in this.characters)
                {
                    if (character.IsRecruitRole && character.IsNormalStatus) { count++; }
                }
                return count;
            }
        }

        public int RecruitsFollowing
        {
            get
            {
                int count = 0;
                foreach (Character character in this.characters)
                {
                    if (character.IsRecruitFollowing && character.IsNormalStatus) { count++; }
                }
                return count;
            }
        }

        /// <summary>Shares selected temporary combat/mobility buffs with every living friendly NPC.</summary>
        public void ApplyPowerUpToFriendlies(PowerUpType type, float durationMultiplier)
        {
            foreach (Character character in this.characters)
            {
                if (!character.IsNormalStatus || !character.IsHumanTeam || character.IsPlayerRole)
                {
                    continue;
                }

                if (character.IsSurvivorRole || character.IsRecruitRole || character.IsSoldierRole)
                {
                    character.PowerUps.Add(type, durationMultiplier);
                }
            }
        }

        /// <summary>Medkits also heal living friendly NPCs close to the player.</summary>
        public void HealNearbyFriendlies(Vector2 center, float amount, float radius)
        {
            float radiusSquared = radius * radius;
            foreach (Character character in this.characters)
            {
                if (!character.IsNormalStatus || !character.IsHumanTeam || character.IsPlayerRole)
                {
                    continue;
                }

                if ((character.IsSurvivorRole || character.IsRecruitRole || character.IsSoldierRole)
                    && Vector2.DistanceSquared(center, character.Location) <= radiusSquared)
                {
                    character.Heal(amount);
                }
            }
        }

        public Character NearestRecruit
        {
            get
            {
                Character nearest = Character.Null;
                float nearestSquared = float.MaxValue;
                foreach (Character character in this.characters)
                {
                    if (!character.IsRecruitRole || !character.IsNormalStatus || character.IsRecruitFollowing) { continue; }
                    float distance = Vector2.DistanceSquared(this.Player.Location, character.Location);
                    if (distance < nearestSquared) { nearest = character; nearestSquared = distance; }
                }
                return nearest;
            }
        }


        private readonly List<Tracer> tracers = new List<Tracer>();
        private readonly List<AcidProjectile> acidProjectiles = new List<AcidProjectile>();

        private sealed class AcidProjectile
        {
            public Vector2 Location;
            public Vector2 Velocity;
            public float Damage;
            public float Life = 5f;
            public float Radius = 10f;
        }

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

            this.Spawner = new Spawner(this);
            this.Pickups.PickedUp += this.OnPickedUp;

            this.Events = new EventManager(this);
            this.Events.Started += this.OnEventStarted;

            this.Buildings = new BuildingManager(this.Random, this.Bounds, this.Camp);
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
        /// Clears the level and starts a fresh run (mission 1).
        /// </summary>
        public void Reset()
        {
            this.StartMission(1, null);
        }

        /// <summary>
        /// Clears the level and starts a mission. Later missions use harder settings.
        /// </summary>
        /// <param name="perks">the permanent upgrades picked so far in this run (null for none)</param>
        public void StartMission(int missionNumber, PerkEffects perks, int garrison = 0)
        {
            this.Settings = MissionSettings.ForMission(missionNumber);
            this.Camp.ResetGates();
            this.Perks = (perks ?? PerkEffects.None);

            this.Buildings.SearchTimeMultiplier = this.Perks.DoorTimeMultiplier;
            this.DropChanceMultiplier = this.Perks.DropChanceMultiplier;

            for (int i = (this.characters.Count - 1); (i >= 0); i--)
            {
                this.Remove(this.characters[i]);
            }
            this.tracers.Clear();
            this.acidProjectiles.Clear();
            this.Pickups.Reset();

            this.NoticeTimer = 0f;

            Rectangle keepClear = this.Camp.Zone;
            keepClear.Inflate(150, 150);        // no building touches the camp or its surroundings
            this.Buildings.Generate(keepClear, this.Settings);

            this.SurvivorsFound = 0;
            this.survivorsDeadSeen = 0;
            this.rescuedSeen = 0;

            this.Mission.Reset();
            this.Events.Reset();

            this.Kills = 0;
            this.Spawner.Reset();

            Character player = Character.NewPlayer(this.Game, this, this.Camp.Center, this.Perks.MaxHealthBonus);
            player.SetBonuses(this.Perks.DamageMultiplier, this.Perks.SpeedMultiplier, this.Perks.PowerUpDurationMultiplier, this.Perks.DamageTakenMultiplier);
            this.Player = this.Add(player);
            this.Camera.SnapTo(this.Player.Location);

            this.Spawner.SpawnStartingForces(garrison);
        }

        public bool TryDamageCampGate(Character zombie, float dt)
        {
            if (!this.Mission.HoldoutStarted || !zombie.IsZombieRole) return false;
            return this.Camp.DamageGateNear(zombie.Location, 42f * dt, zombie.Radius + 18f);
        }

        public void StartMissionThreats()
        {
            this.Spawner.SpawnInitialZombies();
            this.Events.BeginMission();
        }

        public void NotifyRecruitFound()
        {
            this.ShowNotice("Recruit found! Bring them back to the camp.", Color.LightGreen);
        }

        public void RecruitReachedCamp(Character recruit)
        {
            if (this.Spawner.TryAssignGuardPost(recruit))
            {
                this.ShowNotice("Recruit joined the garrison!", Color.LightGreen);
            }
        }

        public Character Add(Character character)
        {
            this.characters.Add(character);
            this.Game.Components.Add(character);
            return character;
        }

        public void Remove(Character character)
        {
            this.characters.Remove(character);
            this.Game.Components.Remove(character);
            character.Dispose();
        }

        // queries
        public Character FindNearestEnemy(Character from, float maxRange)
        {
            Character nearest = Character.Null;
            float nearestSquared = (maxRange * maxRange);

            foreach (Character other in this.characters)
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

            foreach (Character target in this.characters)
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

        /// <summary>
        /// A hitscan ray that keeps going through up to maxHits enemies (a piercing gun). Fills hits (nearest first)
        /// and returns where the ray ended: at the last enemy it could hit, or at a wall, or at the end of its range.
        /// </summary>
        public Vector2 RaycastPierce(Vector2 origin, Vector2 direction, float range, Character shooter, int maxHits, List<RayHit> hits)
        {
            hits.Clear();

            float limit = range;
            if (this.Buildings.RaycastWalls(origin, direction, range, out float wallDistance))
            {
                limit = wallDistance;
            }

            foreach (Character target in this.characters)
            {
                if (target == shooter || !target.IsNormalStatus || target.IsNoneTeam || target.Team == shooter.Team)
                {
                    continue;
                }

                Vector2 toCenter = (target.Location - origin);
                float along = Vector2.Dot(toCenter, direction);
                float missSquared = toCenter.LengthSquared() - (along * along);
                float radiusSquared = (target.Radius * target.Radius);

                if (missSquared > radiusSquared)
                {
                    continue;
                }

                float half = (float)Math.Sqrt(radiusSquared - missSquared);
                if ((along + half) < 0f)
                {
                    continue;
                }

                float distance = Math.Max(0f, along - half);
                if (distance <= limit)
                {
                    RayHit hit = new RayHit();
                    hit.Character = target;
                    hit.Distance = distance;
                    hit.Point = origin + (direction * distance);
                    hits.Add(hit);
                }
            }

            hits.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            if (hits.Count > maxHits)
            {
                hits.RemoveRange(maxHits, (hits.Count - maxHits));
            }

            float end = ((hits.Count >= maxHits) ? hits[hits.Count - 1].Distance : limit);
            return (origin + (direction * end));
        }


        public void SpawnAcidProjectile(Character spitter, Character target)
        {
            // Don't fire if a wall or camp obstacle blocks the line of sight.
            if (this.IsWallBetween(spitter.Location, target.Location))
            {
                return;
            }

            // Don't fire across the camp boundary.
            // Check points along the firing path to detect crossing the camp perimeter.
            Vector2 delta = target.Location - spitter.Location;
            float distance = delta.Length();

            if (distance < 0.001f)
            {
                return;
            }

            const float checkSpacing = 12f;
            int checks = (int)Math.Ceiling(distance / checkSpacing);

            bool startInsideCamp = this.Camp.Contains(spitter.Location);

            for (int i = 1; i <= checks; i++)
            {
                float amount = i / (float)checks;
                Vector2 point = spitter.Location + delta * amount;

                if (this.Camp.Contains(point) != startInsideCamp)
                {
                    return;
                }
            }

            delta.Normalize();

            this.acidProjectiles.Add(new AcidProjectile
            {
                Location = spitter.Location + delta * (spitter.Radius + 8f),
                Velocity = delta * 185f,
                Damage = 22f
            });
        }



        private void UpdateAcidProjectiles(float dt)
        {
            for (int i = this.acidProjectiles.Count - 1; i >= 0; i--)
            {
                AcidProjectile projectile = this.acidProjectiles[i];

                Vector2 previousLocation = projectile.Location;
                Vector2 nextLocation = previousLocation + projectile.Velocity * dt;

                projectile.Life -= dt;

                bool remove = projectile.Life <= 0f
                    || !this.Bounds.Contains(nextLocation.ToPoint());

                // Remove the projectile if its movement crosses a wall.
                if (!remove && this.IsWallBetween(previousLocation, nextLocation))
                {
                    remove = true;
                }

                // Remove it if it crosses the camp perimeter.
                if (!remove)
                {
                    const float checkSpacing = 8f;

                    Vector2 movement = nextLocation - previousLocation;
                    float distance = movement.Length();

                    int checks = Math.Max(1, (int)Math.Ceiling(distance / checkSpacing));

                    bool startInsideCamp = this.Camp.Contains(previousLocation);

                    for (int step = 1; step <= checks; step++)
                    {
                        float amount = step / (float)checks;
                        Vector2 point = previousLocation + movement * amount;

                        if (this.Camp.Contains(point) != startInsideCamp)
                        {
                            remove = true;
                            break;
                        }
                    }
                }

                if (!remove)
                {
                    projectile.Location = nextLocation;

                    foreach (Character target in this.characters)
                    {
                        if (!target.IsHumanTeam || !target.IsNormalStatus)
                            continue;

                        float reach = target.Radius + projectile.Radius;

                        if (Vector2.DistanceSquared(target.Location, projectile.Location)
                            <= reach * reach)
                        {
                            target.TakeDamage(projectile.Damage);
                            remove = true;
                            break;
                        }
                    }
                }

                if (remove)
                {
                    this.acidProjectiles.RemoveAt(i);
                }
            }
        }


        public void AddTracer(Vector2 start, Vector2 end)
        {
            this.tracers.Add(new Tracer(start, end, TracerLifetime));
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

            if (!this.IsGameOver && this.Mission.HasStarted)
            {
                this.Spawner.Update(dt, this.Mission.HoldoutStarted);

                this.Buildings.Update(dt, this.Player.Location, this.Player.IsNormalStatus, this.input.KeyboardState.IsKeyDown(Keys.E));
                this.Pickups.Update(dt, this.Player);
                this.Events.Update(dt);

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

            if (!this.Mission.HasStarted && this.Player.IsNormalStatus
                && !this.Camp.Contains(this.Player.Location))
            {
                this.Mission.StartClock();
                this.ShowNotice("Mission started! Zombies are approaching.", Color.Orange);
            }

            if (this.Mission.HasStarted && !this.IsGameOver)
            {
                this.UpdateAcidProjectiles(dt);
            }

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
            for (int i = 0; i < this.characters.Count; i++)
            {
                Character a = this.characters[i];
                if (!a.IsNormalStatus)
                {
                    continue;
                }

                for (int j = i + 1; j < this.characters.Count; j++)
                {
                    Character b = this.characters[j];
                    if (!b.IsNormalStatus)
                    {
                        continue;
                    }

                    bool aIsWalkingRecruit = (a.IsRecruitRole || a.IsMovingToGuardPost);
                    bool bIsWalkingRecruit = (b.IsRecruitRole || b.IsMovingToGuardPost);
                    if ((aIsWalkingRecruit && b.IsSoldierRole)
                        || (bIsWalkingRecruit && a.IsSoldierRole))
                    {
                        continue;       // recruits can pass through the stationary garrison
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

            foreach (Character character in this.characters)
            {
                if (character.IsNormalStatus)
                {
                    this.PushOutOfWalls(character);
                }
            }
        }

        private void RemoveDeadZombies()
        {
            for (int i = this.characters.Count - 1; i >= 0; i--)
            {
                Character character = this.characters[i];

                if (character.IsZombieRole && character.IsDeadStatus)
                {
                    if (character.LastAttacker == this.Player)
                    {
                        this.Kills++;       // only zombies you finished off; soldier kills don't count

                        if (this.Random.NextDouble() < (this.Settings.DropChance(character.ZombieType) * this.DropChanceMultiplier))
                        {
                            this.Pickups.Spawn(PowerUpCatalog.Roll(this.Random), character.Location, 20f);
                        }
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
            this.Pickups.Draw(this.spriteBatch, this.pixel, Shapes.Circle(this.GraphicsDevice), (float)gameTime.TotalGameTime.TotalSeconds);
            foreach (AcidProjectile projectile in this.acidProjectiles)
            {
                Shapes.DrawDisc(this.spriteBatch, Shapes.Circle(this.GraphicsDevice), projectile.Location, 28f, new Color(120, 235, 65) * 0.25f);
                Shapes.DrawDisc(this.spriteBatch, Shapes.Circle(this.GraphicsDevice), projectile.Location, 14f, new Color(155, 245, 70));
            }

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
            foreach (Character character in this.characters)
            {
                if (character.IsZombieRole) { character.Draw(this.spriteBatch); }
            }
            foreach (Character character in this.characters)
            {
                if (character.IsSurvivorRole || character.IsRecruitRole || character.IsSoldierRole) { character.Draw(this.spriteBatch); }
            }
            foreach (Character character in this.characters)
            {
                if (character.IsPlayerRole) { character.Draw(this.spriteBatch); }
            }

            this.spriteBatch.End();

            base.Draw(gameTime);
        }

        // building/wall queries (the work happens in BuildingManager)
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
                        this.Add(Character.NewSurvivor(this.Game, this, GameWorld.PointInside(building, i, building.GroupSize), this.Perks.SurvivorHealthMultiplier));
                    }
                    this.SurvivorsFound += building.GroupSize;
                    this.ShowNotice((building.GroupSize == 1) ? "Survivor found!" : ("Found " + building.GroupSize + " survivors!"), Color.Gold);
                    break;

                case SearchOutcome.Recruits:
                    for (int i = 0; i < building.GroupSize; i++)
                    {
                        this.Add(Character.NewRecruit(this.Game, this, GameWorld.PointInside(building, i, building.GroupSize)));
                    }
                    this.ShowNotice((building.GroupSize == 1) ? "Recruit found!" : ("Found " + building.GroupSize + " recruits!"), Color.LightGreen);
                    break;

                case SearchOutcome.Zombies:
                    for (int i = 0; i < building.GroupSize; i++)
                    {
                        this.Add(Character.NewZombie(this.Game, this, GameWorld.PointInside(building, i, building.GroupSize), this.Spawner.RollZombieType()));
                    }
                    this.ShowNotice("Zombies!", Color.Red);
                    break;

                case SearchOutcome.PowerUp:
                    for (int i = 0; i < building.GroupSize; i++)
                    {
                        this.Pickups.Spawn(PowerUpCatalog.Roll(this.Random), GameWorld.PointInside(building, i, building.GroupSize));
                    }
                    this.ShowNotice("Supplies!", Color.Cyan);
                    break;

                default:
                    this.ShowNotice("Nothing here...", Color.White);
                    break;
            }
        }

        /// <summary>Spreads a group out in a ring around the middle of the building (two rings for big groups).</summary>
        private static Vector2 PointInside(Building building, int index, int count)
        {
            if (count <= 1)
            {
                return building.Center;
            }

            float room = Math.Min(building.Interior.Width, building.Interior.Height);
            float angle = (MathHelper.TwoPi * index / count);
            float radius = (room * 0.25f);

            if (count > 6)
            {
                radius = (((index % 2) == 0) ? (room * 0.18f) : (room * 0.36f));     // alternate inner/outer ring
            }

            return building.Center + (new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * radius);
        }

        private void OnEventStarted(GameEventType type)
        {
            this.ShowNotice(EventManager.DescribeStart(type), (type == GameEventType.SupplyDrop) ? Color.Gold : Color.OrangeRed);
        }

        private void OnPickedUp(Pickup pickup)
        {
            PowerUpInfo info = PowerUpCatalog.Get(pickup.Type);
            string detail = ((info.Kind == PowerUpKind.Instant) ? "+" + (int)PowerUpCatalog.MedkitHealing + " HP" : "");
            this.ShowNotice((info.Name + " " + detail).Trim() + "!", info.Color);
        }

        private void ShowNotice(string text, Color color)
        {
            this.Notice = text;
            this.NoticeColor = color;
            this.NoticeTimer = 2.5f;
        }

        private void StartHoldout()
        {
            this.Spawner.BeginHoldout();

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
    }
}
