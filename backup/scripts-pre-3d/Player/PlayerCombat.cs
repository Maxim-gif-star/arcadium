using UnityEngine;

namespace Arcadium
{
    public class PlayerCombat : MonoBehaviour
    {
        public Camera playerCamera;
        public PlayerHealth health;
        public float biteRange = 4.5f;
        public float biteDamage = 1f;
        public float biteCooldown = 0.35f;
        public float reflectDuration = 2f;
        public float reflectDamageFactor = 0.75f;
        public GameObject reflectOverlay;
        public GameObject viewmodel;
        public GameObject curlFx;

        public float hurtIFrameSeconds = 0.65f;

        float _biteTimer;
        float _reflectTimer;
        float _hurtTimer;
        bool _reflecting;
        BossController _boss;

        public bool IsReflecting => _reflecting;

        void Awake()
        {
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
            if (health == null) health = GetComponent<PlayerHealth>();
        }

        void Start()
        {
            _boss = FindObjectOfType<BossController>();
            SetReflectVisual(false);
        }

        void Update()
        {
            _biteTimer -= Time.deltaTime;
            _hurtTimer -= Time.deltaTime;
            if (_reflecting)
            {
                _reflectTimer -= Time.deltaTime;
                if (_reflectTimer <= 0f) EndReflect(false);
            }

            if (health != null && health.IsDead) return;

            if (Input.GetMouseButtonDown(0) && _biteTimer <= 0f && !_reflecting)
                TryBite();

            if (Input.GetMouseButtonDown(1) && !_reflecting)
                BeginReflect();
        }

        void TryBite()
        {
            _biteTimer = biteCooldown;
            AudioDirector.Instance?.PlayBite();

            if (playerCamera == null) return;
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, biteRange))
            {
                var part = hit.collider.GetComponentInParent<BiteablePart>();
                if (part != null)
                {
                    part.ReceiveBite(biteDamage);
                    return;
                }
            }

            // Soft fallback: damage boss if looking roughly toward center and close enough.
            if (_boss != null)
            {
                Vector3 toBoss = _boss.transform.position - playerCamera.transform.position;
                if (toBoss.magnitude <= biteRange + 2f &&
                    Vector3.Dot(playerCamera.transform.forward, toBoss.normalized) > 0.55f)
                {
                    _boss.ReceiveBite(biteDamage * 0.5f, "body");
                }
            }
        }

        void BeginReflect()
        {
            _reflecting = true;
            _reflectTimer = reflectDuration;
            SetReflectVisual(true);
            AudioDirector.Instance?.PlayCurl();
        }

        void EndReflect(bool success)
        {
            _reflecting = false;
            _reflectTimer = 0f;
            SetReflectVisual(false);
            if (success && health != null)
                health.Heal(1f);
        }

        void SetReflectVisual(bool on)
        {
            if (reflectOverlay != null) reflectOverlay.SetActive(on);
            if (curlFx != null) curlFx.SetActive(on);
            if (viewmodel != null) viewmodel.SetActive(!on);
        }

        /// <summary>Boss attack pipeline. Returns true if player was hit (or reflected).</summary>
        public bool ResolveIncomingAttack(float damage, out float reflectedToBoss)
        {
            reflectedToBoss = 0f;
            if (health == null || health.IsDead) return false;
            if (_hurtTimer > 0f) return false;

            if (_reflecting)
            {
                reflectedToBoss = damage * reflectDamageFactor;
                EndReflect(true);
                _hurtTimer = hurtIFrameSeconds * 0.5f;
                return true;
            }

            health.TakeDamage(damage);
            _hurtTimer = hurtIFrameSeconds;
            return true;
        }
    }
}
