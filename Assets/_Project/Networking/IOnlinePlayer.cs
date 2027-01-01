using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Networking
{
    /// <summary>What the rest of the game sees of a player in a session, without any Netcode types.</summary>
    public interface IOnlinePlayer
    {
        PlayerState State { get; }

        /// <summary>True for the player this process controls.</summary>
        bool IsOwn { get; }

        /// <summary>Where to draw the player in LateUpdate. Smoother than the position in the state.</summary>
        Vector3 DrawnPosition { get; }

        /// <summary>The player who stands for this one in the local simulation, for creatures and visuals.</summary>
        SimulatedPlayer Shown { get; set; }
    }
}
