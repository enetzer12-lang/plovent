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

        private readonly LineRenderer flame;

        public DashJet(Material material)
        {
            // Not a child of the body: other players are copies of it, and would copy a burning jet.
            flame = new GameObject("Dash flame").AddComponent<LineRenderer>();
            flame.sharedMaterial = material;
            flame.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flame.positionCount = 5;
            flame.widthCurve = new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.25f, 0.34f), new Keyframe(1f, 0f));
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", Flame);
            flame.SetPropertyBlock(block);
        }

        /// <param name="feet">Where the player is drawn.</param>
        /// <param name="strength">How much of the dash is left: 1 at its start, 0 without one.</param>
        public void Draw(Vector3 feet, in PlayerState state, float strength)
        {
            flame.enabled = strength > 0f;
            if (flame.enabled)
            {
                Vector3 nozzle = feet + Vector3.up * HipHeight - state.DashDirection * HipWidth;
                Vector3 along = -state.DashDirection * (Length * strength);
                for (int i = 0; i < flame.positionCount; i++)
                {
                    flame.SetPosition(i, nozzle + along * (i / (flame.positionCount - 1f)));
                }
            }
        }

        public void Destroy()
        {
            if (flame)
            {
                Object.Destroy(flame.gameObject);
            }
        }
    }
}
