using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Networking
{
    /// <summary>What the rest of the game sees of a player in a session, without any Netcode types.</summary>
    public interface IOnlinePlayer
    {
        PlayerState State { get; }

        /// <summary>Network id. <see cref="MatchState"/> names players by it.</summary>
        int Id { get; }

        /// <summary>1 to 8. What others call this player until players have names.</summary>
        int Number { get; }

        /// <summary>In the current match, or in the last one while its result shows.</summary>
        int Points { get; }

        /// <summary>True for the player this process controls.</summary>
        bool IsOwn { get; }

        /// <summary>Where to draw the player in LateUpdate. Smoother than the position in the state.</summary>
        Vector3 DrawnPosition { get; }

        /// <summary>The player who stands for this one in the local simulation, for creatures and visuals.</summary>
        SimulatedPlayer Shown { get; set; }
    }
}
