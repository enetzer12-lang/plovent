using Game.Core;

namespace Game.Gameplay
{
    /// <summary>
    /// Where a player was in the last steps. Everyone sees the others a little in the past, so a server has to
    /// look there to judge whether somebody hit what they saw.
    /// </summary>
    public sealed class PlayerTrail
    {
        /// <summary>
        /// 0.5 s. Looking back further would help players with a slow connection, but the others would be hit
        /// long after they had found cover.
        /// </summary>
        public const uint Longest = 25;

        private const uint Kept = Longest + 7;

        private readonly PlayerState[] states = new PlayerState[Kept];
        private uint first;
        private uint newest;

        /// <summary>Remembers the player after the given step. Call it in order.</summary>
        /// <param name="ticks">Usually 1. More when the server combined steps.</param>
        public void Record(uint tick, uint ticks, in PlayerState state)
        {
            uint start = tick - ticks + 1;
            if (newest == 0 || start > newest + 1)
            {
                first = start;
            }

            for (uint step = start; step <= tick; step++)
            {
                states[step % Kept] = state;
            }

            newest = tick;
        }

        /// <summary>Forgets everything, because the player is suddenly somewhere else.</summary>
        public void Clear() => first = newest = 0;

        /// <returns>False if the player was not there yet.</returns>
        public bool TryRecall(uint tick, out PlayerState state)
        {
            uint latest = tick > newest ? newest : tick;
            state = states[latest % Kept];
            return newest != 0 && latest >= first && latest + Kept > newest;
        }
    }
}
