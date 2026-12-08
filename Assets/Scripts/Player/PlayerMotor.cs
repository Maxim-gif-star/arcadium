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
        public bool attackEnabled = true;
        public float viewBobAmp = 0.045f;
        public float viewBobHz = 1.6f;
        public float curlMoveSpeedMult = 1.15f;

        CharacterController _cc;
        float _pitch;
        float _yaw;
        bool _curled;
        float _baseMoveSpeed;
        float _verticalVelocity;
        int _jumpsRemaining = 1;
        bool _wasGrounded;
        Vector3 _lookPivotBaseLocal;
        bool _hasLookBase;
        BossController _boss;
        float _bossCacheAt = -999f;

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
            _baseMoveSpeed = moveSpeed;
        }

        public float Pitch => _pitch;
        public float Yaw => _yaw;
        public bool IsCurled => _curled;

        /// <summary>Curl ball mode: move+look OK, no attacks; slightly faster roll. Stamp: combat-snake-reflect-crush-v24</summary>
        public void SetCurled(bool curled)
        {
            _curled = curled;
            viewBobEnabled = !curled;
            attackEnabled = !curled;
            if (_baseMoveSpeed <= 0.01f) _baseMoveSpeed = moveSpeed;
            moveSpeed = curled ? _baseMoveSpeed * curlMoveSpeedMult : _baseMoveSpeed;
            // Kill view-bob / pivot drift that reads as camera shake in 3rd person.
            if (lookPivot != null && _hasLookBase)
                lookPivot.localPosition = _lookPivotBaseLocal;
            if (curled)
                _pitch = Mathf.Clamp(_pitch, -6f, 38f);
        }

        /// <summary>Force a readable 3rd-person pitch when entering curl.</summary>
        public void SetCurlPitch(float pitch)
        {
            _pitch = Mathf.Clamp(pitch, -6f, 38f);
            if (lookPivot != null)
                lookPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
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
            if (!_curled) ApplyViewBob();
        }

        void LateUpdate()
        {
            // CharacterController does not resolve against transform-moved shell colliders —
            // eject sideways so the flying crush box never sinks Ezhidze into the mesh.
            ResolveBossShellCrush();
        }

        void Look()
        {
            float mx = Input.GetAxisRaw("Mouse X") * mouseSensitivity;
            float my = Input.GetAxisRaw("Mouse Y") * mouseSensitivity;
            _yaw += mx;
            float pMin = _curled ? -6f : minPitch;
            float pMax = _curled ? 38f : maxPitch;
            _pitch = Mathf.Clamp(_pitch - my, pMin, pMax);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (lookPivot != null)
                lookPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        void ApplyViewBob()
        {
            // Never bob while curled — 3rd-person cam is world-detached and must stay rock-steady.
            if (_curled || !viewBobEnabled || lookPivot == null || !_hasLookBase) return;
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
                _jumpsRemaining = 1;
                if (_verticalVelocity < 0f) _verticalVelocity = -2f;
            }
            _wasGrounded = grounded;

            // Single jump only (Space once while grounded).
            if (GameSettings.Down(GameAction.Jump) && grounded && _jumpsRemaining > 0)
            {
                _verticalVelocity = jumpSpeed;
                _jumpsRemaining = 0;
            }

            float h = GameSettings.Axis(GameAction.Left, GameAction.Right);
            float v = GameSettings.Axis(GameAction.Back, GameAction.Forward);
            Vector3 wish = (transform.right * h + transform.forward * v).normalized;
            _verticalVelocity += gravity * Time.deltaTime;
            Vector3 velocity = wish * moveSpeed + Vector3.up * _verticalVelocity;
            _cc.Move(velocity * Time.deltaTime);
        }

        BossController CachedBoss()
        {
            if (_boss == null || Time.time - _bossCacheAt > 2f)
            {
                _boss = FindObjectOfType<BossController>();
                _bossCacheAt = Time.time;
            }
            return _boss;
        }

        /// <summary>
        /// If Arkavrik's open shell presses through the player capsule, slide/eject horizontally
        /// out of the box footprint (toward Colosseum edge) — never sink into floor/wall faces.
        /// </summary>
        void ResolveBossShellCrush()
        {
            if (_cc == null || !_cc.enabled) return;
            var boss = CachedBoss();
            if (boss == null || boss.IsDead || boss.platform == null) return;

            Transform plat = boss.platform;
            Vector3 c = plat.position;
            float half = ArkavrikRig.CubeSize * 0.5f;
            float floorTop = c.y + ArkavrikRig.CubeFloor;
            float shellTop = c.y + ArkavrikRig.CubeTopY;

            Vector3 p = transform.position;
            float feet = p.y;
            float head = p.y + Mathf.Max(0.6f, _cc.height);
            float rad = Mathf.Max(0.2f, _cc.radius);

            float dx = p.x - c.x;
            float dz = p.z - c.z;
            float ax = Mathf.Abs(dx);
            float az = Mathf.Abs(dz);
            float footprint = half + rad * 0.35f;
            if (ax > footprint || az > footprint) return;

            // Legitimately standing inside the open shell on its floor — keep (walls still solid).
            bool onShellFloor = feet >= floorTop - 0.4f && feet <= floorTop + 0.55f && head > floorTop + 0.2f;
            bool deepInside = ax < half - rad && az < half - rad;
            if (onShellFloor && deepInside) return;

            // Crush / interpenetration: capsule overlaps the descending shell volume.
            bool overlapsShellY = head > c.y - 0.05f && feet < shellTop + 0.25f;
            if (!overlapsShellY) return;

            // Prefer outward slide from box center; if centered, push toward arena rim.
            Vector3 away = new Vector3(dx, 0f, dz);
            if (away.sqrMagnitude < 0.04f)
            {
                away = new Vector3(p.x, 0f, p.z);
                if (away.sqrMagnitude < 0.04f) away = Vector3.forward;
            }
            away.Normalize();

            float clearDist = half + rad + 0.45f;
            Vector3 want = new Vector3(c.x, p.y, c.z) + away * clearDist;

            // Keep inside Colosseum playable radius (eject toward walls, not through them).
            float playR = ColosseumBuilder.PlayRadius - 0.55f;
            Vector2 xz = new Vector2(want.x, want.z);
            if (xz.magnitude > playR) xz = xz.normalized * playR;
            want.x = xz.x;
            want.z = xz.y;

            Vector3 delta = want - p;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.0001f) return;

            // Hard eject this frame so the mesh never swallows the capsule.
            _cc.Move(delta);

            // If still overlapping after Move (stuck under floor plate), snap XZ.
            p = transform.position;
            dx = p.x - c.x;
            dz = p.z - c.z;
            if (Mathf.Abs(dx) < clearDist && Mathf.Abs(dz) < clearDist
                && p.y + _cc.height > c.y && p.y < shellTop + 0.25f)
            {
                Vector3 snap = new Vector3(want.x, p.y, want.z);
                _cc.enabled = false;
                transform.position = snap;
                _cc.enabled = true;
            }
        }

        public void ResetLook()
        {
            _pitch = 0f;
            _yaw = transform.eulerAngles.y;
            _verticalVelocity = -2f;
            _jumpsRemaining = 1;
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
