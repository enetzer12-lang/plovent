using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>The streets that creatures may walk along: points, and straight links between them.</summary>
    [Serializable]
    public sealed class CreaturePaths
    {
        [SerializeField] private Vector3[] points = Array.Empty<Vector3>();
        [SerializeField] private Vector2Int[] links = Array.Empty<Vector2Int>();

        private List<int>[] neighbours;
        private float[,] distances;

        public CreaturePaths()
        {
        }

        public CreaturePaths(Vector3[] points, Vector2Int[] links)
        {
            this.points = points;
            this.links = links;
        }

        public IReadOnlyList<Vector3> Points => points;
        public IReadOnlyList<Vector2Int> Links => links;

        public IReadOnlyList<int> Neighbours(int point)
        {
            Prepare();
            return neighbours[point];
        }

        /// <summary>Length of the shortest way between two points.</summary>
        public float Distance(int from, int to)
        {
            Prepare();
            return distances[from, to];
        }

        public int Nearest(Vector3 position)
        {
            int best = 0;
            for (int i = 1; i < points.Length; i++)
            {
                if ((points[i] - position).sqrMagnitude < (points[best] - position).sqrMagnitude)
                {
                    best = i;
                }
            }

            return best;
        }

        /// <summary>The point with the longest way to all of the given ones, for spreading creatures out.</summary>
        public int Furthest(IReadOnlyList<int> others)
        {
            Prepare();
            int best = 0;
            float longest = float.NegativeInfinity;
            for (int i = 0; i < points.Length; i++)
            {
                float nearest = float.PositiveInfinity;
                foreach (int other in others)
                {
                    nearest = Mathf.Min(nearest, distances[i, other]);
                }

                if (nearest > longest)
                {
                    longest = nearest;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>The neighbour that starts the shortest way to a goal.</summary>
        public int StepTowards(int from, int goal)
        {
            int best = from;
            float shortest = float.PositiveInfinity;
            foreach (int next in Neighbours(from))
            {
                float length = distances[from, next] + distances[next, goal];
                if (length < shortest)
                {
                    shortest = length;
                    best = next;
                }
            }

            return best;
        }

        /// <summary>Works out every shortest way once. There are few points and they never move.</summary>
        private void Prepare()
        {
            if (neighbours != null)
            {
                return;
            }

            int count = points.Length;
            neighbours = new List<int>[count];
            distances = new float[count, count];
            for (int i = 0; i < count; i++)
            {
                neighbours[i] = new List<int>();
                for (int j = 0; j < count; j++)
                {
                    distances[i, j] = i == j ? 0f : float.PositiveInfinity;
                }
            }

            foreach (Vector2Int link in links)
            {
                neighbours[link.x].Add(link.y);
                neighbours[link.y].Add(link.x);
                distances[link.x, link.y] = distances[link.y, link.x] = Vector3.Distance(points[link.x], points[link.y]);
            }

            for (int via = 0; via < count; via++)
            {
                for (int i = 0; i < count; i++)
                {
                    for (int j = 0; j < count; j++)
                    {
                        distances[i, j] = Mathf.Min(distances[i, j], distances[i, via] + distances[via, j]);
                    }
                }
            }
        }
    }
}
