using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Networking
{
    /// <summary>A place that can become the lit tower. Hanging on a line beside it counts as being there too.</summary>
    [Serializable]
    public struct TowerSite
    {
        /// <summary>The middle of the floor that players stand on.</summary>
        public Vector3 Floor;
        public float Radius;

        /// <summary>How far above the floor a player's feet can be.</summary>
        public float Height;

        public readonly bool Contains(Vector3 feet)
        {
            // Floors are not exactly flat, and feet do not rest on them exactly.
            const float below = 0.5f;
            Vector3 offset = feet - Floor;
            return offset.y >= -below && offset.y <= Height
                && offset.x * offset.x + offset.z * offset.z <= Radius * Radius;
        }
    }

    /// <summary>Makes a scene a place for online matches: its rules and its towers.</summary>
    public sealed class MatchArena : MonoBehaviour
    {
        [SerializeField] private MatchTuning tuning = new();
        [SerializeField] private TowerSite[] towers = Array.Empty<TowerSite>();

        public MatchTuning Tuning => tuning;
        public IReadOnlyList<TowerSite> Towers => towers;

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>
        /// A whole match with both objectives in about a minute, for tests with many clients. Only the first
        /// tower is lit, because bots find it.
        /// </summary>
        public void HurryForTests()
        {
            tuning.MatchSeconds = 50f;
            tuning.FirstStartSeconds = tuning.ResultSeconds = 5f;
            tuning.ObjectiveSeconds = 20f;
            tuning.BreakSeconds = 3f;
            Array.Resize(ref towers, 1);
        }
#endif

        private void OnDrawGizmosSelected()
        {
            foreach (TowerSite tower in towers)
            {
                Gizmos.DrawWireCube(tower.Floor + Vector3.up * (tower.Height * 0.5f),
                    new Vector3(tower.Radius * 2f, tower.Height, tower.Radius * 2f));
            }
        }
    }
}
