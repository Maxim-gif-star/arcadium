using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Arcadium
{
    public class BossController : MonoBehaviour
    {
        public float maxHp = 40f;
        public float hp = 40f;
        public int wave = 1;
        public Transform platform;
        public Transform bodyBillboard;
        public PlayerCombat player;
        public GameObject slamVfx;
        public GameObject laserVfx;
        public GameObject clawVfx;
        public GameObject tailVfx;
        public Text finaleLine;
        public GameObject poisonRainFx;
        public GameObject finalePoster;

        public BossHitZone cubeZone;
        public BossHitZone tailZone;
        public BossHitZone laserZone;
        public BossHitZone clawZone;

        public float idleBobAmp = 0.18f;
        public float idleBobHz = 0.55f;
        public float windupPunch = 0.55f;

        [Header("3D rig (preferred path)")]
        public ArkavrikRig rig;
        public float platformHalf = 2.75f;
        public float platformTop = 1.2f;
        public float slamWaveSpeed = 8.8f;
        public float tailReach = 8.3f;
        public float clawReach = 7.5f;
        public float clawHalfAngle = 52f;

        [Header("Flying cube altitudes (local Y of CubePlatform)")]
        public float hoverIdleY = 1.6f;
        public float hoverMeleeY = 0.15f;
        public float hoverLaserY = 7.5f;
        public float hoverMoveSeconds = 0.55f;

        bool _fighting;
        bool _dead;
        Coroutine _ai;
        Vector3 _bodyBaseLocal;
        Vector3 _platformBaseLocal;
        bool _hasBodyBase;
        bool _hasPlatformBase;
        float _animLockUntil;
        GameObject _telegraphRing;
        LineRenderer _laserLine;
        LineRenderer _laserTelegraph;
        ParticleSystem _slamBurst;
        ParticleSystem _clawSparks;
        ParticleSystem _tailSparks;

        public bool IsDead => _dead;

        void Start()
        {
            if (player == null) player = FindObjectOfType<PlayerCombat>();
            if (rig == null) rig = GetComponentInChildren<ArkavrikRig>();
            if (rig != null && player != null) rig.lookTarget = player.transform;
            EnsureFlyingCube();
            CacheBases();
            EnsureVisuals();
            EnsureRigVisuals();
            HideCombatFx();
            if (poisonRainFx != null) poisonRainFx.SetActive(false);
            if (finalePoster != null) finalePoster.SetActive(false);
            if (finaleLine != null) finaleLine.gameObject.SetActive(false);
            hp = maxHp;
        }

        /// <summary>Upgrade legacy solid podium into a hollow glowing cube the dino floats inside.</summary>
        void EnsureFlyingCube()
        {
            if (platform == null) return;
            bool hasAura = false;
            for (int i = 0; i < platform.childCount; i++)
            {
                if (platform.GetChild(i).name == "AuraCube") { hasAura = true; break; }
            }
            if (!hasAura)
            {
                ArkavrikRig.BuildPlatform(platform);
                if (rig != null)
                {
                    rig.transform.SetParent(platform, true);
                    rig.transform.localPosition = new Vector3(0f, ArkavrikRig.CubeCenterY - 3.1f, 0f);
                    if (rig.transform.localScale.x > 0.9f)
                        rig.transform.localScale = Vector3.one * 0.72f;
                }
                platformTop = ArkavrikRig.CubeCenterY;
                platformHalf = ArkavrikRig.CubeSize * 0.5f;
            }
            if (!_hasPlatformBase)
            {
                platform.localPosition = new Vector3(platform.localPosition.x, hoverIdleY, platform.localPosition.z);
            }
        }

        IEnumerator MoveHover(float targetY, float seconds = -1f)
        {
            if (platform == null) yield break;
            if (seconds < 0f) seconds = hoverMoveSeconds;
            Vector3 from = platform.localPosition;
            Vector3 to = new Vector3(from.x, targetY, from.z);
            if (seconds <= 0.01f)
            {
                platform.localPosition = to;
                _platformBaseLocal = to;
                _hasPlatformBase = true;
                yield break;
            }
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, t / seconds);
                platform.localPosition = Vector3.Lerp(from, to, u);
                yield return null;
            }
            platform.localPosition = to;
            _platformBaseLocal = to;
            _hasPlatformBase = true;
        }

        void Update()
        {
            // Flying cube aura: soft hover bob while idle between attacks.
            if (_fighting && !_dead && rig != null && platform != null && _hasPlatformBase && !rig.Busy)
            {
                float floatBob = Mathf.Sin(Time.time * 1.35f) * 0.22f;
                var p = _platformBaseLocal;
                platform.localPosition = new Vector3(p.x, p.y + floatBob, p.z);
            }

            if (_dead || bodyBillboard == null || !_hasBodyBase) return;
            if (Time.time < _animLockUntil) return;

            float bob = Mathf.Sin(Time.time * Mathf.PI * 2f * idleBobHz) * idleBobAmp;
            bodyBillboard.localPosition = _bodyBaseLocal + Vector3.up * bob;
            float sway = Mathf.Sin(Time.time * 1.1f) * 3f;
            bodyBillboard.localRotation = Quaternion.Euler(0f, sway, Mathf.Sin(Time.time * 0.8f) * 2f);
        }

        void CacheBases()
        {
            if (bodyBillboard != null)
            {
                _bodyBaseLocal = bodyBillboard.localPosition;
                _hasBodyBase = true;
            }
            if (platform != null)
            {
                _platformBaseLocal = platform.localPosition;
                _hasPlatformBase = true;
            }
        }

        void EnsureVisuals()
        {
            if (bodyBillboard != null)
            {
                // Full subject in frame: shrink oversized bust quads that were half-cut.
                var ls = bodyBillboard.localScale;
                if (ls.x > 8.5f || ls.y > 8.5f)
                    bodyBillboard.localScale = new Vector3(7.2f, 7.2f, 1f);
                var lp = bodyBillboard.localPosition;
                if (lp.y > 4.8f)
                    bodyBillboard.localPosition = new Vector3(lp.x, 3.8f, Mathf.Min(lp.z, 1.2f));

                FixTransparentRenderer(bodyBillboard.GetComponent<Renderer>());
                var face = bodyBillboard.GetComponent<BillboardFacing>();
                if (face == null) face = bodyBillboard.gameObject.AddComponent<BillboardFacing>();
                face.yawOnly = true;
                face.targetCamera = Camera.main;
            }
            if (platform != null)
            {
                FixTransparentRenderer(platform.GetComponent<Renderer>());
                var pp = platform.localPosition;
                if (pp.y > 2.0f)
                    platform.localPosition = new Vector3(pp.x, 1.6f, pp.z);
            }
            CacheBases();

            FixTransparentRenderer(slamVfx != null ? slamVfx.GetComponent<Renderer>() : null);
            FixTransparentRenderer(laserVfx != null ? laserVfx.GetComponent<Renderer>() : null);
            FixTransparentRenderer(clawVfx != null ? clawVfx.GetComponent<Renderer>() : null);
            FixTransparentRenderer(poisonRainFx != null ? poisonRainFx.GetComponent<Renderer>() : null);

            if (_telegraphRing == null)
            {
                _telegraphRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                _telegraphRing.name = "TelegraphRing";
                _telegraphRing.transform.SetParent(transform, false);
                _telegraphRing.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                Object.Destroy(_telegraphRing.GetComponent<Collider>());
                var mr = _telegraphRing.GetComponent<MeshRenderer>();
                mr.sharedMaterial = MakeUnlitTransparent(new Color(1f, 0.25f, 0.35f, 0.35f));
                _telegraphRing.SetActive(false);
            }

            if (_laserLine == null)
                _laserLine = CreateBeamLine("LaserBeam", new Color(1f, 0.2f, 0.85f, 0.95f), 0.35f);
            if (_laserTelegraph == null)
                _laserTelegraph = CreateBeamLine("LaserTelegraph", new Color(1f, 0.85f, 0.2f, 0.55f), 0.08f);

            if (tailVfx == null)
            {
                tailVfx = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tailVfx.name = "VFX_TailSweep";
                tailVfx.transform.SetParent(transform, false);
                Object.Destroy(tailVfx.GetComponent<Collider>());
                tailVfx.GetComponent<MeshRenderer>().sharedMaterial =
                    MakeUnlitTransparent(new Color(0.7f, 0.2f, 1f, 0.55f));
                tailVfx.SetActive(false);
            }

            if (_slamBurst == null)
                _slamBurst = CreateBurst("SlamBurst", new Color(0.4f, 1f, 1f), 28);
            if (_clawSparks == null)
                _clawSparks = CreateBurst("ClawSparks", new Color(1f, 0.45f, 0.2f), 18);
            if (_tailSparks == null)
                _tailSparks = CreateBurst("TailSparks", new Color(0.85f, 0.3f, 1f), 16);
        }

        static void FixTransparentRenderer(Renderer r)
        {
            if (r == null) return;
            var shader = Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default");
            if (shader == null) return;
            var src = r.sharedMaterial;
            var mat = new Material(shader);
            if (src != null && src.mainTexture != null)
            {
                mat.mainTexture = src.mainTexture;
                mat.color = Color.white;
            }
            else
            {
                mat.color = src != null ? src.color : Color.white;
            }
            r.sharedMaterial = mat;
        }

        static Material MakeUnlitTransparent(Color c)
        {
            // Sprites/Default honours the tint colour; Unlit/Transparent ignores it.
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader);
            mat.color = c;
            return mat;
        }

        LineRenderer CreateBeamLine(string name, Color color, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.startWidth = width;
            lr.endWidth = width * 0.65f;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            lr.material = new Material(shader) { color = Color.white };
            lr.startColor = color;
            lr.endColor = color;
            go.SetActive(false);
            return lr;
        }

        ParticleSystem CreateBurst(string name, Color color, int count)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 0.55f;
            main.startSpeed = 6f;
            main.startSize = 0.25f;
            main.startColor = color;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.6f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = MakeUnlitTransparent(color);
            go.SetActive(false);
            return ps;
        }

        void HideCombatFx()
        {
            if (slamVfx != null) slamVfx.SetActive(false);
            if (laserVfx != null) laserVfx.SetActive(false);
            if (clawVfx != null) clawVfx.SetActive(false);
            if (tailVfx != null) tailVfx.SetActive(false);
            if (_telegraphRing != null) _telegraphRing.SetActive(false);
            if (_laserLine != null) _laserLine.gameObject.SetActive(false);
            if (_laserTelegraph != null) _laserTelegraph.gameObject.SetActive(false);
            if (_ringLine != null) _ringLine.gameObject.SetActive(false);
            if (_ringGlow != null) _ringGlow.gameObject.SetActive(false);
            if (_laserGlow != null) _laserGlow.gameObject.SetActive(false);
            if (_clawWedge != null) _clawWedge.SetActive(false);
            if (rig != null)
            {
                rig.SetMouthGlow(false);
                rig.SetTrails(false, false);
            }
        }

        public void BeginFight()
        {
            if (_fighting || _dead) return;
            _fighting = true;
            wave = 1;
            AudioDirector.Instance?.PlayWaveMusic(1);
            _ai = StartCoroutine(rig != null ? FightLoop3D() : FightLoop());
        }

        /// <summary>Full restart of the encounter: HP, wave, pose, effects and the attack loop all back to the start.</summary>
        public void ResetFight()
        {
            StopAllCoroutines();
            _ai = null;
            _fighting = false;
            _dead = false;
            hp = maxHp;
            wave = 1;
            _animLockUntil = 0f;
            cubeZone?.SetActiveWindow(false);
            tailZone?.SetActiveWindow(false);
            laserZone?.SetActiveWindow(false);
            clawZone?.SetActiveWindow(false);
            HideCombatFx();
            HideDisc();
            if (_hasPlatformBase && platform != null) platform.localPosition = _platformBaseLocal;
            if (_hasBodyBase && bodyBillboard != null)
            {
                bodyBillboard.localPosition = _bodyBaseLocal;
                bodyBillboard.localRotation = Quaternion.identity;
            }
            rig?.ResetState();
            if (poisonRainFx != null) poisonRainFx.SetActive(false);
            if (finalePoster != null) finalePoster.SetActive(false);
            if (finaleLine != null) finaleLine.gameObject.SetActive(false);
            AudioDirector.Instance?.StopAmbient();
            BeginFight();
        }

        public void ReceiveBite(float damage, string partId)
        {
            if (_dead || !_fighting) return;
            rig?.HitFlash();
            hp -= Mathf.Max(0.1f, damage);
            EvaluateWave();
            if (hp <= 0f) Die();
        }

        public void ReceiveReflectedDamage(float damage)
        {
            if (_dead || !_fighting) return;
            hp -= Mathf.Max(0.1f, damage);
            EvaluateWave();
            if (hp <= 0f) Die();
        }

        void EvaluateWave()
        {
            float ratio = hp / maxHp;
            int next = ratio > 0.66f ? 1 : ratio > 0.33f ? 2 : 3;
            if (next != wave)
            {
                wave = next;
                AudioDirector.Instance?.PlayWaveMusic(wave);
            }
        }

        IEnumerator FightLoop()
        {
            while (!_dead && _fighting)
            {
                yield return CubeSlamAttack();
                if (_dead) yield break;
                yield return new WaitForSeconds(1.1f);

                yield return TailAttack();
                if (_dead) yield break;
                yield return new WaitForSeconds(1.0f);

                if (wave >= 2)
                {
                    yield return LaserAttack();
                    if (_dead) yield break;
                    yield return new WaitForSeconds(1.2f);
                }

                if (wave >= 3)
                {
                    yield return ClawAttack();
                    if (_dead) yield break;
                    yield return new WaitForSeconds(0.9f);
                }
            }
        }

        IEnumerator Windup(float seconds, Vector3 punchDir)
        {
            if (bodyBillboard == null || !_hasBodyBase)
            {
                yield return new WaitForSeconds(seconds);
                yield break;
            }

            _animLockUntil = Time.time + seconds + 0.05f;
            float t = 0f;
            Vector3 from = _bodyBaseLocal;
            Vector3 to = _bodyBaseLocal + punchDir.normalized * windupPunch;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, t / seconds);
                bodyBillboard.localPosition = Vector3.Lerp(from, to, u);
                bodyBillboard.localRotation = Quaternion.Euler(-12f * u, 0f, 8f * u);
                yield return null;
            }
        }

        IEnumerator RecoverPose(float seconds)
        {
            if (bodyBillboard == null || !_hasBodyBase)
            {
                yield return new WaitForSeconds(seconds);
                yield break;
            }

            Vector3 from = bodyBillboard.localPosition;
            Quaternion fromRot = bodyBillboard.localRotation;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, t / seconds);
                bodyBillboard.localPosition = Vector3.Lerp(from, _bodyBaseLocal, u);
                bodyBillboard.localRotation = Quaternion.Slerp(fromRot, Quaternion.identity, u);
                yield return null;
            }
            bodyBillboard.localPosition = _bodyBaseLocal;
            bodyBillboard.localRotation = Quaternion.identity;
            _animLockUntil = 0f;
        }

        IEnumerator ShowRingTelegraph(float radius, float seconds, Color color)
        {
            if (_telegraphRing == null) yield break;
            _telegraphRing.SetActive(true);
            var mr = _telegraphRing.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                var mat = mr.material;
                mat.color = color;
            }
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / seconds);
                float r = Mathf.Lerp(radius * 0.35f, radius, u);
                _telegraphRing.transform.localScale = new Vector3(r, 0.02f, r);
                yield return null;
            }
        }

        IEnumerator CubeSlamAttack()
        {
            yield return ShowRingTelegraph(6.5f, 0.55f, new Color(1f, 0.3f, 0.4f, 0.4f));
            yield return Windup(0.35f, Vector3.up + Vector3.back * 0.2f);

            if (platform != null && _hasPlatformBase)
            {
                float t = 0f;
                while (t < 0.28f)
                {
                    t += Time.deltaTime;
                    platform.localPosition = _platformBaseLocal + Vector3.down * (0.55f * (t / 0.28f));
                    yield return null;
                }
                platform.localPosition = _platformBaseLocal;
            }

            AudioDirector.Instance?.PlayCubeSlam();
            if (slamVfx != null)
            {
                slamVfx.SetActive(true);
                slamVfx.transform.position = new Vector3(0f, 0.08f, 0f);
                slamVfx.transform.localScale = new Vector3(2f, 2f, 1f);
            }
            PlayBurst(_slamBurst, new Vector3(0f, 0.4f, 0f));

            if (cubeZone != null)
            {
                cubeZone.damage = 0.5f;
                cubeZone.SetActiveWindow(true);
            }
            TryRadialHit(0.5f, 6.5f);

            float pulse = 0f;
            while (pulse < 0.4f)
            {
                pulse += Time.deltaTime;
                if (slamVfx != null)
                {
                    float s = Mathf.Lerp(2f, 9f, pulse / 0.4f);
                    slamVfx.transform.localScale = new Vector3(s, s, 1f);
                }
                yield return null;
            }

            cubeZone?.SetActiveWindow(false);
            if (slamVfx != null) slamVfx.SetActive(false);
            if (_telegraphRing != null) _telegraphRing.SetActive(false);
            yield return RecoverPose(0.2f);
        }

        IEnumerator TailAttack()
        {
            yield return ShowRingTelegraph(4.5f, 0.35f, new Color(0.75f, 0.25f, 1f, 0.4f));
            yield return Windup(0.25f, Vector3.right);

            AudioDirector.Instance?.PlayTail();
            if (tailVfx != null)
            {
                tailVfx.SetActive(true);
                tailVfx.transform.localPosition = new Vector3(-3f, 1.2f, -2f);
                tailVfx.transform.localScale = new Vector3(1.2f, 0.4f, 6f);
            }
            PlayBurst(_tailSparks, new Vector3(0f, 1.2f, -3f));

            float t = 0f;
            while (t < 0.45f)
            {
                t += Time.deltaTime;
                float u = t / 0.45f;
                if (tailVfx != null)
                {
                    float ang = Mathf.Lerp(-50f, 50f, u);
                    tailVfx.transform.localRotation = Quaternion.Euler(0f, ang, 12f);
                    tailVfx.transform.localPosition = new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad) * 2f, 1.2f, -2.5f);
                }
                yield return null;
            }

            if (tailZone != null)
            {
                tailZone.damage = 1f;
                tailZone.SetActiveWindow(true);
            }
            TryDirectionalHit(1f, 10f);
            yield return new WaitForSeconds(0.15f);
            tailZone?.SetActiveWindow(false);
            if (tailVfx != null) tailVfx.SetActive(false);
            if (_telegraphRing != null) _telegraphRing.SetActive(false);
            yield return RecoverPose(0.18f);
        }

        IEnumerator LaserAttack()
        {
            Vector3 origin = bodyBillboard != null
                ? bodyBillboard.position + Vector3.up * 0.8f + bodyBillboard.forward * -0.5f
                : transform.position + Vector3.up * 5.2f;

            // Telegraph aim line
            if (_laserTelegraph != null)
            {
                _laserTelegraph.gameObject.SetActive(true);
                float warn = 0f;
                while (warn < 0.65f)
                {
                    warn += Time.deltaTime;
                    AimLine(_laserTelegraph, origin, PlayerAimPoint());
                    yield return null;
                }
            }

            yield return Windup(0.2f, Vector3.forward);
            AudioDirector.Instance?.PlayLaser();

            if (laserVfx != null)
            {
                laserVfx.SetActive(true);
                AimLaserQuad();
            }
            if (_laserLine != null) _laserLine.gameObject.SetActive(true);
            if (_laserTelegraph != null) _laserTelegraph.gameObject.SetActive(false);

            if (laserZone != null)
            {
                laserZone.damage = 1.5f;
                laserZone.SetActiveWindow(true);
            }

            bool laserHitApplied = false;
            float t = 0f;
            while (t < 0.85f)
            {
                t += Time.deltaTime;
                origin = bodyBillboard != null
                    ? bodyBillboard.position + Vector3.up * 0.8f
                    : transform.position + Vector3.up * 5.2f;
                Vector3 aim = PlayerAimPoint();
                AimLine(_laserLine, origin, aim);
                AimLaserQuad();
                // One readable beam tick (i-frames also protect against spam).
                if (!laserHitApplied && player != null)
                {
                    Vector3 toPlayer = player.transform.position + Vector3.up - origin;
                    float dist = toPlayer.magnitude;
                    if (dist < 16f)
                    {
                        float align = Vector3.Dot(toPlayer.normalized, (aim - origin).normalized);
                        if (align > 0.92f)
                        {
                            laserHitApplied = true;
                            if (player.ResolveIncomingAttack(1.5f, out float reflected) && reflected > 0f)
                                ReceiveReflectedDamage(reflected);
                        }
                    }
                }
                yield return null;
            }

            laserZone?.SetActiveWindow(false);
            if (laserVfx != null) laserVfx.SetActive(false);
            if (_laserLine != null) _laserLine.gameObject.SetActive(false);
            yield return RecoverPose(0.2f);
        }

        IEnumerator ClawAttack()
        {
            yield return ShowRingTelegraph(5f, 0.3f, new Color(1f, 0.55f, 0.2f, 0.4f));
            yield return Windup(0.28f, Vector3.forward + Vector3.right * 0.4f);

            AudioDirector.Instance?.PlayClaw();
            if (clawVfx != null)
            {
                clawVfx.SetActive(true);
                Vector3 toward = player != null ? player.transform.position : transform.position + Vector3.forward * 4f;
                clawVfx.transform.position = toward + Vector3.up * 1.4f;
                clawVfx.transform.rotation = Quaternion.LookRotation(
                    (toward - transform.position).normalized) * Quaternion.Euler(0f, 0f, -35f);
                clawVfx.transform.localScale = new Vector3(4f, 3f, 1f);
            }
            PlayBurst(_clawSparks, player != null
                ? player.transform.position + Vector3.up
                : transform.position + Vector3.forward * 3f);

            if (clawZone != null)
            {
                clawZone.damage = 1f;
                clawZone.SetActiveWindow(true);
            }
            TryDirectionalHit(1f, 8f);

            float t = 0f;
            while (t < 0.4f)
            {
                t += Time.deltaTime;
                if (clawVfx != null)
                {
                    clawVfx.transform.Rotate(0f, 0f, -220f * Time.deltaTime, Space.Self);
                    float s = Mathf.Lerp(4f, 5.5f, t / 0.4f);
                    clawVfx.transform.localScale = new Vector3(s, s * 0.75f, 1f);
                }
                yield return null;
            }

            clawZone?.SetActiveWindow(false);
            if (clawVfx != null) clawVfx.SetActive(false);
            if (_telegraphRing != null) _telegraphRing.SetActive(false);
            yield return RecoverPose(0.18f);
        }

        void AimLaserQuad()
        {
            if (laserVfx == null || player == null) return;
            Vector3 from = laserVfx.transform.position;
            if (bodyBillboard != null)
                from = bodyBillboard.position + Vector3.up * 0.6f;
            laserVfx.transform.position = from;
            Vector3 to = PlayerAimPoint();
            Vector3 dir = to - from;
            if (dir.sqrMagnitude < 0.01f) return;
            laserVfx.transform.rotation = Quaternion.LookRotation(dir.normalized);
            float len = Mathf.Clamp(dir.magnitude, 2f, 18f);
            laserVfx.transform.localScale = new Vector3(0.55f, 0.55f, len);
        }

        static void AimLine(LineRenderer lr, Vector3 from, Vector3 to)
        {
            if (lr == null) return;
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
        }

        Vector3 PlayerAimPoint()
        {
            if (player == null) return transform.position + Vector3.forward * 8f + Vector3.up;
            return player.transform.position + Vector3.up * 1.0f;
        }

        void PlayBurst(ParticleSystem ps, Vector3 worldPos)
        {
            if (ps == null) return;
            ps.gameObject.SetActive(true);
            ps.transform.position = worldPos;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play();
        }

        void TryRadialHit(float damage, float radius)
        {
            if (player == null) return;
            float dist = Vector3.Distance(
                new Vector3(player.transform.position.x, 0f, player.transform.position.z),
                Vector3.zero);
            if (dist <= radius)
            {
                if (player.ResolveIncomingAttack(damage, out float reflected) && reflected > 0f)
                    ReceiveReflectedDamage(reflected);
            }
        }

        void TryDirectionalHit(float damage, float maxDist)
        {
            if (player == null) return;
            Vector3 toPlayer = player.transform.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.magnitude > maxDist) return;
            if (player.ResolveIncomingAttack(damage, out float reflected) && reflected > 0f)
                ReceiveReflectedDamage(reflected);
        }

        void Die()
        {
            if (_dead) return;
            _dead = true;
            _fighting = false;
            if (_ai != null) StopCoroutine(_ai);
            cubeZone?.SetActiveWindow(false);
            tailZone?.SetActiveWindow(false);
            laserZone?.SetActiveWindow(false);
            clawZone?.SetActiveWindow(false);
            HideCombatFx();
            StartCoroutine(FinaleRoutine());
        }

        void ShowFinalePoster()
        {
            if (finalePoster == null) return;
            var rt = finalePoster.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            var raw = finalePoster.GetComponent<RawImage>();
            if (raw != null && raw.texture != null)
            {
                var fit = finalePoster.GetComponent<AspectRatioFitter>();
                if (fit == null) fit = finalePoster.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = raw.texture.width / (float)raw.texture.height;
            }
            finalePoster.SetActive(true);
            finalePoster.transform.SetAsLastSibling();
            if (finaleLine != null) finaleLine.transform.SetAsLastSibling();
        }

        IEnumerator FinaleRoutine()
        {
            AudioDirector.Instance?.StartFinaleAudio();
            if (rig != null) yield return rig.DeathCollapse(1.9f);
            if (bodyBillboard != null)
            {
                float t = 0f;
                Quaternion start = bodyBillboard.rotation;
                Quaternion end = start * Quaternion.Euler(75f, 0f, 20f);
                Vector3 startPos = bodyBillboard.position;
                Vector3 endPos = startPos + Vector3.down * 2.5f + Vector3.forward * 1.5f;
                while (t < 1.6f)
                {
                    t += Time.deltaTime;
                    float u = Mathf.SmoothStep(0f, 1f, t / 1.6f);
                    bodyBillboard.rotation = Quaternion.Slerp(start, end, u);
                    bodyBillboard.position = Vector3.Lerp(startPos, endPos, u);
                    yield return null;
                }
            }

            if (finaleLine != null)
            {
                finaleLine.text = "Forgive us — they forced us";
                finaleLine.gameObject.SetActive(true);
            }
            if (poisonRainFx != null) poisonRainFx.SetActive(true);
            ShowFinalePoster();

            var motor = player != null ? player.GetComponent<PlayerMotor>() : null;
            motor?.SetControl(true);
            yield return new WaitForSeconds(6f);
            if (finaleLine != null) finaleLine.gameObject.SetActive(false);
        }

        // =====================================================================================
        // 3D rig attacks: every strike is a real, dodgeable volume with a visible windup.
        // =====================================================================================

        LineRenderer _ringLine;
        LineRenderer _ringGlow;
        LineRenderer _laserGlow;
        GameObject _clawWedge;

        void EnsureRigVisuals()
        {
            if (rig == null) return;
            if (_ringLine == null)
                _ringLine = CreateRingLine("ShockRing", new Color(0.35f, 1f, 1f, 0.95f), 0.55f);
            if (_ringGlow == null)
                _ringGlow = CreateRingLine("ShockRingGlow", new Color(0.35f, 0.8f, 1f, 0.3f), 1.7f);
            if (_laserGlow == null)
                _laserGlow = CreateBeamLine("LaserGlow", new Color(1f, 0.35f, 0.9f, 0.28f), 1.1f);
            if (_clawWedge == null)
            {
                _clawWedge = new GameObject("ClawWedge");
                _clawWedge.transform.SetParent(transform, false);
                var mf = _clawWedge.AddComponent<MeshFilter>();
                mf.sharedMesh = BuildWedge(clawReach, clawHalfAngle, 20);
                var mr = _clawWedge.AddComponent<MeshRenderer>();
                mr.sharedMaterial = MakeUnlitTransparent(new Color(1f, 0.5f, 0.15f, 0.34f));
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _clawWedge.SetActive(false);
            }
            if (laserVfx != null) laserVfx.SetActive(false);
            if (slamVfx != null) slamVfx.SetActive(false);
        }

        LineRenderer CreateRingLine(string name, Color color, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.alignment = LineAlignment.TransformZ;
            lr.positionCount = 64;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = MakeUnlitTransparent(Color.white);
            lr.startColor = color;
            lr.endColor = color;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.SetActive(false);
            return lr;
        }

        static void SetCircle(LineRenderer lr, float radius, float y)
        {
            if (lr == null) return;
            int n = lr.positionCount;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
            }
        }

        static Mesh BuildWedge(float radius, float halfAngleDeg, int segments)
        {
            var verts = new Vector3[segments + 2];
            var tris = new int[segments * 3];
            verts[0] = Vector3.zero;
            for (int i = 0; i <= segments; i++)
            {
                float ang = Mathf.Lerp(-halfAngleDeg, halfAngleDeg, i / (float)segments) * Mathf.Deg2Rad;
                verts[i + 1] = new Vector3(Mathf.Sin(ang) * radius, 0f, Mathf.Cos(ang) * radius);
            }
            for (int i = 0; i < segments; i++)
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = i + 2;
            }
            var mesh = new Mesh { name = "ClawWedge" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        IEnumerator Wrap(IEnumerator inner, System.Action onDone)
        {
            yield return inner;
            onDone();
        }

        float HeightAboveGround(Vector3 p)
        {
            bool onPlatform = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < platformHalf + 0.2f;
            return p.y - (onPlatform ? platformTop : 0f);
        }

        static float HorizontalDistance(Vector3 p)
        {
            return new Vector2(p.x, p.z).magnitude;
        }

        void ApplyHit(float damage)
        {
            if (player == null) return;
            if (player.ResolveIncomingAttack(damage, out float reflected) && reflected > 0f)
                ReceiveReflectedDamage(reflected);
        }

        IEnumerator ShowDisc(float radius, float seconds, Color color)
        {
            if (_telegraphRing == null) yield break;
            _telegraphRing.SetActive(true);
            var mr = _telegraphRing.GetComponent<MeshRenderer>();
            if (mr != null) mr.material.color = color;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / seconds);
                float d = Mathf.Lerp(radius * 0.8f, radius * 2f, u);
                _telegraphRing.transform.localScale = new Vector3(d, 0.02f, d);
                yield return null;
            }
        }

        void HideDisc()
        {
            if (_telegraphRing != null) _telegraphRing.SetActive(false);
        }

        IEnumerator FightLoop3D()
        {
            yield return MoveHover(hoverIdleY, 0.8f);
            yield return new WaitForSeconds(0.4f);
            int last = -1;
            while (!_dead && _fighting)
            {
                int poolSize = wave >= 3 ? 4 : wave >= 2 ? 3 : 2;
                int pick;
                do { pick = Random.Range(0, poolSize); } while (pick == last && poolSize > 1);
                last = pick;

                switch (pick)
                {
                    case 0: yield return CubeSlam3D(); break;
                    case 1: yield return TailSpin3D(); break;
                    case 2: yield return Laser3D(); break;
                    default: yield return Claw3D(); break;
                }

                if (_dead) yield break;
                yield return MoveHover(hoverIdleY, 0.45f);
                rig.LockFacing(false);
                float rest = Mathf.Lerp(1.9f, 1.0f, (wave - 1) / 2f);
                yield return new WaitForSeconds(rest);
            }
        }

        IEnumerator CubeSlam3D()
        {
            // Descend into the arena so the player can reach limbs.
            yield return MoveHover(hoverMeleeY);
            const float tele = 0.9f;
            rig.LockFacing(true);
            StartCoroutine(ShowDisc(12.4f, tele, new Color(1f, 0.25f, 0.35f, 0.2f)));
            yield return rig.Windup(RigAttack.Slam, tele);
            yield return rig.Strike(RigAttack.Slam, 0.12f);
            HideDisc();

            StartCoroutine(PlatformDip(0.3f));
            AudioDirector.Instance?.PlayCubeSlam();
            PlayBurst(_slamBurst, new Vector3(0f, platformTop + 0.3f, 0f));

            if (player != null)
            {
                Vector3 p = player.transform.position;
                bool onPlatform = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < platformHalf + 0.2f;
                if (onPlatform && HeightAboveGround(p) < 0.9f) ApplyHit(0.5f);
            }

            float r0 = platformHalf + 0.15f;
            float maxR = ColosseumBuilder.PlayRadius;
            float duration = (maxR - r0) / slamWaveSpeed;
            bool hit = false;
            _ringLine.gameObject.SetActive(true);
            _ringGlow.gameObject.SetActive(true);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float r = r0 + slamWaveSpeed * t;
                SetCircle(_ringLine, r, 0.12f);
                SetCircle(_ringGlow, r, 0.1f);
                if (!hit && player != null)
                {
                    Vector3 p = player.transform.position;
                    if (Mathf.Abs(HorizontalDistance(p) - r) < 0.95f && HeightAboveGround(p) < 0.9f)
                    {
                        hit = true;
                        ApplyHit(0.5f);
                    }
                }
                yield return null;
            }
            _ringLine.gameObject.SetActive(false);
            _ringGlow.gameObject.SetActive(false);
            yield return rig.Recover(0.4f);
        }

        IEnumerator PlatformDip(float seconds)
        {
            if (platform == null || !_hasPlatformBase) yield break;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float u = t / seconds;
                float k = u < 0.35f ? u / 0.35f : 1f - (u - 0.35f) / 0.65f;
                platform.localPosition = _platformBaseLocal + Vector3.down * (0.22f * Mathf.Clamp01(k));
                yield return null;
            }
            platform.localPosition = _platformBaseLocal;
        }

        IEnumerator TailSpin3D()
        {
            yield return MoveHover(hoverMeleeY);
            const float tele = 0.7f;
            rig.LockFacing(true);
            StartCoroutine(ShowDisc(tailReach, tele, new Color(0.75f, 0.25f, 1f, 0.22f)));
            yield return rig.Windup(RigAttack.Tail, tele);
            HideDisc();

            AudioDirector.Instance?.PlayTail();
            rig.SetTrails(false, true);
            bool done = false;
            bool hit = false;
            StartCoroutine(Wrap(rig.Strike(RigAttack.Tail, 0.7f), () => done = true));
            while (!done)
            {
                if (!hit && player != null)
                {
                    Vector3 p = player.transform.position;
                    Vector3 flat = new Vector3(p.x, 0f, p.z);
                    float rp = flat.magnitude;
                    if (rp > 2.4f && rp < tailReach && HeightAboveGround(p) < 1.15f)
                    {
                        if (Vector3.Angle(rig.TailDirection, flat) < 26f)
                        {
                            hit = true;
                            PlayBurst(_tailSparks, p + Vector3.up);
                            ApplyHit(1f);
                        }
                    }
                }
                yield return null;
            }
            rig.SetTrails(false, false);
            yield return rig.Recover(0.45f);
        }

        IEnumerator Laser3D()
        {
            // Rise above / outside the pit so the throat laser reads from overhead.
            yield return MoveHover(hoverLaserY, 0.7f);
            const float wind = 1.05f;
            rig.LockFacing(false);
            if (_laserTelegraph != null) _laserTelegraph.gameObject.SetActive(true);

            bool done = false;
            StartCoroutine(Wrap(rig.Windup(RigAttack.Laser, wind), () => done = true));
            float t = 0f;
            Vector3 lockAim = PlayerAimPoint();
            while (!done)
            {
                t += Time.deltaTime;
                if (t < wind - 0.35f) lockAim = PlayerAimPoint();
                else rig.LockFacing(true);
                AimLine(_laserTelegraph, rig.MouthPoint.position, lockAim);
                yield return null;
            }

            if (_laserTelegraph != null) _laserTelegraph.gameObject.SetActive(false);
            yield return rig.Strike(RigAttack.Laser, 0.14f);

            AudioDirector.Instance?.PlayLaser();
            Vector3 dir0 = (lockAim - rig.MouthPoint.position).normalized;
            if (_laserLine != null) _laserLine.gameObject.SetActive(true);
            if (_laserGlow != null) _laserGlow.gameObject.SetActive(true);

            const float beam = 0.9f;
            const float sweep = 15f;
            bool hit = false;
            float spark = 0f;
            t = 0f;
            while (t < beam)
            {
                t += Time.deltaTime;
                float u = t / beam;
                Vector3 dir = Quaternion.AngleAxis(Mathf.Lerp(-sweep, sweep, u), Vector3.up) * dir0;
                Vector3 o = rig.MouthPoint.position;
                float len = BeamLength(o, dir);
                Vector3 end = o + dir * len;
                AimLine(_laserLine, o, end);
                AimLine(_laserGlow, o, end);

                if (!hit && player != null)
                {
                    Vector3 pc = player.transform.position + Vector3.up * 0.9f;
                    if (DistanceToSegment(pc, o, end) < 0.95f)
                    {
                        hit = true;
                        ApplyHit(1.5f);
                    }
                }

                spark -= Time.deltaTime;
                if (spark <= 0f)
                {
                    spark = 0.12f;
                    PlayBurst(_clawSparks, end);
                }
                yield return null;
            }

            if (_laserLine != null) _laserLine.gameObject.SetActive(false);
            if (_laserGlow != null) _laserGlow.gameObject.SetActive(false);
            yield return rig.Recover(0.45f);
        }

        static float BeamLength(Vector3 origin, Vector3 dir)
        {
            if (dir.y < -0.02f) return Mathf.Clamp(origin.y / -dir.y, 1f, 30f);
            return 30f;
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 0.0001f) return Vector3.Distance(p, a);
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2);
            return Vector3.Distance(p, a + ab * t);
        }

        IEnumerator Claw3D()
        {
            yield return MoveHover(hoverMeleeY);
            const float wind = 0.85f;
            rig.LockFacing(false);
            _clawWedge.SetActive(true);
            var wedgeMr = _clawWedge.GetComponent<MeshRenderer>();

            bool done = false;
            StartCoroutine(Wrap(rig.Windup(RigAttack.Claw, wind), () => done = true));
            float t = 0f;
            while (!done)
            {
                t += Time.deltaTime;
                if (t > wind - 0.3f) rig.LockFacing(true);
                _clawWedge.transform.position = new Vector3(0f, 0.07f, 0f);
                _clawWedge.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(rig.Forward.x, rig.Forward.z) * Mathf.Rad2Deg, 0f);
                if (wedgeMr != null)
                {
                    float a = Mathf.Lerp(0.22f, 0.55f, t / wind) * (0.8f + 0.2f * Mathf.Sin(Time.time * 18f));
                    wedgeMr.material.color = new Color(1f, 0.5f, 0.15f, a);
                }
                yield return null;
            }

            AudioDirector.Instance?.PlayClaw();
            rig.SetTrails(true, false);
            yield return rig.Strike(RigAttack.Claw, 0.2f);

            if (clawVfx != null)
            {
                Vector3 mid = new Vector3(0f, platformTop + 2.4f, 0f) + rig.Forward * 4.2f;
                var cam = Camera.main;
                clawVfx.SetActive(true);
                clawVfx.transform.position = mid;
                if (cam != null)
                    clawVfx.transform.rotation = Quaternion.LookRotation(mid - cam.transform.position) * Quaternion.Euler(0f, 0f, -30f);
                clawVfx.transform.localScale = new Vector3(6f, 4.5f, 1f);
            }

            if (player != null)
            {
                Vector3 p = player.transform.position;
                Vector3 flat = new Vector3(p.x, 0f, p.z);
                float rp = flat.magnitude;
                if (rp > 1.6f && rp < clawReach && Vector3.Angle(rig.Forward, flat) < clawHalfAngle)
                {
                    PlayBurst(_clawSparks, p + Vector3.up);
                    ApplyHit(1f);
                }
            }

            yield return new WaitForSeconds(0.3f);
            if (clawVfx != null) clawVfx.SetActive(false);
            _clawWedge.SetActive(false);
            rig.SetTrails(false, false);
            yield return rig.Recover(0.45f);
        }
    }
}
