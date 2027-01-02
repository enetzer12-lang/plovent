using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>Shows whether a line can attach, whether one is attached, and when the next dash is ready.</summary>
    public sealed class PrototypeHud : MonoBehaviour
    {
        /// <summary>Faint, because it sits next to the aim all the time.</summary>
        private const float DashOpacity = 0.4f;

        private PrototypeSession session;
        private bool canAttach;

        public void Bind(PrototypeSession owner)
        {
            session = owner;
        }

        private void Update()
        {
            if (session != null && !session.MenuOpen)
            {
                PlayerSimulation simulation = session.Simulation;
                canAttach = PlayerMotor.TryFindAnchor(session.Player.Current, session.Input.Aim(),
                    simulation.Tuning, simulation.World, out _);
            }
        }

        private void OnGUI()
        {
            if (session == null || session.MenuOpen || Event.current.type != EventType.Repaint)
            {
                return;
            }

            Matrix4x4 saved = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f),
                Quaternion.identity, Vector3.one * HudInk.Scale);
            Color colour = canAttach ? HudInk.Ivory : new Color(1f, 1f, 1f, 0.55f);
            HudInk.Diamond(Vector2.zero, 6f, HudInk.Ink);
            HudInk.Diamond(Vector2.zero, canAttach ? 4f : 2.5f, colour);
            DrawSide(-1f, session.Player.Current.AnyLineAttached, colour);
            DrawSide(1f, session.Player.Current.AnyLineAttached, colour);
            DrawDash(PlayerMotor.DashCharge(session.Player.Current, session.Simulation.Tuning));
            GUI.matrix = saved;
        }

        /// <summary>Empties with a dash and fills again. Bright means ready.</summary>
        private static void DrawDash(float charge)
        {
            Color colour = charge < 1f ? new Color(1f, 1f, 1f, 0.55f) : HudInk.Ice;
            Color saved = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, DashOpacity);
            HudInk.Bar(new Rect(-27f, 26f, 54f, 6f), charge, colour);
            GUI.color = saved;
        }

        private static void DrawSide(float side, bool attached, Color colour)
        {
            HudInk.Chevron(new Vector2(side * 22f, 0f), side, 10f, attached ? HudInk.Ice : colour);
            if (attached)
            {
                HudInk.Chevron(new Vector2(side * 32f, 0f), side, 10f, HudInk.Ice);
            }
        }
    }

    /// <summary>Drawing primitives shared by the HUDs. Coordinates are in 1080p units.</summary>
    public static class HudInk
    {
        public static readonly Color Ivory = new Color32(246, 237, 212, 255);
        public static readonly Color Ice = new Color32(179, 232, 235, 255);
        public static readonly Color Alarm = new Color32(255, 133, 109, 255);
        public static readonly Color Ink = new Color32(15, 32, 38, 220);
        public static float Scale => Mathf.Min(Screen.height / 1080f, Screen.width / 1200f);

        public static void Fill(Rect area, Color colour)
        {
            Color saved = GUI.color;
            GUI.color *= colour;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = saved;
        }

        public static void Diamond(Vector2 centre, float radius, Color colour)
        {
            Matrix4x4 saved = GUI.matrix;
            GUI.matrix *= Matrix4x4.TRS(centre, Quaternion.Euler(0f, 0f, 45f), Vector3.one);
            float half = radius * 0.7071f;
            Fill(new Rect(-half, -half, half * 2f, half * 2f), colour);
            GUI.matrix = saved;
        }

        public static void Chevron(Vector2 tip, float side, float size, Color colour)
        {
            Matrix4x4 saved = GUI.matrix;
            for (int i = -1; i <= 1; i += 2)
            {
                GUI.matrix *= Matrix4x4.TRS(tip, Quaternion.Euler(0f, 0f, i * 48f), Vector3.one);
                float length = size * 1.3f;
                float x = side > 0f ? -length : 0f;
                Fill(new Rect(x - 1f, -3f, length + 2f, 6f), Ink);
                Fill(new Rect(x, -1.5f, length, 3f), colour);
                GUI.matrix = saved;
            }
        }

        public static void Bar(Rect area, float fraction, Color colour, float recent = 0f)
        {
            Matrix4x4 saved = GUI.matrix;
            Matrix4x4 shear = Matrix4x4.identity;
            shear.m01 = -0.4f;
            shear.m03 = area.center.y * 0.4f;
            GUI.matrix *= shear;
            Fill(new Rect(area.x - 2f, area.y - 2f, area.width + 4f, area.height + 4f), Ink);
            float width = area.width;
            if (recent > fraction)
            {
                area.width = width * recent;
                Fill(area, new Color(1f, 0.85f, 0.72f, 0.6f));
            }

            if (fraction > 0f)
            {
                area.width = width * fraction;
                Fill(area, colour);
            }

            GUI.matrix = saved;
        }
    }
}
