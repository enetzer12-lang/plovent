using System;

namespace Game.Core
{
    /// <summary>The weapon on the strike button. The first one is what a fresh state carries.</summary>
    public enum MeleeWeapon : byte
    {
        TwinBlades,
        Lance,
        Maul,
    }

    /// <summary>The weapon on the fire button.</summary>
    public enum RangedWeapon : byte
    {
        Darts,
        HeavyBolt,
        Scatter,
    }

    /// <summary>Each perk gives something and costs something. As flags, nobody can take the same one twice.</summary>
    [Flags]
    public enum Perks : byte
    {
        None = 0,
        QuickReel = 1,
        ThickCoat = 2,
        DeepPouch = 4,
        KeenEdge = 8,
    }

    /// <summary>What one player chose to fight with. The default is the twin blades and the darts without perks.</summary>
    [Serializable]
    public struct Loadout : IEquatable<Loadout>
    {
        public const int MaxPerks = 2;

        public MeleeWeapon Melee;
        public RangedWeapon Ranged;
        public Perks Perks;

        public readonly bool Has(Perks perk) => (Perks & perk) == perk;

        /// <summary>
        /// A loadout that the rules allow. Files and other computers can hold anything, so a server must call
        /// this on every loadout it receives. Unknown weapons become the default, and surplus perks are dropped.
        /// </summary>
        public readonly Loadout Allowed()
        {
            var allowed = new Loadout
            {
                Melee = Melee <= MeleeWeapon.Maul ? Melee : default,
                Ranged = Ranged <= RangedWeapon.Scatter ? Ranged : default,
            };
            int count = 0;
            for (int perk = (int)Perks.QuickReel; perk <= (int)Perks.KeenEdge && count < MaxPerks; perk <<= 1)
            {
                if (Has((Perks)perk))
                {
                    allowed.Perks |= (Perks)perk;
                    count++;
                }
            }

            return allowed;
        }

        public readonly bool Equals(Loadout other) => Melee == other.Melee && Ranged == other.Ranged && Perks == other.Perks;
        public override readonly bool Equals(object other) => other is Loadout loadout && Equals(loadout);
        public override readonly int GetHashCode() => ((int)Melee << 16) | ((int)Ranged << 8) | (int)Perks;
    }
}
