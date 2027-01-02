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

        private static readonly Color Hot = new(1f, 0.2f, 0.15f);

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
        private readonly List<Shard> shards = new();
        private readonly List<(Transform ring, float started, float radius)> waves = new();
        private readonly Dictionary<int, Transform> bolts = new();
        private readonly List<int> finishedBolts = new();
        private MaterialPropertyBlock hot;
        private CreatureMeshes meshes;
        private WeaponMarks marks;

        private void OnEnable()
        {
            meshes = new CreatureMeshes(hide, slate, bone, glow);
            hot = new MaterialPropertyBlock();
            hot.SetColor("_BaseColor", Hot);
            hot.SetColor("_EmissionColor", Hot.linear * 5f);
            marks = new WeaponMarks(transform, players, creatures, glow);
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
            shards.Clear();
            waves.Clear();
            bolts.Clear();
            meshes.Destroy();
            marks.Destroy();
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
                views.Add(creature, CreatureView.Create(creature, creatures, meshes, transform));
            }
        }

        private void Show(CombatEvent happened)
        {
            marks.Note(happened);
            switch (happened.Kind)
            {
                case CombatEventKind.HerdArrived:
                case CombatEventKind.HerdReplaced:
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
                case CombatEventKind.CreatureFell:
                    Wave(happened.Position + Vector3.up * 0.15f, Quaternion.identity, happened.Amount);
                    break;
                case CombatEventKind.StabLanded:
                    Wave(happened.Position + Vector3.up * 0.15f, Quaternion.identity, happened.Amount);
                    Scatter(happened.Position, 6, 7f);
                    break;
                case CombatEventKind.ArmourStruck:
                    Scatter(happened.Position, 4, 6f);
                    break;
                case CombatEventKind.EmbersRelit:
                    Wave(happened.Position, Quaternion.identity, 4f);
                    break;
                case CombatEventKind.PulseLanded:
                    // Three rings around the body, so that it reads as a ball from every side.
                    float radius = happened.Amount;
                    Wave(happened.Position, Quaternion.identity, radius);
                    Wave(happened.Position, Quaternion.Euler(70f, 0f, 0f), radius);
                    Wave(happened.Position, Quaternion.Euler(0f, 0f, 70f), radius);
                    break;
                case CombatEventKind.PlayerStruck:
                    Scatter(happened.Position, 7, 8f);
                    break;
                case CombatEventKind.DartBlocked:
                    Scatter(happened.Position, 2, 4f);
                    break;
                case CombatEventKind.BoltBurst:
                    Scatter(happened.Position, 6, 9f);
                    break;
            }
        }

        private void Wave(Vector3 centre, Quaternion rotation, float radius)
        {
            Transform ring = Piece("Shock wave", meshes.ShockWave, centre);
            ring.rotation = rotation;
            waves.Add((ring, Time.time, radius));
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
                waves[i].ring.localScale = Vector3.one * (waves[i].radius * Mathf.Sqrt(Mathf.Clamp01(part)));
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

            DrawBolts();
            marks.Draw();
        }

        private void DrawBolts()
        {
            finishedBolts.AddRange(bolts.Keys);
            float ahead = (creatures.DrawBlend - 1f) * Time.fixedDeltaTime;
            foreach (EmberBolt bolt in creatures.Bolts)
            {
                finishedBolts.Remove(bolt.Id);
                if (!bolts.TryGetValue(bolt.Id, out Transform shown))
                {
                    shown = Piece("Ember bolt", meshes.Bolt, bolt.Position);
                    shown.GetComponent<Renderer>().SetPropertyBlock(hot);
                    var trail = shown.gameObject.AddComponent<TrailRenderer>();
                    trail.sharedMaterial = glow;
                    trail.SetPropertyBlock(hot);
                    trail.time = 0.2f;
                    trail.startWidth = 0.8f;
                    trail.endWidth = 0f;
                    bolts.Add(bolt.Id, shown);
                }

                shown.SetPositionAndRotation(bolt.Position + bolt.Velocity * ahead, Quaternion.LookRotation(bolt.Velocity));
            }

            foreach (int id in finishedBolts)
            {
                Destroy(bolts[id].gameObject);
                bolts.Remove(id);
            }

            finishedBolts.Clear();
        }
    }
}
