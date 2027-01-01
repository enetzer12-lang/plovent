using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>Throwaway health bar, creature markers and messages for the combat prototype.</summary>
    public sealed class CombatHud : MonoBehaviour
    {
        private const float MessageTime = 2.5f;
        private const float EdgeMargin = 70f;
        private const float TopMargin = 90f;

        /// <summary>Keeps markers off the list of controls in the top left corner.</summary>
        private const float ControlsHeight = 360f;

        [SerializeField] private PrototypeSession session;
        [SerializeField] private CreatureSimulation creatures;

        private static readonly Color Ember = new(0.3f, 0.9f, 1f);
        private static readonly Color Alarm = new(1f, 0.3f, 0.3f);

        private GUIStyle label;
        private GUIStyle title;
        private string message;
        private float messageUntil;
        private float hurtUntil;

        private void OnEnable()
        {
            creatures.Happened += Note;
        }

        private void OnDisable()
        {
            creatures.Happened -= Note;
        }

        private void Note(CombatEvent happened)
        {
            switch (happened.Kind)
            {
                case CombatEventKind.EmberHit when happened.Player == session.Player:
                    Say($"{happened.Amount:0} damage");
                    break;
                case CombatEventKind.EmberBurst when happened.Player == session.Player:
                    Say(happened.Ember switch
                    {
                        CreatureShape.ThroatEmber => "Throat burst! No more bolts",
                        CreatureShape.BackEmber => "Back burst! No more pulse",
                        _ => "Tail burst! Safe from behind",
                    });
                    break;
                case CombatEventKind.OutOfDarts when happened.Player == session.Player:
                    Say("Out of darts! Strike an ember to refill");
                    break;
                case CombatEventKind.CreatureDied:
                    Say(creatures.AliveCount == 0 ? "The valley is quiet. For now." : $"Lanternback down. {creatures.AliveCount} left.");
                    break;
                case CombatEventKind.PlayerHurt when happened.Player == session.Player:
                    hurtUntil = Time.time + 0.5f;
                    break;
                case CombatEventKind.PlayerKnockedOut when happened.Player == session.Player:
                    hurtUntil = Time.time + 1f;
                    Say("Knocked out");
                    break;
                case CombatEventKind.HerdArrived:
                    Say("A new herd walks in");
                    break;
            }
        }

        private void Say(string text)
        {
            message = text;
            messageUntil = Time.time + MessageTime;
        }

        private void OnGUI()
        {
            if (session.Player == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            float scale = Screen.height / 1080f;
            float width = Screen.width / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title ??= new GUIStyle(label) { fontSize = 40 };

            if (Time.time < hurtUntil)
            {
                Fill(new Rect(0f, 0f, width, 1080f), new Color(0.8f, 0f, 0f, 0.35f * Mathf.Clamp01((hurtUntil - Time.time) * 2f)));
            }

            foreach (SimulatedCreature creature in creatures.Creatures)
            {
                if (creature.Current.Alive)
                {
                    DrawMarker(creature, scale, width);
                }
            }

            float health = 1f - Mathf.Clamp01(session.Player.Current.Damage / creatures.Tuning.PlayerHealth);
            var bar = new Rect(width * 0.5f - 180f, 1004f, 360f, 16f);
            Fill(new Rect(bar.x - 3f, bar.y - 3f, bar.width + 6f, bar.height + 6f), new Color(0f, 0f, 0f, 0.6f));
            Fill(new Rect(bar.x, bar.y, bar.width * health, bar.height), health > 0.4f ? Color.white : Alarm);
            Text(new Rect(width * 0.5f - 400f, 1026f, 800f, 36f), $"F  strike the glowing embers     Left mouse  shoot     {creatures.AliveCount} left", label, Color.white);
            int darts = creatures.Tuning.Darts;
            for (int i = 0; i < darts; i++)
            {
                Color color = i < darts - session.Player.Current.DartsUsed ? Color.white : new Color(0f, 0f, 0f, 0.5f);
                Fill(new Rect(width * 0.5f + (i - darts * 0.5f) * 14f + 3f, 980f, 8f, 14f), color);
            }

            if (Time.time < messageUntil)
            {
                Text(new Rect(width * 0.5f - 500f, 190f, 1000f, 60f), message, title, Color.white);
            }
        }

        /// <summary>Distance and embers left above a creature, or at the edge of the screen towards it.</summary>
        private void DrawMarker(SimulatedCreature creature, float scale, float width)
        {
            Camera view = session.ViewCamera.GetComponent<Camera>();
            Vector3 above = creature.DrawnPosition(PlayerSimulation.DrawBlend) + Vector3.up * (CreatureShape.Head.y + 3f);
            Vector3 screen = view.WorldToScreenPoint(above) / scale;
            var point = new Vector2(screen.x, 1080f - screen.y);
            if (screen.z < 0f)
            {
                // Behind the camera the projection is mirrored, so push the point out at the matching edge.
                point = new Vector2(width - point.x < width * 0.5f ? 0f : width, 540f);
            }

            point.x = Mathf.Clamp(point.x, EdgeMargin, width - EdgeMargin);
            point.y = Mathf.Clamp(point.y, point.x < 560f ? ControlsHeight : TopMargin, 1080f - 140f);
            bool hunting = creature.Brain.Prey == session.Player;
            float distance = Vector3.Distance(creature.Current.Position, session.Player.Current.Position);
            if (hunting && CreatureMotor.IsWindingUp(creature.Current, creatures.Tuning))
            {
                // Also shown at the edge of the screen, for attacks from outside the view.
                Text(new Rect(point.x - 60f, point.y - 84f, 120f, 50f), "!", title, Alarm);
            }

            Text(new Rect(point.x - 60f, point.y - 42f, 120f, 30f), $"{distance:0} m", label, hunting ? Alarm : Color.white);
            for (int i = 0; i < creature.Current.EmbersLeft; i++)
            {
                float x = point.x + (i - (creature.Current.EmbersLeft - 1) * 0.5f) * 16f;
                Fill(new Rect(x - 5f, point.y - 12f, 10f, 10f), hunting ? Alarm : Ember);
            }
        }

        private static void Fill(Rect area, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private static void Text(Rect area, string text, GUIStyle style, Color color)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(area.x + 2f, area.y + 2f, area.width, area.height), text, style);
            GUI.color = color;
            GUI.Label(area, text, style);
            GUI.color = Color.white;
        }
    }
}
