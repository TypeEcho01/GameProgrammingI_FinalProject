using System;
using System.Collections.Generic;

namespace GameProgrammingI_FinalProject
{
    public enum PerkType
    {
        Tough,
        Swift,
        Marksman,
        Locksmith,
        Scavenger,
        Medic,
        Hardened,
        Adrenaline
    }

    public sealed class PerkInfo
    {
        public PerkType Type { get; }
        public string Name { get; }
        public string Description { get; }

        public PerkInfo(PerkType type, string name, string description)
        {
            this.Type = type;
            this.Name = name;
            this.Description = description;
        }
    }

    /// <summary>
    /// Perks are permanent for the rest of a run (unlike power-ups, which are always temporary).
    /// You pick one after each mission you clear. Taking the same perk again stacks it.
    /// </summary>
    public static class PerkCatalog
    {
        private static readonly PerkInfo[] all =
        [
            new PerkInfo(PerkType.Tough,     "Tough",     "+25 maximum health."),
            new PerkInfo(PerkType.Swift,     "Swift",     "Move 8% faster."),
            new PerkInfo(PerkType.Marksman,  "Marksman",  "Your guns do 15% more damage."),
            new PerkInfo(PerkType.Locksmith, "Locksmith", "Doors open 25% faster."),
            new PerkInfo(PerkType.Scavenger, "Scavenger", "Power-ups last 30% longer and zombies drop them 50% more often."),
            new PerkInfo(PerkType.Medic,     "Medic",     "Rescued survivors have 50% more health."),
            new PerkInfo(PerkType.Hardened,  "Hardened",  "Take 15% less damage."),
            new PerkInfo(PerkType.Adrenaline,"Adrenaline","Move 6% faster."),
        ];

        public static IReadOnlyList<PerkInfo> All => all;

        public static PerkInfo Get(PerkType type)
        {
            foreach (PerkInfo info in all)
            {
                if (info.Type == type)
                {
                    return info;
                }
            }

            throw new ArgumentOutOfRangeException(nameof(type));
        }
    }

    /// <summary>The combined effect of every perk taken so far in a run.</summary>
    public sealed class PerkEffects
    {
        public static PerkEffects None => new PerkEffects(new List<PerkType>());

        public float MaxHealthBonus { get; private set; }
        public float SpeedMultiplier { get; private set; } = 1f;
        public float DamageMultiplier { get; private set; } = 1f;
        public float DoorTimeMultiplier { get; private set; } = 1f;
        public float PowerUpDurationMultiplier { get; private set; } = 1f;
        public float DropChanceMultiplier { get; private set; } = 1f;
        public float SurvivorHealthMultiplier { get; private set; } = 1f;
        public float DamageTakenMultiplier { get; private set; } = 1f;

        public PerkEffects(IEnumerable<PerkType> perks)
        {
            foreach (PerkType perk in perks)
            {
                switch (perk)
                {
                    case PerkType.Tough: this.MaxHealthBonus += 25f; break;
                    case PerkType.Swift: this.SpeedMultiplier *= 1.08f; break;
                    case PerkType.Marksman: this.DamageMultiplier *= 1.15f; break;
                    case PerkType.Locksmith: this.DoorTimeMultiplier = Math.Max(0.4f, (this.DoorTimeMultiplier * 0.75f)); break;
                    case PerkType.Scavenger: this.PowerUpDurationMultiplier *= 1.3f; this.DropChanceMultiplier *= 1.5f; break;
                    case PerkType.Medic: this.SurvivorHealthMultiplier *= 1.5f; break;
                    case PerkType.Hardened: this.DamageTakenMultiplier *= 0.85f; break;
                    case PerkType.Adrenaline: this.SpeedMultiplier *= 1.06f; break;
                }
            }
        }
    }
}
