using System;
using System.Collections.Generic;

using GameProgrammingI_FinalProject.Sprites;
using GameProgrammingI_FinalProject.Util;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GameProgrammingI_FinalProject
{
    /// <summary>A power-up lying on the ground, waiting to be walked over.</summary>
    public sealed class Pickup
    {
        public PowerUpType Type { get; }
        public Vector2 Location { get; }
        public float Lifetime { get; }              // seconds until it disappears (0 = stays all mission)
        public float Age { get; set; }
        public bool Collected { get; set; }

        public float TimeLeft => ((this.Lifetime > 0f) ? Math.Max(0f, (this.Lifetime - this.Age)) : float.MaxValue);
        public bool IsExpired => ((this.Lifetime > 0f) && (this.Age >= this.Lifetime));

        public Pickup(PowerUpType type, Vector2 location, float lifetime)
        {
            this.Type = type;
            this.Location = location;
            this.Lifetime = lifetime;
        }
    }

    /// <summary>Owns the pickups on the ground: spawning, expiring, being collected by the player, and drawing them.</summary>
    public class PickupManager
    {
        private const float PickupRadius = 16f;

        private readonly List<Pickup> pickups = new List<Pickup>();

        public IReadOnlyList<Pickup> All => this.pickups;

        /// <summary>Raised when the player collects one.</summary>
        public event Action<Pickup> PickedUp;

        public void Reset()
        {
            this.pickups.Clear();
        }

        public Pickup Spawn(PowerUpType type, Vector2 location, float lifetime = 0f)
        {
            Pickup pickup = new Pickup(type, location, lifetime);
            this.pickups.Add(pickup);
            return pickup;
        }

        public void Update(float dt, Character player)
        {
            for (int i = (this.pickups.Count - 1); (i >= 0); i--)
            {
                Pickup pickup = this.pickups[i];
                pickup.Age += dt;

                if (pickup.IsExpired)
                {
                    this.pickups.RemoveAt(i);
                    continue;
                }

                if (player.IsNormalStatus && (Vector2.Distance(player.Location, pickup.Location) <= (player.Radius + PickupRadius)))
                {
                    pickup.Collected = true;
                    this.pickups.RemoveAt(i);

                    player.ApplyPowerUp(pickup.Type);
                    this.PickedUp?.Invoke(pickup);
                }
            }
        }

        /// <summary>Draw inside a SpriteBatch that already has the camera transform.</summary>
        public void Draw(SpriteBatch sb, Texture2D pixel, Texture2D disc, float totalSeconds)
        {
            foreach (Pickup pickup in this.pickups)
            {
                // blink during the last few seconds of a pickup that is about to vanish
                if ((pickup.TimeLeft < 5f) && (((int)(totalSeconds * 6f) % 2) == 0))
                {
                    continue;
                }

                PowerUpInfo info = PowerUpCatalog.Get(pickup.Type);
                Vector2 c = pickup.Location;
                float pulse = (1f + (0.12f * (float)Math.Sin((totalSeconds * 5f) + c.X)));

                Shapes.DrawDisc(sb, disc, c, 64f * pulse, info.Color * 0.22f);      // glow
                Shapes.DrawDisc(sb, disc, c, 32f, Color.White);                      // rim
                Shapes.DrawDisc(sb, disc, c, 27f, info.Color);

                Color ink = Color.Black * 0.8f;
                switch (info.Kind)
                {
                    case PowerUpKind.Weapon:        // a little gun
                        Shapes.DrawLine(sb, pixel, c + new Vector2(-9f, -2f), c + new Vector2(9f, -2f), ink, 4f);
                        Shapes.DrawLine(sb, pixel, c + new Vector2(-4f, -2f), c + new Vector2(-6f, 8f), ink, 4f);
                        break;

                    case PowerUpKind.Instant:       // a plus
                        Shapes.DrawRect(sb, pixel, new Rectangle((int)c.X - 3, (int)c.Y - 10, 6, 20), Color.White);
                        Shapes.DrawRect(sb, pixel, new Rectangle((int)c.X - 10, (int)c.Y - 3, 20, 6), Color.White);
                        break;

                    default:
                        if (pickup.Type == PowerUpType.Shield)
                        {
                            Shapes.DrawDisc(sb, disc, c, 18f, ink);
                            Shapes.DrawDisc(sb, disc, c, 11f, info.Color);
                        }
                        else if (pickup.Type == PowerUpType.DoubleDamage)
                        {
                            Shapes.DrawLine(sb, pixel, c + new Vector2(-7f, -7f), c + new Vector2(7f, 7f), ink, 4f);
                            Shapes.DrawLine(sb, pixel, c + new Vector2(-7f, 7f), c + new Vector2(7f, -7f), ink, 4f);
                        }
                        else    // speed: two arrows
                        {
                            Shapes.DrawLine(sb, pixel, c + new Vector2(-8f, -7f), c + new Vector2(-1f, 0f), ink, 3f);
                            Shapes.DrawLine(sb, pixel, c + new Vector2(-8f, 7f), c + new Vector2(-1f, 0f), ink, 3f);
                            Shapes.DrawLine(sb, pixel, c + new Vector2(0f, -7f), c + new Vector2(7f, 0f), ink, 3f);
                            Shapes.DrawLine(sb, pixel, c + new Vector2(0f, 7f), c + new Vector2(7f, 0f), ink, 3f);
                        }
                        break;
                }
            }
        }
    }
}
