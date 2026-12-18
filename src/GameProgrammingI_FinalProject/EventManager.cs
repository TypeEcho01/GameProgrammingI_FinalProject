using System;
using System.Collections.Generic;

using GameProgrammingI_FinalProject.Sprites;
using Microsoft.Xna.Framework;

namespace GameProgrammingI_FinalProject
{
    public enum GameEventType
    {
        HordeSurge,         // a few seconds of non-stop brutes
        RunnerStampede,     // a pack of fast zombies from one direction
        Siren,              // every zombie on the map starts hunting
        SupplyDrop,         // power-ups on the ground, guarded by zombies
        Blackout,           // the lights go out; you can only see close by
        SpitterAmbush,      // a ring of spitters appears around the player
        EmergencyCache      // an extra cache of supplies appears
    }

    /// <summary>
    /// Random events that make a mission harder (or riskier) about once a minute. It decides what happens and
    /// when; the Spawner creates the zombies and the GameWorld shows the notice. No events start once the
    /// final holdout is near, because the holdout is its own event.
    /// </summary>
    public class EventManager
    {
        private const float SurgeDuration = 12f;
        private const float SurgeTick = 0.5f;
        private const float StampedeBannerTime = 6f;
        private const float SirenBannerTime = 8f;
        private const float SupplyDropTime = 45f;
        private const float BlackoutTime = 20f;
        private const float QuietBeforeHoldout = 15f;       // no new events this close to the holdout

        private readonly GameWorld world;
        private readonly List<Pickup> dropPickups = new List<Pickup>();
        private GameEventType? last;
        private float nextEventIn;
        private float tickTimer;

        public GameEventType? Current { get; private set; }
        public float TimeLeft { get; private set; }
        public Vector2? SupplyDropLocation { get; private set; }
        public bool BlackoutActive => (this.Current == GameEventType.Blackout);

        public event Action<GameEventType> Started;

