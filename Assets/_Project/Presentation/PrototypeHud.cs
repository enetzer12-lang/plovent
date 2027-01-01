using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>Throwaway crosshair, speed and controls for the movement prototype.</summary>
    public sealed class PrototypeHud : MonoBehaviour
    {
        private const string Controls =
            "WASD  run and steer\nMouse  look\nLeft mouse  shoot\nRight mouse  hold a grapple line\nSpace  jump, or hold to reel in\nR  restart\nEsc  free the mouse, play online\nF11  fullscreen or window\n[ and ]  steering on a line\n- and =  movement response";

        private static readonly Color Ready = new(1f, 0.75f, 0.2f);
        private static readonly Color OutOfRange = new(1f, 1f, 1f, 0.45f);

        private PlayerSimulation simulation;
        private SimulatedPlayer player;
        private LocalPlayerInput input;
        private GUIStyle label;
        private bool canAttach;

        public void Bind(PlayerSimulation ownSimulation, SimulatedPlayer ownPlayer, LocalPlayerInput ownInput)
        {
            simulation = ownSimulation;
            player = ownPlayer;
            input = ownInput;
        }

        private void Update()
        {
            canAttach = player != null
                && PlayerMotor.TryFindAnchor(player.Current, input.Aim(), simulation.Tuning, simulation.World, out _);
        }

        private void OnGUI()
        {
            if (player == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };

            var centre = new Vector2(Screen.width / scale * 0.5f, 540f);
            GUI.color = canAttach ? Ready : OutOfRange;
            GUI.DrawTexture(new Rect(centre.x - 2f, centre.y - 2f, 4f, 4f), Texture2D.whiteTexture);
            DrawSide(centre, -1f, player.Current.AnyLineAttached);
            DrawSide(centre, 1f, player.Current.AnyLineAttached);

            DrawText(new Rect(24f, 20f, 620f, 340f), Controls);
            DrawText(new Rect(24f, 1020f, 1000f, 40f),
                $"{player.Current.Velocity.magnitude:0} m/s     line steering {simulation.Tuning.SteerStrength * 100f:0}%     "
                + $"response {simulation.Tuning.MoveResponse * 100f:0}%");
        }

        private void DrawText(Rect area, string text)
        {
            GUI.color = Color.black;
            GUI.Label(new Rect(area.x + 2f, area.y + 2f, area.width, area.height), text, label);
            GUI.color = Color.white;
            GUI.Label(area, text, label);
        }

        private static void DrawSide(Vector2 centre, float side, bool attached)
        {
            float width = attached ? 20f : 10f;
            float x = centre.x + side * 14f - (side < 0f ? width : 0f);
            GUI.DrawTexture(new Rect(x, centre.y - 1.5f, width, 3f), Texture2D.whiteTexture);
        }
    }
}
