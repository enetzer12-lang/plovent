using System;

namespace Game.Networking
{
    /// <summary>
    /// Who is in a multiplayer session. Only the session's authority changes it. Each participant keeps
    /// one slot until they leave, so a slot can decide things such as the spawn point.
    /// </summary>
    public sealed class SessionRoster
    {
        /// <summary>The most players one session holds, including a player who hosts it.</summary>
        public const int MaxPlayers = 8;

        private readonly ulong?[] slots = new ulong?[MaxPlayers];

        public int Count { get; private set; }
        public bool IsFull => Count == MaxPlayers;

        /// <summary>Gives a participant the lowest free slot. Joining again returns the slot they already have.</summary>
        /// <returns>False if the session is full.</returns>
        public bool TryJoin(ulong participant, out int slot)
        {
            if (TryGetSlot(participant, out slot))
            {
                return true;
            }

            slot = Array.IndexOf(slots, null);
            if (slot < 0)
            {
                return false;
            }

            slots[slot] = participant;
            Count++;
            return true;
        }

        /// <returns>False if the participant was not in the session.</returns>
        public bool Leave(ulong participant)
        {
            if (!TryGetSlot(participant, out int slot))
            {
                return false;
            }

            slots[slot] = null;
            Count--;
            return true;
        }

        /// <summary>Finds a participant's slot, or sets it to -1.</summary>
        public bool TryGetSlot(ulong participant, out int slot)
        {
            slot = Array.FindIndex(slots, taken => taken == participant);
            return slot >= 0;
        }
    }
}
