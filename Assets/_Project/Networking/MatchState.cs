using System;

namespace Game.Networking
{
    public enum MatchPhase
    {
        /// <summary>There are not enough players.</summary>
        Waiting,

        /// <summary>Counts down to the next match, and shows the result of the last one if there was one.</summary>
        Starting,
        Playing,
    }

    public enum ObjectiveKind
    {
        None,
        Tower,
        Creature,
    }

    /// <summary>Everything about a match that the players need to know, except for their points. Times are network steps.</summary>
    [Serializable]
    public struct MatchState
    {
        /// <summary>The <see cref="Holder"/> of a tower with several players on it. Nobody scores then.</summary>
        public const int Contested = -1;

        public MatchPhase Phase;

        /// <summary>When the next match starts, or when this one did. Everyone returns to their spawn point then.</summary>
        public uint Starts;

        /// <summary>When the time of this match is up.</summary>
        public uint Ends;

        /// <summary>A match has just ended, so <see cref="MatchPhase.Starting"/> shows its result.</summary>
        public bool HasResult;

        /// <summary>Network id of the player who won the last match, or 0 if nobody scored.</summary>
        public int Winner;

        public ObjectiveKind Objective;

        /// <summary>Which tower, or which creature of the herd.</summary>
        public int Target;

        /// <summary>When this objective ends. Without one, when the next begins.</summary>
        public uint ObjectiveEnds;

        /// <summary>Network id of the only player on the tower, 0 for nobody, or <see cref="Contested"/>.</summary>
        public int Holder;
    }
}
