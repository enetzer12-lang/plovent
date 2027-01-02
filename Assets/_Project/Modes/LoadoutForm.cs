using System;
using Game.Core;
using UnityEngine;

namespace Game.Modes
{
    /// <summary>Lets the player choose weapons and perks, and remembers the choice on this computer.</summary>
    internal sealed class LoadoutForm
    {
        private const string MeleeKey = "loadout.melee";
        private const string RangedKey = "loadout.ranged";
        private const string PerksKey = "loadout.perks";
        private const string Hint = "A new choice applies the next time you respawn.";

        private static readonly (MeleeWeapon Weapon, string Name, string About)[] Melee =
        {
            (MeleeWeapon.TwinBlades, "Twin blades", "Quick, and good at any speed."),
            (MeleeWeapon.Lance, "Lance", "Reaches half as far again. Weak when slow, and the hardest hit at full speed."),
            (MeleeWeapon.Maul, "Maul", "Hits hard even when you stand still, but it is slow and short."),
        };

        private static readonly (RangedWeapon Weapon, string Name, string About)[] Ranged =
        {
            (RangedWeapon.Darts, "Darts", "Twelve light shots with a long range."),
            (RangedWeapon.HeavyBolt, "Heavy bolt", "Two strong shots with a long range. Aim well."),
            (RangedWeapon.Scatter, "Scatter", "Four wide shots for close passes. Useless from afar."),
        };

        private static readonly (Perks Perk, string Name, string About)[] PerkList =
        {
            (Perks.QuickReel, "Quick reel", "Lines pull you in faster, but you have less health."),
            (Perks.ThickCoat, "Thick coat", "More health, but lines pull you in more slowly."),
            (Perks.DeepPouch, "Deep pouch", "Half as many shots again, but a strike refills only half of them."),
            (Perks.KeenEdge, "Keen edge", "Full strike damage at a lower speed, but slow strikes are weaker."),
        };

        private string about = "";

        public Loadout Loadout { get; private set; } = Remembered;

        /// <summary>What the player chose last, on this computer.</summary>
        public static Loadout Remembered => new Loadout
        {
            Melee = (MeleeWeapon)PlayerPrefs.GetInt(MeleeKey, 0),
            Ranged = (RangedWeapon)PlayerPrefs.GetInt(RangedKey, 0),
            Perks = (Perks)PlayerPrefs.GetInt(PerksKey, 0),
        }.Allowed();

        public void Draw(MenuPage page)
        {
            Loadout chosen = Loadout;
            string hovered = null;

            page.Text(new Rect(0f, 160f, MenuPage.Width, 44f), "Strike with");
            for (int i = 0; i < Melee.Length; i++)
            {
                if (page.Choice(Third(i, 208f), Melee[i].Name, chosen.Melee == Melee[i].Weapon, Melee[i].About, ref hovered))
                {
                    chosen.Melee = Melee[i].Weapon;
                }
            }

            page.Text(new Rect(0f, 292f, MenuPage.Width, 44f), "Shoot with");
            for (int i = 0; i < Ranged.Length; i++)
            {
                if (page.Choice(Third(i, 340f), Ranged[i].Name, chosen.Ranged == Ranged[i].Weapon, Ranged[i].About, ref hovered))
                {
                    chosen.Ranged = Ranged[i].Weapon;
                }
            }

            page.Text(new Rect(0f, 424f, MenuPage.Width, 44f), $"Perks, {Loadout.MaxPerks} at most");
            for (int i = 0; i < PerkList.Length; i++)
            {
                (Perks perk, string name, string words) = PerkList[i];
                var area = new Rect(i % 2 * 325f, 472f + i / 2 * 76f, 315f, 64f);
                if (page.Choice(area, name, chosen.Has(perk), words, ref hovered))
                {
                    chosen = Toggle(chosen, perk);
                }
            }

            // IMGUI calls this several times per frame, and only some of them know the mouse.
            about = Event.current.type == EventType.Repaint ? hovered ?? "" : about;
            page.Text(new Rect(0f, 636f, MenuPage.Width, 84f), about);
            page.Text(new Rect(0f, 728f, MenuPage.Width, 48f), Hint);
            if (!chosen.Equals(Loadout))
            {
                Choose(chosen);
            }
        }

        /// <summary>Taking a perk too many changes nothing. The player has to give one up first.</summary>
        internal static Loadout Toggle(Loadout loadout, Perks perk)
        {
            Loadout changed = loadout;
            changed.Perks ^= perk;
            return changed.Equals(changed.Allowed()) ? changed : loadout;
        }

        private void Choose(Loadout loadout)
        {
            Loadout = loadout;
            PlayerPrefs.SetInt(MeleeKey, (int)loadout.Melee);
            PlayerPrefs.SetInt(RangedKey, (int)loadout.Ranged);
            PlayerPrefs.SetInt(PerksKey, (int)loadout.Perks);
        }

        private static Rect Third(int column, float y) => new(column * 216f, y, 208f, 64f);

        /// <summary>Reads names such as "Lance,Scatter,KeenEdge,DeepPouch", for tests with many clients.</summary>
        internal static Loadout Parse(string names)
        {
            var loadout = new Loadout();
            foreach (string name in names.Split(','))
            {
                if (Enum.TryParse(name, out MeleeWeapon melee))
                {
                    loadout.Melee = melee;
                }
                else if (Enum.TryParse(name, out RangedWeapon ranged))
                {
                    loadout.Ranged = ranged;
                }
                else if (Enum.TryParse(name, out Perks perk))
                {
                    loadout.Perks |= perk;
                }
                else
                {
                    Debug.LogError($"There is no weapon or perk called {name}.");
                }
            }

            return loadout.Allowed();
        }
    }
}
