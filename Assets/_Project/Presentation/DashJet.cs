using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>The short flame of a dash. It leaves the hip on the side the player moves away from.</summary>
    public sealed class DashJet
    {
        private const float HipHeight = 1f;
        private const float HipWidth = 0.2f;
        private const float Length = 1.7f;

        private static readonly Color Flame = new(3f, 1.1f, 0.3f);
        private static readonly Color Core = new(4f, 3.4f, 2.4f);

        private readonly LineRenderer flame;
        private readonly LineRenderer core;

        public DashJet(Material material)
        {
            flame = Plume("Dash flame", material, Flame, 0.34f);
            core = Plume("Dash core", material, Core, 0.15f);
        }

        /// <param name="feet">Where the player is drawn.</param>
        /// <param name="strength">How much of the dash is left: 1 at its start, 0 without one.</param>
        public void Draw(Vector3 feet, in PlayerState state, float strength)
        {
            flame.enabled = core.enabled = strength > 0f;
            if (strength > 0f)
            {
                Vector3 nozzle = feet + Vector3.up * HipHeight - state.DashDirection * HipWidth;
                Stretch(flame, nozzle, -state.DashDirection * (Length * strength));
                Stretch(core, nozzle, -state.DashDirection * (Length * 0.55f * strength));
            }
        }

        public void Destroy()
        {
            foreach (LineRenderer plume in new[] { flame, core })
            {
                if (plume)
                {
                    Object.Destroy(plume.gameObject);
                }
            }
        }

        private static void Stretch(LineRenderer plume, Vector3 from, Vector3 along)
        {
            for (int i = 0; i < plume.positionCount; i++)
            {
                plume.SetPosition(i, from + along * (i / (plume.positionCount - 1f)));
            }
        }

        private static LineRenderer Plume(string name, Material material, Color colour, float width)
        {
            // Not a child of the body: other players are copies of it, and would copy a burning jet.
            var plume = new GameObject(name).AddComponent<LineRenderer>();
            plume.sharedMaterial = material;
            plume.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            plume.positionCount = 5;
            plume.widthCurve = new AnimationCurve(new Keyframe(0f, width * 0.5f), new Keyframe(0.25f, width), new Keyframe(1f, 0f));
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", colour);
            plume.SetPropertyBlock(block);
            return plume;
        }
    }
}
