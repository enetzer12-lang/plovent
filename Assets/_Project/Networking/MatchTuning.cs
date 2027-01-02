using System;
using UnityEngine;

namespace Game.Networking
{
    /// <summary>Every number that shapes an online match. Only the server uses the times.</summary>
    [Serializable]
    public sealed class MatchTuning
    {
        [Header("Match")]
        public int MinPlayers = 2;
        [Tooltip("The match ends at this score, or when the time is up.")]
        public int TargetPoints = 1500;
        public float MatchSeconds = 600f;
        [Tooltip("From the moment enough players are there until the match starts.")]
        public float FirstStartSeconds = 10f;
        [Tooltip("How long the result of a match shows before the next one starts.")]
        public float ResultSeconds = 15f;

        [Header("Objectives: a tower and a marked creature take turns")]
        public float ObjectiveSeconds = 60f;
        public float BreakSeconds = 15f;

        [Header("Points")]
        public int TowerPointsPerSecond = 5;
        [Tooltip("For the last hit on the marked creature.")]
        public int MarkedCreaturePoints = 300;
        [Tooltip("For the last hit on any other creature.")]
        public int CreaturePoints = 150;

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>A whole match with both objectives in about a minute, for tests with many clients.</summary>
        public void HurryForTests()
        {
            MatchSeconds = 50f;
            FirstStartSeconds = ResultSeconds = 5f;
            ObjectiveSeconds = 20f;
            BreakSeconds = 3f;
        }
#endif
    }
}
