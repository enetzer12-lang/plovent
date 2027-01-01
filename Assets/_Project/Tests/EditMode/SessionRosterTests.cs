using Game.Networking;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class SessionRosterTests
    {
        [Test]
        public void EightPlayersJoin_AndTheNinthIsRefused()
        {
            SessionRoster roster = Full();

            Assert.That(roster.Count, Is.EqualTo(8));
            Assert.That(roster.IsFull, Is.True);
            Assert.That(roster.TryJoin(200, out int slot), Is.False);
            Assert.That(slot, Is.EqualTo(-1));
            Assert.That(roster.Count, Is.EqualTo(8));
        }

        [Test]
        public void Leaving_FreesOnlyThatSlot()
        {
            SessionRoster roster = Full();

            Assert.That(roster.Leave(103), Is.True);
            Assert.That(roster.TryGetSlot(103, out _), Is.False);
            Assert.That(roster.TryGetSlot(104, out int neighbour), Is.True);
            Assert.That(neighbour, Is.EqualTo(4));

            Assert.That(roster.TryJoin(200, out int slot), Is.True);
            Assert.That(slot, Is.EqualTo(3));
        }

        [Test]
        public void JoiningTwice_KeepsTheSameSlot()
        {
            SessionRoster roster = Full();

            Assert.That(roster.TryJoin(105, out int slot), Is.True);
            Assert.That(slot, Is.EqualTo(5));
            Assert.That(roster.Count, Is.EqualTo(8));
        }

        [Test]
        public void LeavingWithoutHavingJoined_ChangesNothing()
        {
            var roster = new SessionRoster();

            Assert.That(roster.Leave(0), Is.False);
            Assert.That(roster.Count, Is.Zero);
        }

        /// <summary>Participants 100 to 107, in slots 0 to 7.</summary>
        private static SessionRoster Full()
        {
            var roster = new SessionRoster();
            for (int i = 0; i < SessionRoster.MaxPlayers; i++)
            {
                Assert.That(roster.TryJoin((ulong)(100 + i), out int slot), Is.True);
                Assert.That(slot, Is.EqualTo(i));
            }

            return roster;
        }
    }
}
