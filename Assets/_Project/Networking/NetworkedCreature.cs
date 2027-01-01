using Game.Core;
using Unity.Netcode;

namespace Game.Networking
{
    /// <summary>
    /// One creature in a multiplayer session. It only carries the newest step that the server decided.
    /// Clients mark it as predicted, because Netcode hands out the values of other objects late.
    /// </summary>
    public partial class NetworkedCreature : GhostBehaviour
    {
        private GhostField<int> number;
        private GhostField<int> herd;
        private GhostField<uint> tick;
        private GhostField<CreatureState> state;
        private GhostField<int> prey;
        private GhostField<int> struckBy;

        /// <summary>Its place in the herd.</summary>
        public int Number => number.Value;

        /// <summary>Counts the herds, because a new one starts somewhere else.</summary>
        public int Herd => herd.Value;

        /// <summary>The step that <see cref="State"/> belongs to. It lies ahead of the server's own step.</summary>
        public uint Tick => tick.Value;
        public CreatureState State => state.Value;

        /// <summary>Network id of the player it hunts, or 0.</summary>
        public int Prey => prey.Value;

        /// <summary>Network id of the player who struck it last, or 0.</summary>
        public int StruckBy => struckBy.Value;

        public override void OnGhostSpawn()
        {
            NetworkSession.Active.Herd.Add(this);
        }

        public override void OnGhostDespawn()
        {
            if (NetworkSession.Active)
            {
                NetworkSession.Active.Herd.Remove(this);
            }
        }

        /// <summary>Server only.</summary>
        internal void SetNumber(int place)
        {
            number.Value = place;
        }

        /// <summary>Server only.</summary>
        internal void Publish(int ownHerd, uint decidedTick, in CreatureState decided, int hunted, int striker)
        {
            herd.Value = ownHerd;
            tick.Value = decidedTick;
            state.Value = decided;
            prey.Value = hunted;
            struckBy.Value = striker;
        }
    }
}
