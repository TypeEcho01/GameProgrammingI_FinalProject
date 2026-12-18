using System;
using System.Collections.Generic;

using GameProgrammingI_FinalProject.Sprites;
using Microsoft.Xna.Framework;

namespace GameProgrammingI_FinalProject
{
    public enum PowerUpType
    {
        Shotgun,
        SubmachineGun,
        PiercingRifle,
        SpeedBoost,
        DoubleDamage,
        Shield,
        Medkit,
        Adrenaline
    }

    public enum PowerUpKind
    {
        Weapon,         // replaces your gun for a while (only one weapon power-up at a time)
        Buff,           // a timed effect that stacks with the others
        Instant         // happens once, the moment it is picked up
    }

    /// <summary>What a kind of power-up is: its name, color, how long it lasts and how common it is.</summary>
    public sealed class PowerUpInfo
    {
        public PowerUpType Type { get; }
        public string Name { get; }
        public PowerUpKind Kind { get; }
        public float Duration { get; }          // seconds (0 for instant ones)
        public Color Color { get; }
        public int Weight { get; }              // how often it comes up compared to the others

        public PowerUpInfo(PowerUpType type, string name, PowerUpKind kind, float duration, Color color, int weight)
        {
            this.Type = type;
            this.Name = name;
            this.Kind = kind;
            this.Duration = duration;
            this.Color = color;
            this.Weight = weight;
        }
    }

    /// <summary>
    /// The one table of power-ups. To add a new one: add a value to PowerUpType, a line here and, if it's a
    /// weapon, a case in CreateWeapon; if it's a buff, a case in PowerUpSet.Recalculate.
    /// Nothing here is saved between missions: power-ups are always temporary.
    /// </summary>
    public static class PowerUpCatalog
    {
        public const float MedkitHealing = 50f;

        private static readonly PowerUpInfo[] all =
        [
            new PowerUpInfo(PowerUpType.Shotgun,       "Shotgun",        PowerUpKind.Weapon,  20f, new Color(255, 120, 40),  3),
            new PowerUpInfo(PowerUpType.SubmachineGun, "SMG",            PowerUpKind.Weapon,  20f, new Color(255, 225, 60),  3),
            new PowerUpInfo(PowerUpType.PiercingRifle, "Piercing Rifle", PowerUpKind.Weapon,  20f, new Color(160, 130, 255), 2),
            new PowerUpInfo(PowerUpType.SpeedBoost,    "Speed Boost",    PowerUpKind.Buff,    15f, new Color(60, 220, 255),  2),
            new PowerUpInfo(PowerUpType.DoubleDamage,  "Double Damage",  PowerUpKind.Buff,    15f, new Color(255, 70, 70),   2),
            new PowerUpInfo(PowerUpType.Shield,        "Shield",         PowerUpKind.Buff,     8f, new Color(90, 150, 255),  2),
            new PowerUpInfo(PowerUpType.Medkit,        "Medkit",         PowerUpKind.Instant,  0f, new Color(80, 230, 120),  3),
            new PowerUpInfo(PowerUpType.Adrenaline,    "Adrenaline",     PowerUpKind.Buff,    12f, new Color(255, 150, 35), 2),
        ];

        public static IReadOnlyList<PowerUpInfo> All => all;

        public static PowerUpInfo Get(PowerUpType type)
        {
            foreach (PowerUpInfo info in all)
            {
                if (info.Type == type)
                {
                    return info;
                }
            }

            throw new ArgumentOutOfRangeException(nameof(type));
        }

        /// <summary>Picks a random power-up, favoring the ones with a higher weight.</summary>
        public static PowerUpType Roll(Random random)
        {
            int total = 0;
            foreach (PowerUpInfo info in all)
            {
                total += info.Weight;
            }

            int pick = random.Next(total);
            foreach (PowerUpInfo info in all)
            {
                pick -= info.Weight;
                if (pick < 0)
                {
                    return info.Type;
                }
            }

            return all[0].Type;
        }

        /// <summary>The gun a weapon power-up gives you (a fresh one each time), or null for non-weapons.</summary>
        public static Weapon CreateWeapon(PowerUpType type)
        {
            switch (type)
            {
                case PowerUpType.Shotgun:
                    return new Weapon(damage: 18f, range: 480f, fireInterval: 0.65f, name: "Shotgun", pellets: 8, spreadDegrees: 9f);

                case PowerUpType.SubmachineGun:
                    return new Weapon(damage: 14f, range: 900f, fireInterval: 0.07f, name: "SMG", spreadDegrees: 4f);

                case PowerUpType.PiercingRifle:
                    return new Weapon(damage: 90f, range: 1400f, fireInterval: 0.45f, name: "Piercing Rifle", pierce: 6);

                default:
                    return null;
            }
        }
    }
}
