using System;
using System.Collections.Generic;

namespace GameProgrammingI_FinalProject.Sprites
{
    /// <summary>One power-up that is currently running on a character.</summary>
    public sealed class ActivePowerUp
    {
        public PowerUpType Type { get; }
        public float Duration { get; private set; }
        public float TimeLeft { get; private set; }
        public Weapon Weapon { get; }               // only for weapon power-ups

        public ActivePowerUp(PowerUpType type, float duration, Weapon weapon)
        {
            this.Type = type;
            this.Duration = duration;
            this.TimeLeft = duration;
            this.Weapon = weapon;
        }

        public void Refresh(float duration)
        {
            this.Duration = duration;
            this.TimeLeft = duration;
        }

        public void Tick(float dt)
        {
            this.TimeLeft -= dt;
        }
    }

    /// <summary>
    /// The timed power-ups on one character, and the combined effect they have. The character asks this
    /// class for its multipliers instead of knowing about any individual power-up.
    /// </summary>
    public class PowerUpSet
    {
        private readonly List<ActivePowerUp> active = new List<ActivePowerUp>();

        public IReadOnlyList<ActivePowerUp> Active => this.active;

        public Weapon WeaponOverride { get; private set; }      // the gun from a weapon power-up, or null
        public float SpeedMultiplier { get; private set; } = 1f;
        public float DamageMultiplier { get; private set; } = 1f;
        public bool IsShielded { get; private set; }

        /// <summary>Starts a timed power-up (or restarts it if it's already running).</summary>
        public void Add(PowerUpType type, float durationMultiplier = 1f)
        {
            PowerUpInfo info = PowerUpCatalog.Get(type);
            float duration = (info.Duration * durationMultiplier);

            if (info.Kind == PowerUpKind.Weapon)
            {
                // only one gun at a time: the new one replaces the old one
                this.active.RemoveAll(p => PowerUpCatalog.Get(p.Type).Kind == PowerUpKind.Weapon);
                this.active.Add(new ActivePowerUp(type, duration, PowerUpCatalog.CreateWeapon(type)));
            }
            else
            {
                ActivePowerUp existing = this.active.Find(p => p.Type == type);
                if (existing != null)
                {
                    existing.Refresh(duration);
                }
                else
                {
                    this.active.Add(new ActivePowerUp(type, duration, null));
                }
            }

            this.Recalculate();
        }

        public void Update(float dt)
        {
            if (this.active.Count == 0)
            {
                return;
            }

            bool expired = false;
            for (int i = (this.active.Count - 1); (i >= 0); i--)
            {
                this.active[i].Tick(dt);

                if (this.active[i].TimeLeft <= 0f)
                {
                    this.active.RemoveAt(i);
                    expired = true;
                }
            }

            if (expired)
            {
                this.Recalculate();
            }
        }

        public void Clear()
        {
            this.active.Clear();
            this.Recalculate();
        }

        private void Recalculate()
        {
            this.WeaponOverride = null;
            this.SpeedMultiplier = 1f;
            this.DamageMultiplier = 1f;
            this.IsShielded = false;

            foreach (ActivePowerUp power in this.active)
            {
                switch (power.Type)
                {
                    case PowerUpType.SpeedBoost:
                        this.SpeedMultiplier = Math.Max(this.SpeedMultiplier, 1.5f);
                        break;

                    case PowerUpType.Adrenaline:
                        this.SpeedMultiplier = Math.Max(this.SpeedMultiplier, 1.8f);
                        break;

                    case PowerUpType.DoubleDamage:
                        this.DamageMultiplier = 2f;
                        break;

                    case PowerUpType.Shield:
                        this.IsShielded = true;
                        break;

                    default:
                        if (power.Weapon != null)
                        {
                            this.WeaponOverride = power.Weapon;
                        }
                        break;
                }
            }
        }
    }
}
