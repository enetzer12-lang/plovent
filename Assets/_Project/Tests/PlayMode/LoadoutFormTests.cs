using Game.Core;
using Game.Modes;
using NUnit.Framework;

namespace Game.Tests.PlayMode
{
    /// <summary>Choosing in the loadout menu.</summary>
    public sealed class LoadoutFormTests
    {
        [Test]
        public void AThirdPerk_IsRefusedUntilOneIsGivenUp()
        {
            Loadout loadout = LoadoutForm.Toggle(LoadoutForm.Toggle(default, Perks.KeenEdge), Perks.DeepPouch);
            Assert.That(loadout.Perks, Is.EqualTo(Perks.KeenEdge | Perks.DeepPouch));
            Assert.That(LoadoutForm.Toggle(loadout, Perks.QuickReel), Is.EqualTo(loadout));
            loadout = LoadoutForm.Toggle(LoadoutForm.Toggle(loadout, Perks.KeenEdge), Perks.QuickReel);
            Assert.That(loadout.Perks, Is.EqualTo(Perks.QuickReel | Perks.DeepPouch));
        }

        [Test]
        public void ALoadout_CanBeNamedForTests()
        {
            var expected = new Loadout { Melee = MeleeWeapon.Lance, Ranged = RangedWeapon.Scatter, Perks = Perks.KeenEdge | Perks.DeepPouch };
            Assert.That(LoadoutForm.Parse("Lance,Scatter,KeenEdge,DeepPouch"), Is.EqualTo(expected));
        }
    }
}
