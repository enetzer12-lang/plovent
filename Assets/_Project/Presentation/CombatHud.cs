using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>One creature's name and embers, warnings from every attacker, and the health of this player and of hurt others.</summary>
    [DefaultExecutionOrder(110)]
    public sealed class CombatHud : MonoBehaviour
    {
        [SerializeField] private PrototypeSession session;
        [SerializeField] private CreatureSimulation creatures;

        private const float OthersRange = 60f;

        /// <summary>A weak point that armour covers.</summary>
        private static readonly Color Shut = new(0.42f, 0.46f, 0.5f);

        private Camera view;
        private float recentHealth;
        private float hitUntil;
        private float noticeUntil;
        private string noticeText;
        private GUIStyle notice;
        private GUIStyle title;
        private Texture2D vignette;

        public bool ShowingHealth => isActiveAndEnabled && view != null && !session.MenuOpen;
        public SimulatedCreature Target { get; private set; }

        /// <summary>How much of the top of the screen something else covers, at a height of 1080.</summary>
        public float TopSpace { get; set; }

        /// <summary>A mark beside the name of the target, or null.</summary>
        public Color? Mark { get; set; }

        private void OnEnable()
        {
            creatures.Happened += Note;
        }

        private void OnDisable()
        {
            creatures.Happened -= Note;
            Target = null;
            recentHealth = hitUntil = noticeUntil = 0f;
        }

        private void OnDestroy()
        {
            if (vignette != null)
            {
                Destroy(vignette);
            }
        }

        private void Note(CombatEvent happened)
        {
            if (happened.Player != session.Player)
            {
                return;
            }

            if (happened.Kind == CombatEventKind.PlayerHurt)
            {
                hitUntil = Time.time + 0.45f;
            }
            else if (happened.Kind == CombatEventKind.PlayerKnockedOut)
            {
                hitUntil = Time.time + 0.7f;
                Say("Knocked out");
            }
            else if (happened.Kind == CombatEventKind.PlayerDefeated)
            {
                Say("Opponent knocked out");
            }
            else if (happened.Kind == CombatEventKind.OutOfDarts)
            {
                Say("Out of shots. Land a strike to refill.");
            }
            else if (happened.Kind == CombatEventKind.ArmourStruck)
            {
                Say(happened.Creature == CreatureKind.Kilnhorn
                    ? "Its core is shut. Make it charge."
                    : "Its crown is shut. Burst both knees.");
            }
        }

        private void Say(string words)
        {
            noticeText = words;
            noticeUntil = Time.time + 1.5f;
        }

        private float Health => HealthOf(session.Player);

        private float HealthOf(SimulatedPlayer player) => 1f - Mathf.Clamp01(player.Current.Damage / creatures.TuningOf(player.Current).PlayerHealth);

        private void LateUpdate()
        {
            if (session.Player == null)
            {
                return;
            }

            view ??= session.ViewCamera.GetComponent<Camera>();
            SimulatedCreature best = null;
            float bestScore = float.NegativeInfinity;
            PlayerState player = session.Player.Current;
            for (int i = 0; i < creatures.Creatures.Count; i++)
            {
                SimulatedCreature creature = creatures.Creatures[i];
                CreatureState state = creature.Current;
                bool held = CreatureCombat.HoldsOn(player, creature.Id);
                if (!state.Alive || (!held && creature.Prey != session.Player))
                {
                    continue;
                }

                if (!held && !CreatureCombat.CanReach(state, player, session.Simulation.Tuning, session.Simulation.World))
                {
                    continue;
                }

                Vector3 centre = state.ToWorld(state.Body.Centre);
                Vector3 screen = view.WorldToViewportPoint(centre);
                if (screen.z <= 0f || screen.x < 0f || screen.x > 1f || screen.y < 0f || screen.y > 1f)
                {
                    continue;
                }

                // Prefer a grappled creature, then aim. A small bias prevents flicker when two cross.
                float score = Vector3.Dot(view.transform.forward, (centre - view.transform.position).normalized)
                    + (held ? 2f : 0f) + (creature == Target ? 0.035f : 0f);
                if (score > bestScore)
                {
                    best = creature;
                    bestScore = score;
                }
            }

            Target = best;
            recentHealth = Mathf.Max(Health, Mathf.MoveTowards(recentHealth, Health, Time.deltaTime * 0.58f));
        }

        private void OnGUI()
        {
            if (!ShowingHealth || Event.current.type != EventType.Repaint)
            {
                return;
            }

            float scale = HudInk.Scale;
            Vector2 size = new Vector2(Screen.width, Screen.height) / scale;
            Matrix4x4 saved = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            DrawHealth(size);
            for (int i = 0; i < creatures.Creatures.Count; i++)
            {
                SimulatedCreature creature = creatures.Creatures[i];
                if (creature.Current.Alive && creature.Prey == session.Player
                    && CreatureMotor.IsWindingUp(creature.Current, creatures.Tuning))
                {
                    DrawWarning(creature, size);
                }
            }

            if (Target != null && Target.Current.Alive)
            {
                DrawEmbers(Target, size);
            }

            foreach (SimulatedPlayer other in session.Simulation.Players)
            {
                if (other != session.Player && other.Current.Damage > 0f)
                {
                    DrawOther(other, size);
                }
            }

            GUI.matrix = saved;
        }

        /// <summary>A bar above another player who is hurt and in sight.</summary>
        private void DrawOther(SimulatedPlayer other, Vector2 size)
        {
            MovementTuning body = session.Simulation.Tuning;
            Vector3 head = other.DrawnPosition(PlayerSimulation.DrawBlend) + Vector3.up * body.Height;
            Vector3 chest = PlayerMotor.Chest(session.Player.Current, body);
            Vector3 way = head - chest;
            Vector3 p = view.WorldToViewportPoint(head + Vector3.up * 0.4f);
            if (p.z > 0f && way.magnitude < OthersRange
                && !session.Simulation.World.Raycast(chest, way.normalized, way.magnitude, out _))
            {
                HudInk.Bar(new Rect(p.x * size.x - 36f, (1f - p.y) * size.y - 8f, 72f, 8f), HealthOf(other), HudInk.Ivory);
            }
        }

        private void DrawEmbers(SimulatedCreature creature, Vector2 size)
        {
            float blend = creatures.DrawBlend;
            Vector3 origin = creature.DrawnPosition(blend) + Vector3.down * creature.DrawnDrop(blend);
            CreatureState state = creature.Current;
            CreatureBody body = state.Body;
            Vector3 anchor = view.WorldToViewportPoint(origin + Vector3.up * (body.Top + 1.5f));
            Vector3 crown = view.WorldToViewportPoint(origin + creature.DrawnRotation(blend) * body.Muzzle + Vector3.up * 1.5f);
            if (crown.z > 0f)
            {
                anchor.y = Mathf.Max(anchor.y, crown.y);
            }

            float x = Mathf.Clamp(anchor.x * size.x, 168f, size.x - 168f);
            float top = TopSpace + 56f;
            float y = anchor.z <= 0f ? top : Mathf.Clamp((1f - anchor.y) * size.y - 24f, top, size.y - 145f);
            DrawName(state.Kind, new Vector2(x, y - 26f));
            Vector3 full = creatures.Tuning.EmberHealthOf(state.Kind);
            float middle = (body.Embers.Count - 1) * 0.5f;
            for (int i = 0; i < body.Embers.Count; i++)
            {
                // Keep an empty track for a broken ember so the other two never change slots.
                var slot = new Rect(x + (i - middle) * 96f - 42f, y, 84f, 9f);
                bool returns = state.Embers[i] <= 0f && state.Relight > 0f;
                if (returns)
                {
                    // Fills up until the ember burns again.
                    HudInk.Bar(slot, 1f - state.Relight / creatures.Tuning.Gloamdrift.RelightTime, HudInk.Alarm);
                }
                else
                {
                    HudInk.Bar(slot, Mathf.Clamp01(state.Embers[i] / full[i]), state.IsShut(i) ? Shut : HudInk.Ice);
                }
            }
        }

        private void DrawName(CreatureKind kind, Vector2 centre)
        {
            title ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 24, alignment = TextAnchor.MiddleCenter, wordWrap = false, normal = { textColor = HudInk.Ivory },
            };
            var words = new GUIContent(kind.ToString());
            float width = title.CalcSize(words).x + 20f;
            var area = new Rect(centre.x - width * 0.5f, centre.y - 17f, width, 34f);
            HudInk.Fill(area, HudInk.Ink);
            GUI.Label(area, words, title);
            if (Mark is { } colour)
            {
                var beside = new Vector2(area.xMin - 22f, centre.y);
                HudInk.Diamond(beside, 15f, HudInk.Ink);
                HudInk.Diamond(beside, 10f, colour);
            }
        }

        private void DrawWarning(SimulatedCreature creature, Vector2 size)
        {
            Vector3 centre = creature.DrawnPosition(creatures.DrawBlend) + creature.Current.Body.Centre;
            Vector3 p = view.WorldToViewportPoint(centre);
            if (p.z > 0f && p.x >= 0f && p.x <= 1f && p.y >= 0f && p.y <= 1f)
            {
                // The creature itself glows during wind-up.
                return;
            }

            float side = Vector3.Dot(centre - view.transform.position, view.transform.right) < 0f ? -1f : 1f;
            float y = p.z < 0f ? size.y * 0.5f : Mathf.Clamp((1f - p.y) * size.y, 80f, size.y - 155f);
            float x = side > 0f ? size.x - 48f : 48f;
            HudInk.Chevron(new Vector2(x, y), side, 32f, HudInk.Alarm);
            HudInk.Chevron(new Vector2(x - side * 14f, y), side, 21f, HudInk.Ivory);
        }

        /// <summary>One tick for each dart, under the health bar. Used ones stay as empty slots.</summary>
        private void DrawDarts(Vector2 start)
        {
            int darts = creatures.TuningOf(session.Player.Current).Darts;

            // As wide as the health bar, but a few shots do not need the whole width.
            float pitch = Mathf.Min(264f / darts, 66f);
            for (int i = 0; i < darts; i++)
            {
                bool left = i < darts - session.Player.Current.DartsUsed;
                HudInk.Bar(new Rect(start.x + i * pitch, start.y, pitch - 8f, 6f), left ? 1f : 0f, HudInk.Ivory);
            }
        }

        private void DrawHealth(Vector2 size)
        {
            float flash = Mathf.Clamp01((hitUntil - Time.time) * 2.2f);
            bool critical = Health <= 0.3f;
            if (flash > 0f || critical)
            {
                vignette ??= MakeVignette();
                Color saved = GUI.color;
                GUI.color = new Color(0.64f, 0.1f, 0.06f, Mathf.Max(flash * 0.82f, critical ? 0.38f : 0f));
                GUI.DrawTexture(new Rect(Vector2.zero, size), vignette);
                GUI.color = saved;
            }

            Color fill = critical ? HudInk.Alarm : HudInk.Ivory;
            var centre = new Vector2(88f, size.y - 80f);
            HudInk.Bar(new Rect(108f, centre.y - 8f, 260f, 16f), Health, fill, recentHealth);
            HudInk.Diamond(centre, 32f, fill);
            HudInk.Diamond(centre, 29f, new Color32(15, 32, 38, 255));
            HudInk.Diamond(centre, 13f, fill);
            DrawDarts(new Vector2(108f, centre.y + 20f));
            if (Time.time < noticeUntil)
            {
                notice ??= new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
                var area = new Rect(size.x * 0.5f - 300f, size.y * 0.74f, 600f, 56f);
                HudInk.Fill(area, HudInk.Ink);
                GUI.Label(area, noticeText, notice);
            }
        }

        private static Texture2D MakeVignette()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 offset = new Vector2(x, y) * (2f / (size - 1)) - Vector2.one;
                    float alpha = Mathf.SmoothStep(0f, 1f, (offset.sqrMagnitude - 0.43f) * 0.85f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply(false, true);
            return texture;
        }
    }
}
