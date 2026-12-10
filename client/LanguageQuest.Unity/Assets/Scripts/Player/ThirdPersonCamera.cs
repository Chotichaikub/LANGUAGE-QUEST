using UnityEngine;

namespace LanguageQuest.Client.Player
{
    /// <summary>
    /// Orbit camera behind the player: yaw/pitch from <see cref="IPlayerInput"/> look,
    /// pulled in front of walls with a sphere cast so it never sees through geometry.
    /// Runs in LateUpdate, after the player has moved.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] private Transform target = null;

        [Tooltip("Component implementing IPlayerInput (normally the player's InputSystemPlayerInput).")]
        [SerializeField] private MonoBehaviour inputSource = null;

        [Tooltip("Point the camera orbits around, relative to the target's position (roughly head height).")]
        [SerializeField] private Vector3 pivotOffset = new Vector3(0f, 1.6f, 0f);

        [Min(0.5f)] [SerializeField] private float distance = 4.5f;
        [Min(0.1f)] [SerializeField] private float minDistance = 0.6f;
        [SerializeField] private float minPitch = -30f;
        [SerializeField] private float maxPitch = 70f;
        [SerializeField] private float startPitch = 15f;

        [Min(0.01f)] [SerializeField] private float collisionRadius = 0.25f;
        [SerializeField] private LayerMask collisionMask = ~0;

        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private IPlayerInput _input;
        private float _yaw;
        private float _pitch;

        public float Yaw => _yaw;
        public float Pitch => _pitch;

        /// <summary>Distance from pivot to camera after collision handling, last frame.</summary>
        public float CurrentDistance { get; private set; }

        public void SetTarget(Transform value)
        {
            target = value;
            if (target != null) _yaw = target.eulerAngles.y;
        }

        public void SetInput(IPlayerInput input) => _input = input;

        private void Awake()
        {
            if (_input == null) _input = inputSource as IPlayerInput;
            _pitch = CameraMath.ClampPitch(startPitch, minPitch, maxPitch);
            if (target != null) _yaw = target.eulerAngles.y;
            CurrentDistance = distance;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            PlayerInputState input = _input != null ? _input.Read() : default;
            _yaw = CameraMath.WrapAngle(_yaw + input.LookDelta.x);
            _pitch = CameraMath.ClampPitch(_pitch - input.LookDelta.y, minPitch, maxPitch);

            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 pivot = target.position + pivotOffset;
            Vector3 back = rotation * Vector3.back;

            CurrentDistance = CameraMath.ResolveDistance(distance, NearestObstacle(pivot, back), minDistance);
            transform.SetPositionAndRotation(pivot + back * CurrentDistance, rotation);
        }

        private float NearestObstacle(Vector3 pivot, Vector3 direction)
        {
            int count = Physics.SphereCastNonAlloc(
                pivot, collisionRadius, direction, _hits, distance, collisionMask, QueryTriggerInteraction.Ignore);

            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hits[i];
                if (hit.collider == null || hit.transform.IsChildOf(target)) continue;
                // distance 0 = the sphere already overlaps at the pivot; ignore it rather than snapping to the head.
                if (hit.distance > 0f && hit.distance < nearest) nearest = hit.distance;
            }
            return nearest;
        }
    }
}
