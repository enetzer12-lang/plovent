using System;
using System.Linq;
using System.Reflection;
using Game.Core;
using Game.Networking;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Fails when someone adds a field to PlayerCommand and forgets the network.</summary>
    public sealed class NetworkedCommandTests
    {
        private static readonly FieldInfo[] Fields = typeof(PlayerCommand).GetFields(BindingFlags.Public | BindingFlags.Instance);

        [Test]
        public void EveryFieldOfACommand_ArrivesUnchanged()
        {
            foreach (FieldInfo field in Fields)
            {
                object sent = new PlayerCommand();
                field.SetValue(sent, Example(field.FieldType));
                PlayerCommand arrived = NetworkedCommand.From((PlayerCommand)sent).ToCommand();
                Assert.That(arrived, Is.EqualTo(sent), field.Name);
            }
        }

        [Test]
        public void EveryButton_IsKeptFromAnEarlierReadingOfTheSameTick()
        {
            foreach (FieldInfo button in Fields.Where(field => field.FieldType == typeof(bool)))
            {
                object pressed = new PlayerCommand();
                button.SetValue(pressed, true);
                NetworkedCommand merged = default(NetworkedCommand).WithPressesOf(NetworkedCommand.From((PlayerCommand)pressed));
                Assert.That(merged.ToCommand(), Is.EqualTo(pressed), button.Name);
            }
        }

        [Test]
        public void ATappedShot_KeepsItsDirection()
        {
            var tapped = new PlayerCommand { Fire = true, FireAim = Vector3.right };
            Assert.That(default(NetworkedCommand).WithPressesOf(NetworkedCommand.From(tapped)).ToCommand(), Is.EqualTo(tapped));
            var later = new PlayerCommand { Fire = true, FireAim = Vector3.up };
            Assert.That(NetworkedCommand.From(later).WithPressesOf(NetworkedCommand.From(tapped)).ToCommand(), Is.EqualTo(later));
        }

        private static object Example(Type type) =>
            type == typeof(bool) ? true
            : type == typeof(float) ? 12.5f
            : type == typeof(Vector2) ? new Vector2(0.25f, -0.5f)
            : type == typeof(Vector3) ? new Vector3(0.25f, -0.5f, 2f)
            : type == typeof(Loadout) ? new Loadout { Melee = MeleeWeapon.Maul, Ranged = RangedWeapon.Scatter, Perks = Perks.KeenEdge }
            : throw new NotSupportedException($"Add an example value for {type}.");
    }
}
