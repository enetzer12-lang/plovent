using Unity.Netcode;

namespace Game.Networking
{
    /// <summary>
    /// The match of a multiplayer session. It only carries what the server decided. It is predicted for the
    /// same reason as <see cref="NetworkedCreature"/>: clients then get new values without a delay.
    /// </summary>
    public partial class NetworkedMatch : GhostBehaviour
    {
        private GhostField<MatchState> state;

        public MatchState State => state.Value;

        public override void OnGhostSpawn()
        {
            NetworkSession.Active.Match.Attach(this);
        }

        /// <summary>Server only.</summary>
        internal void Publish(in MatchState decided)
        {
            state.Value = decided;
        }
    }
}
