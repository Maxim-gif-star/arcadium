using UnityEngine;

namespace Arcadium
{
    public class PlayerCombat : MonoBehaviour
    {
        public Camera playerCamera;
        public PlayerHealth health;
        [Tooltip("Melee reach in world units, measured from the camera to the bitten surface.")]
        public float biteRange = 3.2f;
        public float biteDamage = 1f;
        public float biteCooldown = 0.4f;
        public float reflectDuration = 2f;
        public float reflectDamageFactor = 0.75f;
        public GameObject reflectOverlay;
        public GameObject viewmodel;
        public GameObject curlFx;

        public float hurtIFrameSeconds = 0.65f;

        [Header("Melee limits")]
        public float biteRadius = 0.35f;
        [Tooltip("Hard cap so older serialized scenes can never bite from across the arena.")]
        public float meleeRangeCap = 3.6f;
        public bool legacySoftFallback = false;
        public ViewmodelAnimator viewAnim;
        public FpsHands hands;

        float _biteTimer;
        float _reflectTimer;
        float _hurtTimer;
        bool _reflecting;
        bool _nextIsClaw;
        BossController _boss;
        ParticleSystem _hitSparks;

        public bool IsReflecting => _reflecting;
        public bool TargetInRange { get; private set; }
        public float EffectiveRange => Mathf.Min(biteRange, meleeRangeCap);

        void Awake()
        {
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
            if (health == null) health = GetComponent<PlayerHealth>();
        }

        void Start()
        {
            _boss = FindObjectOfType<BossController>();
            if (hands == null && viewmodel != null) hands = viewmodel.GetComponent<FpsHands>();
            if (hands == null) hands = GetComponentInChildren<FpsHands>(true);
            if (viewAnim == null && viewmodel != null) viewAnim = viewmodel.GetComponent<ViewmodelAnimator>();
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

            if (PauseMenu.IsPaused) return;

            if (health != null && health.IsDead)
            {
                TargetInRange = false;
                return;
            }

            TargetInRange = FindBiteTarget(out _, out _);

            if (GameSettings.Down(GameAction.Bite) && _biteTimer <= 0f && !_reflecting)
                TryBite();

            if (GameSettings.Down(GameAction.Curl) && !_reflecting)
                BeginReflect();
        }

        /// <summary>Sphere-cast from the eye: only boss parts within melee reach count.</summary>
        bool FindBiteTarget(out BiteablePart part, out Vector3 point)
        {
            part = null;
            point = Vector3.zero;
            if (playerCamera == null) return false;

            float range = EffectiveRange;
            Transform ct = playerCamera.transform;
            Vector3 origin = ct.position;
            var hits = Physics.SphereCastAll(origin, biteRadius, ct.forward, range, ~0, QueryTriggerInteraction.Collide);

            float best = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                if (col.GetComponentInParent<PlayerCombat>() != null) continue;
                var p = col.GetComponent<BiteablePart>();
                if (p == null) p = col.GetComponentInParent<BiteablePart>();
                if (p == null) continue;

                Vector3 closest = col.ClosestPoint(origin);
                float d = Vector3.Distance(origin, closest);
                if (d > range) continue;
                if (d < best)
                {
                    best = d;
                    part = p;
                    point = closest;
                }
            }
            return part != null;
        }

        void TryBite()
        {
            _biteTimer = biteCooldown;
            AudioDirector.Instance?.PlayBite();

            bool claw = _nextIsClaw;
            _nextIsClaw = !_nextIsClaw;
            if (hands != null)
            {
                hands.PlayClaw();
            }
            else if (viewAnim != null)
            {
                if (claw) viewAnim.PlayClaw();
                else viewAnim.PlayBite();
            }

            if (playerCamera == null) return;

            if (FindBiteTarget(out BiteablePart part, out Vector3 point))
            {
                part.ReceiveBite(biteDamage);
                SpawnHitSparks(point);
                return;
            }

            if (legacySoftFallback && _boss != null)
            {
                Vector3 toBoss = _boss.transform.position - playerCamera.transform.position;
                if (toBoss.magnitude <= EffectiveRange &&
                    Vector3.Dot(playerCamera.transform.forward, toBoss.normalized) > 0.55f)
                {
                    _boss.ReceiveBite(biteDamage * 0.5f, "body");
                }
            }
        }

        void SpawnHitSparks(Vector3 at)
        {
            if (_hitSparks == null)
            {
                var go = new GameObject("BiteSparks");
                _hitSparks = go.AddComponent<ParticleSystem>();
                var main = _hitSparks.main;
                main.loop = false;
                main.playOnAwake = false;
                main.startLifetime = 0.3f;
                main.startSpeed = 3f;
                main.startSize = 0.045f;
                main.startColor = new Color(1f, 0.75f, 0.35f);
                main.maxParticles = 40;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = _hitSparks.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)16) });
                var sol = _hitSparks.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
                var shape = _hitSparks.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.05f;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.material = ArcFx.Translucent(Color.white);
            }
            _hitSparks.transform.position = at;
            _hitSparks.Play();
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
