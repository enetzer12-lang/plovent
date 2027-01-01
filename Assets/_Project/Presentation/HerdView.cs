using System.Collections.Generic;
using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>Draws every creature and the effects of fighting them: strikes, shards and shock waves.</summary>
    [DefaultExecutionOrder(60)]
    public sealed class HerdView : MonoBehaviour
    {
        private const float WaveTime = 0.45f;
        private const float ShardTime = 1.1f;
        private const int ArcPoints = 14;

        [SerializeField] private PlayerSimulation players;
        [SerializeField] private CreatureSimulation creatures;
        [SerializeField] private Material hide;
        [SerializeField] private Material slate;
        [SerializeField] private Material bone;
        [SerializeField] private Material glow;

        private sealed class Shard
        {
            public Transform Body;
            public Vector3 Velocity;
            public float Age;
        }

        private readonly Dictionary<SimulatedCreature, CreatureView> views = new();
        private readonly Dictionary<SimulatedPlayer, LineRenderer> arcs = new();
        private readonly List<Shard> shards = new();
        private readonly List<(Transform ring, float started)> waves = new();
        private CreatureMeshes meshes;

        private void OnEnable()
        {
            meshes = new CreatureMeshes(hide, slate, bone, glow);
            creatures.Happened += Show;
            ShowHerd();
        }

        private void OnDisable()
        {
            creatures.Happened -= Show;
            foreach (Transform child in transform)
            {
                Destroy(child.gameObject);
            }

            views.Clear();
            arcs.Clear();
            shards.Clear();
            waves.Clear();
            meshes.Destroy();
        }

        private void ShowHerd()
        {
            foreach (CreatureView view in views.Values)
            {
                Destroy(view.gameObject);
            }

            views.Clear();
            foreach (SimulatedCreature creature in creatures.Creatures)
            {
                var view = new GameObject("Lanternback").AddComponent<CreatureView>();
                view.transform.SetParent(transform, false);
                view.Bind(creature, creatures.Tuning, meshes);
                views.Add(creature, view);
            }
        }

        private void Show(CombatEvent happened)
        {
            switch (happened.Kind)
            {
                case CombatEventKind.HerdArrived:
                    ShowHerd();
                    break;
                case CombatEventKind.EmberHit:
                    FlashNearest(happened.Position);
                    Scatter(happened.Position, 5, 7f);
                    break;
                case CombatEventKind.EmberBurst:
                    Scatter(happened.Position, 22, 14f);
                    break;
                case CombatEventKind.StompLanded:
                    Transform ring = Piece("Shock wave", meshes.ShockWave, happened.Position + Vector3.up * 0.15f);
                    waves.Add((ring, Time.time));
                    break;
            }
        }

        private void FlashNearest(Vector3 position)
        {
            CreatureView nearest = null;
            foreach (CreatureView view in views.Values)
            {
                if (nearest == null || (view.transform.position - position).sqrMagnitude
                    < (nearest.transform.position - position).sqrMagnitude)
                {
                    nearest = view;
                }
            }

            if (nearest != null)
            {
                nearest.Flash(position);
            }
        }

        private void Scatter(Vector3 position, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                Transform body = Piece("Shard", meshes.Shard, position);
                body.rotation = Random.rotation;
                shards.Add(new Shard { Body = body, Velocity = (Random.onUnitSphere + Vector3.up * 0.5f) * (speed * Random.Range(0.5f, 1f)) });
            }
        }

        private Transform Piece(string pieceName, Mesh mesh, Vector3 position)
        {
            var piece = new GameObject(pieceName);
            piece.transform.SetParent(transform, false);
            piece.transform.position = position;
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterial = glow;
            return piece.transform;
        }

        private void LateUpdate()
        {
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                float part = (Time.time - waves[i].started) / WaveTime;
                waves[i].ring.localScale = Vector3.one * (creatures.Tuning.StompRange * Mathf.Sqrt(Mathf.Clamp01(part)));
                if (part >= 1f)
                {
                    Destroy(waves[i].ring.gameObject);
                    waves.RemoveAt(i);
                }
            }

            for (int i = shards.Count - 1; i >= 0; i--)
            {
                Shard shard = shards[i];
                shard.Age += Time.deltaTime;
                shard.Velocity += Vector3.down * (20f * Time.deltaTime);
                shard.Body.position += shard.Velocity * Time.deltaTime;
                shard.Body.Rotate(400f * Time.deltaTime, 250f * Time.deltaTime, 0f);
                shard.Body.localScale = Vector3.one * Mathf.Clamp01(1.3f * (1f - shard.Age / ShardTime));
                if (shard.Age >= ShardTime)
                {
                    Destroy(shard.Body.gameObject);
                    shards.RemoveAt(i);
                }
            }

            foreach (SimulatedPlayer player in players.Players)
            {
                DrawStrike(player);
            }
        }

        /// <summary>A bright arc that sweeps around the striking player.</summary>
        private void DrawStrike(SimulatedPlayer player)
        {
            if (!arcs.TryGetValue(player, out LineRenderer arc))
            {
                arc = new GameObject("Strike").AddComponent<LineRenderer>();
                arc.transform.SetParent(transform, false);
                arc.sharedMaterial = glow;
                arc.positionCount = ArcPoints;
                arc.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.8f, 0.34f), new Keyframe(1f, 0.05f));
                arcs.Add(player, arc);
            }

            PlayerState state = player.Current;
            CreatureTuning tuning = creatures.Tuning;
            float part = (tuning.StrikeTime - state.StrikeTimer) / tuning.StrikeActiveTime;
            arc.enabled = state.StrikeTimer > 0f && part < 1f;
            if (!arc.enabled)
            {
                return;
            }

            Vector3 flight = Vector3.ProjectOnPlane(state.Velocity, Vector3.up);
            Vector3 ahead = state.MoveInput.sqrMagnitude > 0.01f ? state.MoveInput : flight.sqrMagnitude > 0.1f ? flight : Vector3.forward;
            Quaternion plane = Quaternion.LookRotation(ahead) * Quaternion.Euler(0f, 0f, 24f);
            Vector3 centre = player.DrawnPosition(PlayerSimulation.DrawBlend) + Vector3.up * players.Tuning.ChestHeight;
            for (int i = 0; i < ArcPoints; i++)
            {
                float angle = Mathf.Lerp(-120f, 120f, part) - (ArcPoints - 1 - i) * 7f;
                arc.SetPosition(i, centre + plane * (Quaternion.Euler(0f, angle, 0f) * Vector3.forward * (tuning.StrikeReach * 0.8f)));
            }
        }
    }
}
