using Game.Core;
using Game.Gameplay;

namespace Game.Presentation
{
    /// <summary>
    /// Poses the joints of a drawn body. <see cref="PlayerView"/> calls it after placing the body and before
    /// drawing the lines, so the hands are already where the lines start. It only reads the player.
    /// </summary>
    public interface IBodyPose
    {
        /// <param name="world">Finds the ground under the feet. Null where there is no world to ask.</param>
        void Pose(SimulatedPlayer player, MovementTuning tuning, IWorldQuery world, float drawBlend, float deltaTime);
    }
}
