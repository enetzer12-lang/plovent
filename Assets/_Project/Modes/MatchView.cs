using System.Collections.Generic;
using System.Linq;
using Game.Gameplay;
using Game.Networking;
using Game.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Modes
{
    /// <summary>
    /// Shows the online match: time and points at the top, a beam of light and a marker at the objective, and
    /// the list of players between matches or while its button is held. It only reads the match.
    /// </summary>
    [DefaultExecutionOrder(120)]
    public sealed class MatchView : MonoBehaviour
    {
        private const float BeamHeight = 160f;
        private const float BeamWidth = 0.9f;
        private const int RingPoints = 48;
        private const float GainTime = 1.6f;
        private const float HeadlineHeight = 38f;

        // Holding a tower pays in steps of one, which would flicker.
        private const int SmallestShownGain = 50;

        private static readonly Color Gold = new Color32(255, 205, 105, 255);

        [SerializeField] private MatchArena arena;
        [SerializeField] private PrototypeSession session;
        [SerializeField] private CreatureSimulation creatures;
        [SerializeField] private Material glow;

        private readonly List<IOnlinePlayer> ranking = new();
        private InputAction showScores;
        private MaterialPropertyBlock light;
        private LineRenderer beam;
        private LineRenderer ring;
        private Camera view;
        private CombatHud combat;
        private IOnlinePlayer own;
        private Vector3? target;
        private int seenPoints;
        private int gained;
        private float gainedUntil;
        private GUIStyle small;
        private GUIStyle large;

        private static MatchState State => NetworkSession.Active.Match.State;

        /// <summary>The notice about a restart of the server is above this.</summary>
        private static float ScoreTop => NetworkSession.Active.RestartsIn == null ? 16f : 16f + 40f / HudInk.Scale;
        private static float HeadlineTop => ScoreTop + (State.Phase == MatchPhase.Playing ? 62f : 0f);

        private void Awake()
        {
            showScores = new InputAction("Show scores", InputActionType.Button, "<Keyboard>/tab");
            showScores.AddBinding("<Gamepad>/dpad/up");
            light = new MaterialPropertyBlock();
            combat = FindAnyObjectByType<CombatHud>(FindObjectsInactive.Include);
            beam = Line("Objective beam", 2, BeamWidth);
            ring = Line("Objective ring", RingPoints, 0.25f);
            ring.loop = true;
        }

        private void OnEnable() => showScores.Enable();

        private void OnDisable() => showScores.Disable();

        private LineRenderer Line(string lineName, int points, float width)
        {
            var line = new GameObject(lineName).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = glow;
            line.positionCount = points;
            line.startWidth = line.endWidth = width;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.enabled = false;
            return line;
        }

        private void LateUpdate()
        {
            NetworkSession network = NetworkSession.Active;
            own = null;
            ranking.Clear();
            if (network && network.Phase == SessionPhase.Online && network.Match.Exists)
            {
                // Whoever won by having the same points first must not be listed second.
                ranking.AddRange(network.Players.OrderByDescending(player => State.HasResult && player.Id == State.Winner)
                    .ThenByDescending(player => player.Points)
                    .ThenBy(player => player.Number));
                own = ranking.Find(player => player.IsOwn);
            }

            NotePoints();
            target = own == null ? null : FindTarget();
            if (combat)
            {
                // Its name and bars are where the marker would be, so the mark goes beside the name.
                bool facesMarked = target != null && State.Objective == ObjectiveKind.Creature && combat.Target?.Id == State.Target;
                combat.Mark = facesMarked ? ObjectiveColour() : null;
                combat.TopSpace = own == null ? 0f : HeadlineTop + HeadlineHeight;
            }

            beam.enabled = target != null;
            ring.enabled = target != null && State.Objective == ObjectiveKind.Tower;
            if (target is { } place)
            {
                Color colour = ObjectiveColour();
                light.SetColor("_BaseColor", colour);
                light.SetColor("_EmissionColor", colour.linear * 3f);
                beam.SetPropertyBlock(light);
                ring.SetPropertyBlock(light);
                beam.SetPosition(0, place);
                beam.SetPosition(1, place + Vector3.up * BeamHeight);
                for (int i = 0; ring.enabled && i < RingPoints; i++)
                {
                    Vector3 side = Quaternion.Euler(0f, i * 360f / RingPoints, 0f) * Vector3.forward;
                    ring.SetPosition(i, place + side * arena.Towers[State.Target].Radius);
                }
            }
        }

        private void NotePoints()
        {
            int points = own?.Points ?? 0;
            if (points - seenPoints >= SmallestShownGain)
            {
                gained = points - seenPoints;
                gainedUntil = Time.time + GainTime;
            }

            seenPoints = points;
        }

        private Vector3? FindTarget()
        {
            switch (State.Objective)
            {
                case ObjectiveKind.Tower when State.Target < arena.Towers.Count:
                    return arena.Towers[State.Target].Floor;
                case ObjectiveKind.Creature when creatures && State.Target < creatures.Creatures.Count:
                    SimulatedCreature creature = creatures.Creatures[State.Target];
                    return creature.DrawnPosition(creatures.DrawBlend)
                        + Vector3.up * (creature.Current.Body.Top + 2f - creature.DrawnDrop(creatures.DrawBlend));
                default:
                    return null;
            }
        }

        private Color ObjectiveColour()
        {
            return State.Objective == ObjectiveKind.Creature || State.Holder == own.Id ? Gold
                : State.Holder == 0 ? HudInk.Ice
                : HudInk.Alarm;
        }

        private string NameOf(int id)
        {
            IOnlinePlayer player = ranking.Find(candidate => candidate.Id == id);
            return player == null ? "A player who left" : NameOf(player);
        }

        private static string NameOf(IOnlinePlayer player) => player.IsOwn ? "You" : $"Player {player.Number}";

        private string Headline()
        {
            switch (State.Phase)
            {
                case MatchPhase.Waiting:
                    return "The match starts when another player joins";
                case MatchPhase.Starting:
                    return $"{(State.HasResult ? "Next match" : "Match starts")} in {Seconds(State.Starts)}";
            }

            switch (State.Objective)
            {
                case ObjectiveKind.Tower:
                    string holder = State.Holder == 0 ? "Hold the lit tower"
                        : State.Holder == MatchState.Contested ? "Tower contested: nobody scores"
                        : State.Holder == own.Id ? "You hold the tower"
                        : $"{NameOf(State.Holder)} holds the tower";
                    return $"{holder}   {Clock(State.ObjectiveEnds)}";
                case ObjectiveKind.Creature:
                    return $"Kill the marked creature   {Clock(State.ObjectiveEnds)}";
                default:
                    return $"Next objective in {Seconds(State.ObjectiveEnds)}";
            }
        }

        private static int Seconds(uint tick) => Mathf.CeilToInt(OnlineMatch.SecondsUntil(tick));

        private static string Clock(uint tick)
        {
            int seconds = Seconds(tick);
            return $"{seconds / 60}:{seconds % 60:00}";
        }

        private void OnGUI()
        {
            if (own == null || session.MenuOpen || Event.current.type != EventType.Repaint)
            {
                return;
            }

            small ??= new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
            large ??= new GUIStyle(small) { fontSize = 36 };
            float scale = HudInk.Scale;
            Vector2 size = new Vector2(Screen.width, Screen.height) / scale;
            Matrix4x4 saved = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            if (State.Phase == MatchPhase.Playing)
            {
                DrawScore(new Vector2(size.x * 0.5f, ScoreTop));
            }

            Write(new Rect(size.x * 0.5f - 260f, HeadlineTop, 520f, HeadlineHeight), Headline(), small, HudInk.Ivory);
            bool markedByName = combat && combat.ShowingHealth && combat.Mark != null;
            if (target is { } place && !markedByName)
            {
                DrawMarker(place, size);
            }

            if (Time.time < gainedUntil)
            {
                Write(new Rect(size.x * 0.5f - 90f, size.y * 0.32f, 180f, 52f), $"+{gained}", large, Gold);
            }

            if (showScores.IsPressed() || State.HasResult)
            {
                DrawRanking(size);
            }

            GUI.matrix = saved;
        }

        /// <summary>Your points, the time left, and the best of the others.</summary>
        private void DrawScore(Vector2 top)
        {
            IOnlinePlayer rival = ranking.Find(player => !player.IsOwn);
            bool leads = own.Points > 0 && ranking[0] == own;
            Write(new Rect(top.x - 290f, top.y, 200f, 54f), $"You: {own.Points}", small, leads ? Gold : HudInk.Ivory);
            Write(new Rect(top.x - 80f, top.y, 160f, 54f), Clock(State.Ends), large, HudInk.Ivory);
            if (rival != null)
            {
                Write(new Rect(top.x + 90f, top.y, 200f, 54f), $"{NameOf(rival)}: {rival.Points}", small,
                    rival.Points > 0 && !leads ? Gold : HudInk.Ivory);
            }
        }

        /// <summary>Points to the objective, and stays at the edge of the screen while it is out of sight.</summary>
        private void DrawMarker(Vector3 place, Vector2 size)
        {
            view = view ? view : session.ViewCamera.GetComponent<Camera>();
            Vector3 seen = view.WorldToViewportPoint(place + Vector3.up * 2f);
            if (seen.z < 0f)
            {
                // Behind the camera everything is mirrored. Push it to the nearer side.
                seen.x = seen.x < 0.5f ? 1f : 0f;
                seen.y = 0.5f;
            }

            var at = new Vector2(Mathf.Clamp(seen.x * size.x, 70f, size.x - 70f),
                Mathf.Clamp((1f - seen.y) * size.y, 170f, size.y - 170f));
            HudInk.Diamond(at, 15f, HudInk.Ink);
            HudInk.Diamond(at, 10f, ObjectiveColour());
            float distance = Vector3.Distance(place, session.Player.Current.Position);
            Write(new Rect(at.x - 45f, at.y + 20f, 90f, 30f), $"{distance:0} m", small, HudInk.Ivory);
        }

        private void DrawRanking(Vector2 size)
        {
            const float row = 48f;
            const float width = 560f;
            var area = new Rect((size.x - width) * 0.5f, size.y * 0.5f - 250f, width, 80f + row * ranking.Count);
            HudInk.Fill(area, HudInk.Ink);
            string title = !State.HasResult ? $"First to {arena.Tuning.TargetPoints} points"
                : State.Winner == 0 ? "Nobody scored"
                : State.Winner == own.Id ? "You win"
                : $"{NameOf(State.Winner)} wins";
            Label(new Rect(area.x, area.y + 10f, width, 56f), title, large, Gold, TextAnchor.MiddleCenter);
            for (int i = 0; i < ranking.Count; i++)
            {
                var line = new Rect(area.x + 40f, area.y + 72f + i * row, width - 80f, row);
                Color colour = ranking[i].IsOwn ? Gold : HudInk.Ivory;
                Label(line, $"{i + 1}   {NameOf(ranking[i])}", small, colour, TextAnchor.MiddleLeft);
                Label(line, $"{ranking[i].Points}", small, colour, TextAnchor.MiddleRight);
            }
        }

        private static void Write(Rect area, string words, GUIStyle style, Color colour)
        {
            HudInk.Fill(area, HudInk.Ink);
            Label(area, words, style, colour, TextAnchor.MiddleCenter);
        }

        private static void Label(Rect area, string words, GUIStyle style, Color colour, TextAnchor align)
        {
            style.normal.textColor = colour;
            style.alignment = align;
            GUI.Label(area, words, style);
        }
    }
}
