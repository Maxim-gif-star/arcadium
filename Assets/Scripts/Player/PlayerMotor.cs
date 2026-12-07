using UnityEngine;

namespace Arcadium
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        public Transform lookPivot;
        public float moveSpeed = 7.5f;
        public float gravity = -24f;
        public float jumpSpeed = 8.5f;
        public float mouseSensitivity = 2.2f;
        public float minPitch = -80f;
        public float maxPitch = 80f;
        public bool lookEnabled = true;
        public bool moveEnabled = true;

        CharacterController _cc;
        float _pitch;
        float _yaw;
        float _verticalVelocity;
        int _jumpsRemaining = 2;
        bool _wasGrounded;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (lookPivot == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) lookPivot = cam.transform;
            }
            _yaw = transform.eulerAngles.y;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Update()
        {
            if (lookEnabled) Look();
            if (moveEnabled) Move();
            else
            {
                _verticalVelocity += gravity * Time.deltaTime;
                _cc.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);
            }
        }

        void Look()
        {
            float mx = Input.GetAxisRaw("Mouse X") * mouseSensitivity;
            float my = Input.GetAxisRaw("Mouse Y") * mouseSensitivity;
            _yaw += mx;
            _pitch = Mathf.Clamp(_pitch - my, minPitch, maxPitch);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (lookPivot != null)
                lookPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        void Move()
        {
            bool grounded = _cc.isGrounded;
            if (grounded)
            {
                _jumpsRemaining = 2;
                if (_verticalVelocity < 0f) _verticalVelocity = -2f;
            }
            else if (_wasGrounded)
            {
                // left ground without jumping — keep remaining jumps as-is
            }
            _wasGrounded = grounded;

            if (Input.GetButtonDown("Jump") && _jumpsRemaining > 0)
            {
                _verticalVelocity = jumpSpeed;
                _jumpsRemaining--;
            }

            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            Vector3 wish = (transform.right * h + transform.forward * v).normalized;
            _verticalVelocity += gravity * Time.deltaTime;
            Vector3 velocity = wish * moveSpeed + Vector3.up * _verticalVelocity;
            _cc.Move(velocity * Time.deltaTime);
        }

        public void SetControl(bool enabled)
        {
            lookEnabled = enabled;
            moveEnabled = enabled;
            if (enabled)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}
