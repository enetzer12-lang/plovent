using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>Third-person camera for one player. It trails a little and widens with speed.</summary>
    [DefaultExecutionOrder(100), RequireComponent(typeof(Camera))]
    public sealed class FollowCamera : MonoBehaviour
    {
        [SerializeField] private float distance = 6f;
        [SerializeField] private Vector3 pivotOffset = new(0.7f, 1.9f, 0f);
        [SerializeField] private float followTime = 0.05f;
        [SerializeField] private float bodyRadius = 0.3f;
        [SerializeField] private float slowFieldOfView = 65f;
        [SerializeField] private float fastFieldOfView = 88f;
        [SerializeField] private float fastSpeed = 45f;
        [SerializeField] private float fieldOfViewTime = 0.25f;

        private Camera ownCamera;
        private PlayerSimulation simulation;
        private SimulatedPlayer player;
        private LocalPlayerInput input;
        private Vector3 followed;
        private Vector3 followVelocity;
        private float fieldOfViewVelocity;

        public void Bind(PlayerSimulation ownSimulation, SimulatedPlayer ownPlayer, LocalPlayerInput ownInput)
        {
            simulation = ownSimulation;
            player = ownPlayer;
            input = ownInput;
            followed = player.Current.Position;
            Place();
        }

        private void Awake()
        {
            ownCamera = GetComponent<Camera>();
        }

        private void LateUpdate()
        {
            if (player == null)
            {
                return;
            }

            Vector3 target = player.DrawnPosition(PlayerSimulation.DrawBlend);
            bool teleported = (target - followed).sqrMagnitude > 30f * 30f;
            followed = teleported ? target : Vector3.SmoothDamp(followed, target, ref followVelocity, followTime);

            float speed = Mathf.Clamp01(player.Current.Velocity.magnitude / fastSpeed);
            ownCamera.fieldOfView = Mathf.SmoothDamp(ownCamera.fieldOfView,
                Mathf.Lerp(slowFieldOfView, fastFieldOfView, speed * speed), ref fieldOfViewVelocity, fieldOfViewTime);
            Place();
        }

        private void Place()
        {
            Quaternion rotation = Quaternion.Euler(input.Pitch, input.Yaw, 0f);
            Vector3 head = followed + Vector3.up * pivotOffset.y;
            Vector3 offset = rotation * new Vector3(pivotOffset.x, 0f, -distance);

            // Move closer when something stands between the player and the camera.
            float length = offset.magnitude;
            if (simulation.World.SphereCast(head, bodyRadius, offset / length, length, out SurfaceHit hit))
            {
                offset *= hit.Distance / length;
            }

            transform.SetPositionAndRotation(head + offset, rotation);
        }
    }
}
