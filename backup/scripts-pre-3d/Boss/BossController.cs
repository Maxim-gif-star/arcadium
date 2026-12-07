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
            CacheBases();
            EnsureVisuals();
            HideCombatFx();
            if (poisonRainFx != null) poisonRainFx.SetActive(false);
            if (finalePoster != null) finalePoster.SetActive(false);
            if (finaleLine != null) finaleLine.gameObject.SetActive(false);
            hp = maxHp;
        }

        void Update()
        {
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
            var shader = Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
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
            var shader = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            lr.material = new Material(shader) { color = color };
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
        }

        public void BeginFight()
        {
            if (_fighting || _dead) return;
            _fighting = true;
            wave = 1;
            AudioDirector.Instance?.PlayWaveMusic(1);
            _ai = StartCoroutine(FightLoop());
        }

        public void ReceiveBite(float damage, string partId)
        {
            if (_dead || !_fighting) return;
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

        IEnumerator FinaleRoutine()
        {
            AudioDirector.Instance?.StartFinaleAudio();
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
                finaleLine.text = "Прости, нас заставили";
                finaleLine.gameObject.SetActive(true);
            }
            if (poisonRainFx != null) poisonRainFx.SetActive(true);
            if (finalePoster != null) finalePoster.SetActive(true);

            var motor = player != null ? player.GetComponent<PlayerMotor>() : null;
            motor?.SetControl(true);
            yield return new WaitForSeconds(6f);
            if (finaleLine != null) finaleLine.gameObject.SetActive(false);
        }
    }
}
