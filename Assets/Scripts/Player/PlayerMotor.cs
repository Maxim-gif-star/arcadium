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
        public bool viewBobEnabled = true;
        public float viewBobAmp = 0.045f;
        public float viewBobHz = 1.6f;

        CharacterController _cc;
        float _pitch;
        float _yaw;
        float _verticalVelocity;
        int _jumpsRemaining = 2;
        bool _wasGrounded;
        Vector3 _lookPivotBaseLocal;
        bool _hasLookBase;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (lookPivot == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) lookPivot = cam.transform;
            }
            _yaw = transform.eulerAngles.y;
            if (lookPivot != null)
            {
                _lookPivotBaseLocal = lookPivot.localPosition;
                _hasLookBase = true;
            }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Update()
        {
            if (lookEnabled) Look();
            if (moveEnabled) Move();
            else if (_cc != null && _cc.enabled)
            {
                _verticalVelocity += gravity * Time.deltaTime;
                _cc.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);
            }
            ApplyViewBob();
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

        void ApplyViewBob()
        {
            if (!viewBobEnabled || lookPivot == null || !_hasLookBase) return;
            float h = GameSettings.Axis(GameAction.Left, GameAction.Right);
            float v = GameSettings.Axis(GameAction.Back, GameAction.Forward);
            bool moving = moveEnabled && (Mathf.Abs(h) + Mathf.Abs(v)) > 0.1f && _cc != null && _cc.isGrounded;
            float target = moving ? Mathf.Sin(Time.time * Mathf.PI * 2f * viewBobHz) * viewBobAmp : 0f;
            Vector3 local = lookPivot.localPosition;
            local.y = Mathf.Lerp(local.y, _lookPivotBaseLocal.y + target, Time.deltaTime * 10f);
            lookPivot.localPosition = local;
        }

        void Move()
        {
            bool grounded = _cc.isGrounded;
            if (grounded)
            {
                _jumpsRemaining = 2;
                if (_verticalVelocity < 0f) _verticalVelocity = -2f;
            }
            _wasGrounded = grounded;

            if (GameSettings.Down(GameAction.Jump) && _jumpsRemaining > 0)
            {
                _verticalVelocity = jumpSpeed;
                _jumpsRemaining--;
            }

            float h = GameSettings.Axis(GameAction.Left, GameAction.Right);
            float v = GameSettings.Axis(GameAction.Back, GameAction.Forward);
            Vector3 wish = (transform.right * h + transform.forward * v).normalized;
            _verticalVelocity += gravity * Time.deltaTime;
            Vector3 velocity = wish * moveSpeed + Vector3.up * _verticalVelocity;
            _cc.Move(velocity * Time.deltaTime);
        }

        public void ResetLook()
        {
            _pitch = 0f;
            _yaw = transform.eulerAngles.y;
            _verticalVelocity = -2f;
            _jumpsRemaining = 2;
            if (lookPivot != null)
            {
                lookPivot.localRotation = Quaternion.identity;
                if (_hasLookBase) lookPivot.localPosition = _lookPivotBaseLocal;
            }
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
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }
}