        public EventManager(GameWorld world)
        {
            this.world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public static string NameOf(GameEventType type)
        {
            switch (type)
            {
                case GameEventType.HordeSurge: return "HORDE SURGE";
                case GameEventType.RunnerStampede: return "RUNNER STAMPEDE";
                case GameEventType.Siren: return "SIREN";
                case GameEventType.SupplyDrop: return "SUPPLY DROP";
                case GameEventType.SpitterAmbush: return "SPITTER AMBUSH";
                case GameEventType.EmergencyCache: return "EMERGENCY CACHE";
                default: return "BLACKOUT";
            }
        }

        public static string DescribeStart(GameEventType type)
        {
            switch (type)
            {
                case GameEventType.HordeSurge: return "HORDE SURGE! Brutes incoming!";
                case GameEventType.RunnerStampede: return "RUNNER STAMPEDE! They are fast!";
                case GameEventType.Siren: return "A siren wails: every zombie is coming!";
                case GameEventType.SupplyDrop: return "SUPPLY DROP! Grab the crates (guarded)!";
                case GameEventType.SpitterAmbush: return "SPITTER AMBUSH! Acid attackers incoming!";
                case GameEventType.EmergencyCache: return "EMERGENCY CACHE! Extra supplies nearby!";
                default: return "BLACKOUT! You can barely see...";
            }
        }

        public void Reset()
        {
            this.Current = null;
            this.TimeLeft = 0f;
            this.SupplyDropLocation = null;
            this.last = null;
            this.dropPickups.Clear();
            this.nextEventIn = this.world.Settings.FirstEventDelay;
        }

        public void BeginMission()
        {
            this.nextEventIn = this.world.Settings.FirstEventDelay;
        }

        public void Update(float dt)
        {
            if (this.world.Mission.HoldoutStarted)
            {
                this.End();
                return;
            }

            if (this.Current == null)
            {
                this.nextEventIn -= dt;
                if (this.nextEventIn <= 0f)
                {
                    if (this.world.TimeLeft > (this.world.Settings.HoldoutTime + QuietBeforeHoldout))
                    {
                        this.StartRandom();
                    }
                    else
                    {
                        this.nextEventIn = 9999f;       // too close to the holdout: no more events this mission
                    }
                }
                return;
            }

            this.TimeLeft -= dt;

            if (this.Current == GameEventType.HordeSurge)
            {
                this.tickTimer -= dt;
                if (this.tickTimer <= 0f)
                {
                    this.tickTimer = SurgeTick;
                    this.SpawnSurgeTick();
                }
            }
            else if (this.Current == GameEventType.SupplyDrop)
            {
                // the event is over once every crate has been taken (or has vanished)
                bool anyLeft = false;
                foreach (Pickup pickup in this.dropPickups)
                {
                    if (!pickup.Collected && !pickup.IsExpired)
                    {
                        anyLeft = true;
                        break;
                    }
                }

                if (!anyLeft)
                {
                    this.TimeLeft = 0f;
                }
            }

            if (this.TimeLeft <= 0f)
            {
                this.End();
            }
        }

        private void End()
        {
            if (this.Current == null && this.SupplyDropLocation == null)
            {
                return;
            }

            this.Current = null;
            this.SupplyDropLocation = null;
            this.dropPickups.Clear();

            MissionSettings settings = this.world.Settings;
            this.nextEventIn = settings.EventIntervalMin + (float)(this.world.Random.NextDouble() * (settings.EventIntervalMax - settings.EventIntervalMin));
        }

        private void StartRandom()
        {
            GameEventType type;
            do
            {
                Array values = Enum.GetValues(typeof(GameEventType));
                type = (GameEventType)values.GetValue(this.world.Random.Next(values.Length));
            }
            while (this.last.HasValue && type == this.last.Value);

            this.Start(type);
        }

        public void Start(GameEventType type)
        {
            this.last = type;
            this.Current = type;
            Spawner spawner = this.world.Spawner;
            MissionSettings settings = this.world.Settings;
            Vector2 player = this.world.Player.Location;

            switch (type)
            {
                case GameEventType.HordeSurge:
                    this.TimeLeft = SurgeDuration;
                    this.tickTimer = 0f;
                    break;

                case GameEventType.RunnerStampede:
                    this.TimeLeft = StampedeBannerTime;
                    float angle = (float)(this.world.Random.NextDouble() * MathHelper.TwoPi);
                    for (int i = 0; i < settings.StampedeRunners; i++)
                    {
                        spawner.SpawnHordeAround(player, 850f, 1150f, ZombieType.Runner, true, angle);
                    }
                    break;

                case GameEventType.Siren:
                    this.TimeLeft = SirenBannerTime;
                    foreach (Character character in this.world.Characters)
                    {
                        if (character.IsZombieRole && character.IsNormalStatus)
                        {
                            character.StartHunting(this.world.Random.Next(2) == 0);
                        }
                    }
                    break;

                case GameEventType.SupplyDrop:
                    this.TimeLeft = SupplyDropTime;
                    this.StartSupplyDrop();
                    break;

                case GameEventType.SpitterAmbush:
                    this.TimeLeft = 10f;
                    for (int i = 0; i < 8 + this.world.Settings.MissionNumber; i++)
                        spawner.SpawnHordeAround(player, 780f, 980f, ZombieType.Spitter, true);
                    break;

                case GameEventType.EmergencyCache:
                    this.TimeLeft = 28f;
                    Vector2 cache = player + new Vector2(220f, -160f);
                    cache.X = MathHelper.Clamp(cache.X, 80f, GameWorld.MapWidth - 80f);
                    cache.Y = MathHelper.Clamp(cache.Y, 80f, GameWorld.MapHeight - 80f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = MathHelper.TwoPi * i / 5f;
                        this.world.Pickups.Spawn(PowerUpCatalog.Roll(this.world.Random),
                            cache + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * 38f, 28f);
                    }
                    this.world.Spawner.SpawnZombiesAround(cache, 120f, 260f, 5 + this.world.Settings.MissionNumber);
                    break;

                default:    // Blackout
                    this.TimeLeft = BlackoutTime;
                    break;
            }

            this.Started?.Invoke(type);
        }

        private void SpawnSurgeTick()
        {
            Vector2 player = this.world.Player.Location;
            Spawner spawner = this.world.Spawner;

            if (this.world.ZombieCount >= this.world.Settings.HoldoutMaxZombies)
            {
                return;
            }

            for (int i = 0; i < this.world.Settings.SurgeBrutesPerTick; i++)
            {
                spawner.SpawnHordeAround(player, 800f, 1100f, ZombieType.Brute, (this.world.Random.Next(2) == 0));
            }

            spawner.SpawnHordeAround(player, 800f, 1100f, ZombieType.Normal, true);
        }

        private void StartSupplyDrop()
        {
            Rectangle inner = this.world.Bounds;
            inner.Inflate(-300, -300);

            Vector2 location = this.world.Camp.Center;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                Vector2 candidate = new Vector2(this.world.Random.Next(inner.Left, inner.Right), this.world.Random.Next(inner.Top, inner.Bottom));

                if
                (
                    (Vector2.Distance(candidate, this.world.Player.Location) >= 700f)
                    && (!this.world.Buildings.IsNear(candidate, 80))
                    && (!this.world.Camp.IsNear(candidate, 150))
                )
                {
                    location = candidate;
                    break;
                }
            }

            this.SupplyDropLocation = location;

            for (int i = 0; i < 3; i++)
            {
                float angle = (MathHelper.TwoPi * i / 3f);
                Vector2 spot = location + (new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * 36f);
                this.dropPickups.Add(this.world.Pickups.Spawn(PowerUpCatalog.Roll(this.world.Random), spot, SupplyDropTime));
            }

            this.world.Spawner.SpawnZombiesAround(location, 150f, 320f, 8 + this.world.Settings.MissionNumber);
        }
    }
}
