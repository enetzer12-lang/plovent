using System.Collections.Generic;
using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// Shows what weapons really hit: a ball with the reach of a strike for as long as it can hit, and for
    /// every shot its way and the place where it ended. Blue has not hit anything, and gold has.
    /// </summary>
    internal sealed class WeaponMarks
    {
        public const string Reach = "Strike reach";
        public const string End = "Shot end";

        private const float HitTime = 0.3f;
        private const float FadeTime = 0.12f;
        private const float WayTime = 0.4f;
        private const float EndTime = 0.8f;
        private const int ArcPoints = 14;
        private const float ArmLength = 0.53f;
        private const float ShoulderWidth = 0.2f;

        private static readonly Color Ready = new(0.05f, 0.75f, 1f);
        private static readonly Color Hit = new(1f, 0.7f, 0.08f);
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int KindId = Shader.PropertyToID("_Kind");

        /// <summary>The same numbers as in the shader.</summary>
        private enum Kind
        {
            Reach,
            Line,
            End,
        }

        private sealed class Strike
        {
            public Renderer Ball;
            public LineRenderer Arc;
            public bool Spent;
            public float Timer;
            public float ReadyUntil = float.NegativeInfinity;
            public float HitAt = float.NegativeInfinity;
        }

        private sealed class Shot
        {
            public Vector3 From;
            public Vector3 To;
            public float Started;
            public float Size;
            public bool Landed;
            public LineRenderer Core;
            public LineRenderer Halo;
            public Renderer End;
        }

        private readonly Transform parent;
        private readonly PlayerSimulation players;
        private readonly CreatureSimulation creatures;
        private readonly Material glow;
        private readonly Material light;
        private readonly Material near;
        private readonly Mesh ball;
        private readonly Dictionary<SimulatedPlayer, Strike> strikes = new();
        private readonly List<Shot> shots = new();
        private readonly MaterialPropertyBlock block = new();
        private Camera view;
        private Shot latest;

        public WeaponMarks(Transform parent, PlayerSimulation players, CreatureSimulation creatures, Material glow)
        {
            this.parent = parent;
            this.players = players;
            this.creatures = creatures;
            this.glow = glow;
            light = new Material(Resources.Load<Shader>("WeaponMark"));
            light.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Front);
            near = new Material(light);
            near.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            var mesh = new FacetMesh();
            mesh.Ball(Vector3.zero, Vector3.one, 24, 40);
            ball = mesh.Finish("Weapon mark");
        }

        public void Destroy()
        {
            Object.Destroy(light);
            Object.Destroy(near);
            Object.Destroy(ball);
        }

        /// <summary>Call it for everything that happens, in order.</summary>
        public void Note(in CombatEvent happened)
        {
            if (happened.Kind == CombatEventKind.DartFired)
            {
                latest = Fire(happened.Player, happened.Position);
                shots.Add(latest);
                return;
            }

            // What a shot hit is told right after it. A strike tells the same, but rarely at the same place.
            bool hit = happened.Kind is CombatEventKind.EmberHit or CombatEventKind.EmberBurst or CombatEventKind.PlayerStruck;
            if (latest != null && hit && Vector3.Distance(latest.To, happened.Position) < 2f * CreatureShape.EmberRadius)
            {
                latest.Landed = true;
            }

            latest = null;
        }

        public void Draw()
        {
            view = view ? view : Camera.main;
            foreach (SimulatedPlayer player in players.Players)
            {
                DrawStrike(player);
            }

            for (int i = shots.Count - 1; i >= 0; i--)
            {
                if (Time.time - shots[i].Started < EndTime)
                {
                    DrawShot(shots[i]);
                    continue;
                }

                Object.Destroy(shots[i].Core.transform.parent.gameObject);
                shots.RemoveAt(i);
            }
        }

        private void DrawStrike(SimulatedPlayer player)
        {
            if (!strikes.TryGetValue(player, out Strike strike))
            {
                strike = new Strike { Ball = Ball(Reach, parent, light), Arc = Line("Strike", parent, near) };
                strike.Arc.positionCount = ArcPoints;
                strike.Arc.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.8f, 0.9f), new Keyframe(1f, 0.2f));
                strikes.Add(player, strike);
            }

            PlayerState state = player.Current;
            CreatureTuning tuning = creatures.TuningOf(state);
            float part = (tuning.StrikeTime - state.StrikeTimer) / tuning.StrikeActiveTime;
            bool swings = state.StrikeTimer > 0f && part < 1f;
            if (swings && !state.StrikeSpent)
            {
                strike.ReadyUntil = Time.time;
            }

            // A strike can hit in its first step. Then it looks as if the one before had never ended.
            bool begins = state.StrikeTimer > strike.Timer;
            if (state.StrikeSpent && (begins || !strike.Spent))
            {
                strike.HitAt = Time.time;
            }

            strike.Spent = state.StrikeSpent;
            strike.Timer = state.StrikeTimer;
            float gold = 1f - (Time.time - strike.HitAt) / HitTime;
            float strength = gold > 0f ? gold : 1f - (Time.time - strike.ReadyUntil) / FadeTime;
            Vector3 centre = player.DrawnPosition(PlayerSimulation.DrawBlend) + Vector3.up * players.Tuning.ChestHeight;
            strike.Ball.enabled = strength > 0f;
            strike.Ball.transform.position = centre;
            strike.Ball.transform.localScale = Vector3.one * tuning.StrikeReach;
            Color color = gold > 0f ? Hit : Ready;
            Paint(strike.Ball, Kind.Reach, color, strength);

            strike.Arc.enabled = swings;
            if (!swings)
            {
                return;
            }

            Paint(strike.Arc, Kind.Line, color, 0.9f);
            Vector3 flight = Vector3.ProjectOnPlane(state.Velocity, Vector3.up);
            Vector3 ahead = state.MoveInput.sqrMagnitude > 0.01f ? state.MoveInput : flight.sqrMagnitude > 0.1f ? flight : Vector3.forward;
            Quaternion plane = Quaternion.LookRotation(ahead) * Quaternion.Euler(0f, 0f, 24f);
            for (int i = 0; i < ArcPoints; i++)
            {
                float angle = Mathf.Lerp(-120f, 120f, part) - (ArcPoints - 1 - i) * 7f;
                strike.Arc.SetPosition(i, centre + plane * (Quaternion.Euler(0f, angle, 0f) * Vector3.forward * tuning.StrikeReach));
            }
        }

        private Shot Fire(SimulatedPlayer player, Vector3 end)
        {
            Vector3 chest = player.DrawnPosition(PlayerSimulation.DrawBlend) + Vector3.up * players.Tuning.ChestHeight;
            Vector3 aim = (end - chest).normalized;
            Transform root = new GameObject("Shot").transform;
            root.SetParent(parent, false);

            // A stronger shot looks bigger, and a dart has the size 1.
            return new Shot
            {
                // The launcher is on the left wrist, because the right hand holds the line.
                From = chest + aim * ArmLength - Vector3.Cross(Vector3.up, aim).normalized * ShoulderWidth,
                To = end,
                Started = Time.time,
                Size = Mathf.Pow(creatures.TuningOf(player.Current).DartDamage / creatures.Tuning.DartDamage, 0.35f),
                Core = Line("Way", root, glow),
                Halo = Line("Light of the way", root, near),
                End = Ball(End, root, near),
            };
        }

        /// <summary>The shot has already hit. Its way stays for a moment, and then runs after it.</summary>
        private void DrawShot(Shot shot)
        {
            float age = Time.time - shot.Started;
            float left = 1f - age / EndTime;
            float run = age / WayTime;
            Color color = shot.Landed ? Hit : Ready;
            Vector3 tail = Vector3.Lerp(shot.From, shot.To, run * run);
            shot.Core.enabled = shot.Halo.enabled = run < 1f;
            Stretch(shot.Core, tail, shot.To, shot.Size, 0.02f, 0.0025f);
            Stretch(shot.Halo, tail, shot.To, shot.Size, 0.1f, 0.013f);
            Paint(shot.Halo, Kind.Line, color, 0.9f);

            shot.End.transform.position = shot.To;
            shot.End.transform.localScale = Vector3.one * ((0.1f + 0.008f * Distance(shot.To)) * shot.Size * Mathf.Sqrt(left));
            Paint(shot.End, Kind.End, color, 0.95f);
        }

        /// <summary>Further away it gets wider, or it would be too thin to see.</summary>
        private void Stretch(LineRenderer line, Vector3 from, Vector3 to, float size, float near, float perMetre)
        {
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startWidth = (near + perMetre * Distance(from)) * size;
            line.endWidth = (near + perMetre * Distance(to)) * size;
        }

        private float Distance(Vector3 point)
        {
            return view ? Vector3.Distance(view.transform.position, point) : 0f;
        }

        private void Paint(Renderer target, Kind kind, Color color, float strength)
        {
            color.a = strength;
            block.SetColor(ColorId, color);
            block.SetFloat(KindId, (float)kind);
            target.SetPropertyBlock(block);
        }

        private Renderer Ball(string name, Transform under, Material material)
        {
            var made = new GameObject(name);
            made.transform.SetParent(under, false);
            made.AddComponent<MeshFilter>().sharedMesh = ball;
            return Dress(made.AddComponent<MeshRenderer>(), material);
        }

        private static LineRenderer Line(string name, Transform under, Material material)
        {
            var made = new GameObject(name);
            made.transform.SetParent(under, false);
            return Dress(made.AddComponent<LineRenderer>(), material);
        }

        private static T Dress<T>(T renderer, Material material) where T : Renderer
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }
    }
}
