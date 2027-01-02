using System;
using UnityEngine;

namespace Game.Modes
{
    /// <summary>The panel on the left that the main menu and the Esc menu share. Use it inside OnGUI only.</summary>
    internal sealed class MenuPage : IDisposable
    {
        /// <summary>Everything between Begin and End is placed in a column of this width.</summary>
        public const float Width = 640f;

        private const float Height = 960f;
        private const float MenuScale = 0.8f;
        private static readonly Color Paper = new Color32(248, 240, 218, 255);
        private static readonly Color Gold = new Color32(237, 210, 158, 255);
        private static readonly Color Rule = new Color32(211, 214, 195, 44);
        private static readonly Color Chosen = new(0.93f, 0.82f, 0.62f, 0.24f);
        private static readonly Color Hover = new(1f, 0.87f, 0.64f, 0.26f);

        private GUIStyle text;
        private GUIStyle heading;
        private GUIStyle key;
        private GUIStyle entry;
        private GUIStyle field;
        private Texture2D shade;
        private Matrix4x4 saved;

        /// <param name="label">A few letters above the title.</param>
        public void Begin(string label, string title)
        {
            text ??= Style(28, Paper, TextAnchor.MiddleLeft);
            heading ??= Style(68, Paper, TextAnchor.MiddleLeft);
            key ??= Style(24, Gold, TextAnchor.MiddleCenter);
            entry ??= new GUIStyle(Style(36, Paper, TextAnchor.MiddleLeft)) { padding = new RectOffset(28, 28, 0, 0) };
            field ??= new GUIStyle(GUI.skin.textField) { fontSize = 26, alignment = TextAnchor.MiddleLeft };
            shade = shade ? shade : MakeShade();

            saved = GUI.matrix;
            float scale = MenuScale * Mathf.Min(Screen.height / 1080f, Screen.width / 860f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            GUI.DrawTexture(new Rect(0f, 0f, Mathf.Max(width, 1680f / MenuScale), height), shade);
            GUI.BeginGroup(new Rect(Mathf.Min(width * 0.06f, 116f), (height - 890f) * 0.5f, Width, Height));
            GUI.Label(new Rect(0f, 0f, 160f, 36f), label, key);
            Tint(new Rect(175f, 17f, 465f, 2f), Rule);
            GUI.Label(new Rect(0f, 44f, Width, 100f), title, heading);
        }

        public void End()
        {
            GUI.EndGroup();
            GUI.matrix = saved;
        }

        public void Text(Rect area, string words) => GUI.Label(area, words, text);

        public bool Button(Rect area, string caption) => Button(area, caption, key);

        /// <summary>A large choice, over the whole width.</summary>
        public bool Entry(float y, string caption) => Button(new Rect(0f, y, Width, 92f), caption, entry);

        /// <summary>One of several things to choose from.</summary>
        /// <param name="about">Becomes the hovered text while the mouse is over it.</param>
        /// <returns>True when it was clicked.</returns>
        public bool Choice(Rect area, string caption, bool chosen, string about, ref string hovered)
        {
            if (area.Contains(Event.current.mousePosition))
            {
                hovered = about;
            }

            if (chosen)
            {
                Tint(area, Chosen);
                Tint(new Rect(area.x, area.yMax - 4f, area.width, 4f), Gold);
            }

            return Button(area, caption, key);
        }

        public string Field(Rect area, string value) => GUI.TextField(area, value, 100, field);

        public string HiddenField(Rect area, string value) => GUI.PasswordField(area, value, '*', 100, field);

        /// <summary>An action on the left and its key on the right.</summary>
        public void Binding(int row, string action, string binding)
        {
            const float height = 64f;
            float y = 166f + row * height;
            GUI.Label(new Rect(0f, y, 444f, height), action, text);
            float width = Mathf.Max(62f, key.CalcSize(new GUIContent(binding)).x + 32f);
            var cap = new Rect(Width - width, y + 10f, width, 44f);
            Tint(cap, new Color(1f, 0.9f, 0.71f, 0.12f));
            GUI.Label(cap, binding, key);
            Tint(new Rect(0f, y + height - 1f, Width, 1.5f), Rule);
        }

        public void Dispose()
        {
            if (shade)
            {
                UnityEngine.Object.Destroy(shade);
            }
        }

        private static bool Button(Rect area, string caption, GUIStyle style)
        {
            bool hovered = GUI.enabled && area.Contains(Event.current.mousePosition);
            Tint(area, hovered ? Hover : Rule);
            return GUI.Button(area, caption, style);
        }

        private static GUIStyle Style(int size, Color color, TextAnchor align)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = size, alignment = align, wordWrap = true, padding = new RectOffset(),
            };
            style.normal.textColor = color;
            style.hover.textColor = Paper;
            style.active.textColor = Color.white;
            return style;
        }

        private static void Tint(Rect area, Color color)
        {
            Color before = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = before;
        }

        private static Texture2D MakeShade()
        {
            var texture = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < texture.width; x++)
            {
                float opacity = Mathf.SmoothStep(0.96f, 0.16f, (x / 127f / MenuScale - 0.44f) / 0.35f);
                texture.SetPixel(x, 0, new Color(0.04f, 0.11f, 0.13f, opacity));
            }

            texture.Apply(false, true);
            return texture;
        }
    }
}
