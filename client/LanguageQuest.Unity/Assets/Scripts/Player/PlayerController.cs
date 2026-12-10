using UnityEngine;

namespace LanguageQuest.Client.Player
{
    /// <summary>
    /// Third-person walk/run controller on a <see cref="CharacterController"/>.
    /// Moves relative to the camera yaw, turns to face the movement direction, applies gravity,
    /// climbs steps (CharacterController.stepOffset) and slopes (slopeLimit), and respawns if it falls out of the world.
    /// Reads intent only through <see cref="IPlayerInput"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [Tooltip("Component implementing IPlayerInput (normally InputSystemPlayerInput).")]
        [SerializeField] private MonoBehaviour inputSource = null;

        [Tooltip("Movement is relative to this transform's yaw (normally the main camera). Empty = world axes.")]
        [SerializeField] private Transform cameraTransform = null;

        [Min(0f)] [SerializeField] private float walkSpeed = 3.5f;
        [Min(0f)] [SerializeField] private float runSpeed = 6.5f;

        [Tooltip("Speed change per second (m/s²).")]
        [Min(0f)] [SerializeField] private float acceleration = 14f;

        [Tooltip("Turning speed in degrees per second.")]
        [Min(0f)] [SerializeField] private float turnSpeed = 720f;

        [Tooltip("Gravity in m/s² (negative).")]
        [SerializeField] private float gravity = -20f;

        [Tooltip("Below this height the player is returned to the spawn point.")]
        [SerializeField] private float respawnBelowY = -20f;

        private CharacterController _controller;
        private IPlayerInput _input;
        private Vector3 _moveDirection;
        private float _speed;
        private float _verticalVelocity;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;

        public float WalkSpeed => walkSpeed;
        public float RunSpeed => runSpeed;

        /// <summary>Current horizontal speed in m/s.</summary>
        public float CurrentSpeed => _speed;

        public bool IsGrounded => _controller != null && _controller.isGrounded;

        public int RespawnCount { get; private set; }

        /// <summary>Overrides the inspector input source (tests, scripted sequences).</summary>
        public void SetInput(IPlayerInput input) => _input = input;

        public void SetCameraTransform(Transform value) => cameraTransform = value;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (_input == null) _input = inputSource as IPlayerInput;
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            _moveDirection = transform.forward;
        }

        private void Start()
        {
            if (_input == null)
            {
                Debug.LogWarning("[Player] No IPlayerInput assigned; the player will not move.", this);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            PlayerInputState input = _input != null ? _input.Read() : default;

            float yaw = cameraTransform != null ? cameraTransform.eulerAngles.y : 0f;
            (float x, float z) = MovementMath.CameraRelative(input.Move.x, input.Move.y, yaw);
            var wanted = new Vector3(x, 0f, z);
            float strength = wanted.magnitude;

            if (strength > 0f)
            {
                _moveDirection = wanted / strength;
                Quaternion facing = Quaternion.LookRotation(_moveDirection, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * dt);
            }

            float targetSpeed = MovementMath.TargetSpeed(strength, input.Sprint, walkSpeed, runSpeed);
            _speed = MovementMath.Approach(_speed, targetSpeed, acceleration * dt);
            _verticalVelocity = MovementMath.NextVerticalVelocity(_verticalVelocity, _controller.isGrounded, gravity, dt);

            Vector3 velocity = _moveDirection * _speed + Vector3.up * _verticalVelocity;
            _controller.Move(velocity * dt);

            if (transform.position.y < respawnBelowY) Respawn();
        }

        /// <summary>Returns the player to where it started (falling out of the world, debug).</summary>
        public void Respawn()
        {
            // CharacterController overrides transform changes while enabled.
            _controller.enabled = false;
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            _controller.enabled = true;
            _speed = 0f;
            _verticalVelocity = 0f;
            _moveDirection = transform.forward;
            RespawnCount++;
        }
    }
}
