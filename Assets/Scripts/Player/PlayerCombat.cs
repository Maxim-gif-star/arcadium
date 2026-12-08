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
        [Tooltip("Deprecated: curl deals zero damage (no reflect). Kept for serialized scenes.")]
        public float reflectDamageFactor = 0f;
        public GameObject reflectOverlay;
        public GameObject viewmodel;
        public GameObject curlFx;
        [Header("Curl 3rd-person")]
        // Stamp: slice-waves-peace-v25 — curl is defensive only (no reflect damage).
        public float curlCamDistance = 4.2f;
        public float curlCamHeight = 1.55f;
        public float curlCamLookHeight = 0.55f;
        public float curlCamPitchMin = -6f;
        public float curlCamPitchMax = 38f;
        public float curlCamEnterPitch = 18f;

        public float hurtIFrameSeconds = 0.65f;

        [Header("Melee limits")]
        public float biteRadius = 0.35f;
        [Tooltip("Hard cap so older serialized scenes can never bite from across the arena.")]
        public float meleeRangeCap = 3.6f;
        public bool legacySoftFallback = false;
        public ViewmodelAnimator viewAnim;
        public FpsHands hands;

        float _biteTimer;
        float _hurtTimer;
        bool _reflecting;
        bool _nextIsClaw;
        BossController _boss;
        ParticleSystem _hitSparks;
        PlayerMotor _motor;
        EzhidzeCurlBall _curlBall;
        Transform _camTx;
        Transform _camParent;
        Vector3 _fpsCamLocalPos;
        Quaternion _fpsCamLocalRot;
        bool _camCached;
        bool _thirdPersonActive;

        public bool IsReflecting => _reflecting;
        public bool TargetInRange { get; private set; }
        public float EffectiveRange => Mathf.Min(biteRange, meleeRangeCap);

        void Awake()
        {
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
            if (health == null) health = GetComponent<PlayerHealth>();
            _motor = GetComponent<PlayerMotor>();
        }

        void Start()
        {
            _boss = FindObjectOfType<BossController>();
            if (hands == null && viewmodel != null) hands = viewmodel.GetComponent<FpsHands>();
            if (hands == null) hands = GetComponentInChildren<FpsHands>(true);
            if (viewAnim == null && viewmodel != null) viewAnim = viewmodel.GetComponent<ViewmodelAnimator>();
            _curlBall = EzhidzeCurlBall.Ensure(transform);
            KillLegacyCurlSprites();
            SetReflectVisual(false);
        }

        void Update()
        {
            _biteTimer -= Time.deltaTime;
            _hurtTimer -= Time.deltaTime;

            if (PauseMenu.IsPaused) return;

            if (health != null && health.IsDead)
            {
                TargetInRange = false;
                ForceFpsCamera();
                return;
            }

            TargetInRange = !_reflecting && FindBiteTarget(out _, out _);

            // No attack while curled - move + jump only.
            bool canAttack = !_reflecting && (_motor == null || _motor.attackEnabled);
            if (GameSettings.Down(GameAction.Bite) && _biteTimer <= 0f && canAttack)
                TryBite();

            // RMB = toggle curl (press on / press off). Not hold, no timed expiry.
            if (GameSettings.Down(GameAction.Curl))
            {
                if (_reflecting) EndReflect(false);
                else BeginReflect();
            }
        }

        void LateUpdate()
        {
            // 3rd-person ONLY while RMB curl. Default forever is FPS.
            if (_reflecting)
            {
                ApplyCurlThirdPersonCamera(false);
                _thirdPersonActive = true;
            }
            else if (_thirdPersonActive)
            {
                RestoreFpsCamera();
                _thirdPersonActive = false;
            }
        }

        void OnDisable()
        {
            ForceFpsCamera();
        }

        void OnDestroy()
        {
            ForceFpsCamera();
        }

        /// <summary>Hard guarantee: leave curl / destroy / death never leaves a permanent 3rd-person cam.</summary>
        void ForceFpsCamera()
        {
            if (_reflecting)
            {
                _reflecting = false;
                SetReflectVisual(false);
                if (_motor != null) _motor.SetCurled(false);
            }
            if (_thirdPersonActive || (_camTx != null && _camTx.parent == null && _camCached))
                RestoreFpsCamera();
            _thirdPersonActive = false;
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
            CacheFpsCamera();
            SetReflectVisual(true);
            if (_motor != null)
            {
                _motor.SetCurled(true);
                // Readable behind-the-ball pitch every curl enter (kills flat/FPS aim).
                _motor.SetCurlPitch(curlCamEnterPitch);
            }
            // Instant 3rd-person framing so the first curl frame is not FPS.
            ApplyCurlThirdPersonCamera(true);
            _thirdPersonActive = true;
            AudioDirector.Instance?.PlayCurl();
        }

        void EndReflect(bool success)
        {
            _reflecting = false;
            SetReflectVisual(false);
            RestoreFpsCamera();
            _thirdPersonActive = false;
            if (_motor != null) _motor.SetCurled(false);
            // Toggle exit does not heal; stay FPS after uncurl.
            if (success && health != null)
                health.Heal(1f);
        }

        void SetReflectVisual(bool on)
        {
            // ONLY procedural 3D EzhidzeCurlBall - never flat CurlFX / Art sprites.
            if (reflectOverlay != null) reflectOverlay.SetActive(false);
            if (curlFx != null)
            {
                curlFx.SetActive(false);
                Destroy(curlFx);
                curlFx = null;
            }
            KillLegacyCurlSprites();
            if (viewmodel != null) viewmodel.SetActive(!on);
            if (_curlBall == null) _curlBall = EzhidzeCurlBall.Ensure(transform);
            if (_curlBall != null) _curlBall.Show(on);
        }

        /// <summary>
        /// Strip baked CurlFX quads / curl Art billboards from older Arena scenes.
        /// </summary>
        void KillLegacyCurlSprites()
        {
            DestroyNamedUnder(transform, "CurlFX");
            if (playerCamera != null)
                DestroyNamedUnder(playerCamera.transform, "CurlFX");
            // Any leftover world quads that still sample curl Art textures.
            var renderers = FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                string n = r.gameObject.name;
                if (n == "CurlFX" || n.StartsWith("CurlFX"))
                {
                    Destroy(r.gameObject);
                    continue;
                }
                var mat = r.sharedMaterial;
                if (mat == null || mat.mainTexture == null) continue;
                string tex = mat.mainTexture.name;
                if (tex.IndexOf("vfx-curl", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || tex.IndexOf("ezhidze-curl", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // Keep the procedural 3D ball (no mainTexture / different name).
                    if (r.GetComponentInParent<EzhidzeCurlBall>() != null) continue;
                    Destroy(r.gameObject);
                }
            }
        }

        static void DestroyNamedUnder(Transform root, string name)
        {
            if (root == null) return;
            var hits = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] != null && hits[i].name == name)
                    Destroy(hits[i].gameObject);
            }
        }

        void CacheFpsCamera()
        {
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
            if (playerCamera == null) return;
            _camTx = playerCamera.transform;
            // Cache FPS pose only while still parented (never overwrite after world-detach).
            if (_camTx.parent != null && !_thirdPersonActive)
            {
                _camParent = _camTx.parent;
                _fpsCamLocalPos = _camTx.localPosition;
                _fpsCamLocalRot = _camTx.localRotation;
                _camCached = true;
            }
            else if (!_camCached && _motor != null && _motor.lookPivot != null)
            {
                _camParent = _motor.lookPivot;
                _fpsCamLocalPos = Vector3.zero;
                _fpsCamLocalRot = Quaternion.identity;
                _camCached = true;
            }
        }

        void RestoreFpsCamera()
        {
            if (_camTx == null)
            {
                if (playerCamera != null) _camTx = playerCamera.transform;
                else return;
            }
            if (_camParent == null && _motor != null && _motor.lookPivot != null)
                _camParent = _motor.lookPivot;
            if (_camParent == null)
            {
                // Last resort: reattach under player look pivot child named LookPivot / Main Camera parent.
                var look = transform.Find("LookPivot");
                if (look != null) _camParent = look;
            }
            if (_camParent != null)
                _camTx.SetParent(_camParent, false);
            if (_camCached)
            {
                _camTx.localPosition = _fpsCamLocalPos;
                _camTx.localRotation = _fpsCamLocalRot;
            }
            else
            {
                _camTx.localPosition = Vector3.zero;
                _camTx.localRotation = Quaternion.identity;
            }
            _thirdPersonActive = false;
        }

        void ApplyCurlThirdPersonCamera()
        {
            ApplyCurlThirdPersonCamera(false);
        }

        void ApplyCurlThirdPersonCamera(bool snap)
        {
            if (playerCamera == null) return;
            CacheFpsCamera();
            if (_camTx == null) return;

            // Detach so we can place in world behind the rolling ball.
            if (_camTx.parent != null) _camTx.SetParent(null, true);

            float pitch = _motor != null
                ? Mathf.Clamp(_motor.Pitch, curlCamPitchMin, curlCamPitchMax)
                : curlCamEnterPitch;
            float yaw = _motor != null ? _motor.Yaw : transform.eulerAngles.y;
            Quaternion orbit = Quaternion.Euler(pitch, yaw, 0f);

            // Focus on the procedural ball center (falls back to look-height).
            Vector3 focus = transform.position + Vector3.up * curlCamLookHeight;
            if (_curlBall != null && _curlBall.gameObject.activeInHierarchy)
                focus = _curlBall.transform.position;

            // Orbit behind + world-up lift. Old *0.15f height bug made cam sit flat/wrong.
            Vector3 desired = focus
                + orbit * (Vector3.back * curlCamDistance)
                + Vector3.up * (curlCamHeight * 0.42f);
            desired.y = Mathf.Max(desired.y, transform.position.y + 0.9f);

            Vector3 toFocus = focus - desired;
            if (toFocus.sqrMagnitude < 0.0001f) toFocus = orbit * Vector3.forward;
            Quaternion look = Quaternion.LookRotation(toFocus.normalized, Vector3.up);

            // Hard LateUpdate lock — no position/rotation lerp (lerp vs CC + ball roll = shake).
            // snap flag kept for call sites; both paths are identical on purpose.
            _ = snap;
            _camTx.SetPositionAndRotation(desired, look);
        }

        /// <summary>
        /// Incoming attack pipeline. While curled (RMB ON): player takes 0 and deals 0
        /// (no reflect / return damage). Curl is a defensive ball only.
        /// Stamp: slice-waves-peace-v25
        /// </summary>
        public bool ResolveIncomingAttack(float damage, out float reflectedDamage)
        {
            reflectedDamage = 0f;
            if (health == null || health.IsDead) return false;
            if (_hurtTimer > 0f) return false;

            if (_reflecting)
            {
                // Absorb hit: invulnerable, zero damage dealt back.
                reflectedDamage = 0f;
                _hurtTimer = hurtIFrameSeconds * 0.45f;
                return true;
            }

            health.TakeDamage(damage);
            _hurtTimer = hurtIFrameSeconds;
            return true;
        }
    }
}
