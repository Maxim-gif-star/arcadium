using System.Collections;
using UnityEngine;

namespace Arcadium
{
    /// <summary>
    /// First-person hands only (no full body): a procedural 3D paw on each side rendered by a dedicated
    /// overlay camera so walls and the boss never clip through it. Right paw does a claw scratch,
    /// left paw wears the bracelet and plays an activation sequence when the player dies.
    /// </summary>
    public class FpsHands : MonoBehaviour
    {
        public PlayerHealth health;
        public float deathActivationSeconds = 1.1f;

        static readonly Color Fur = new Color(0.36f, 0.22f, 0.12f);
        static readonly Color FurDark = new Color(0.20f, 0.12f, 0.07f);
        static readonly Color Paw = new Color(0.44f, 0.29f, 0.18f);
        static readonly Color Claw = new Color(0.96f, 0.93f, 0.82f);
        static readonly Color Strap = new Color(0.10f, 0.08f, 0.14f);
        static readonly Color BraceCyan = new Color(0.15f, 0.95f, 0.95f);

        struct Offset
        {
            public Vector3 pos;
            public Vector3 euler;
            public float curl;
            public float spread;
        }

        class HandRig
        {
            public Transform pivot;
            public Transform[] fingers;
            public Transform thumb;
            public Vector3 basePos;
            public Quaternion baseRot;
            public float restCurl = 22f;
            public float restSpread = 4f;
            public Offset off;
        }

        Camera _main;
        Camera _handsCam;
        Transform _root;
        HandRig _l, _r;
        int _layer;
        CharacterController _cc;

        Material _braceMat;
        Material _gemMat;
        Light _braceLight;
        Transform _gem;
        LineRenderer[] _rings;
        float[] _ringT;
        Transform[] _streaks;
        Material[] _streakMats;

        float _braceGlow;
        bool _dead;
        Coroutine _clawCo;
        Coroutine _braceCo;
        float _bob;

        void Awake()
        {
            _main = GetComponentInParent<Camera>();
            if (health == null) health = GetComponentInParent<PlayerHealth>();
            _cc = GetComponentInParent<CharacterController>();
            _layer = PickLayer();
            Build();
        }

        void OnEnable()
        {
            if (health != null)
            {
                health.Died += OnDied;
                health.HeartsChanged += OnHearts;
            }
            ResetPose();
        }

        void OnDisable()
        {
            if (health != null)
            {
                health.Died -= OnDied;
                health.HeartsChanged -= OnHearts;
            }
            ResetPose();
        }

        void OnDestroy()
        {
            if (_main != null) _main.cullingMask |= 1 << _layer;
        }

        static int PickLayer()
        {
            for (int i = 31; i >= 8; i--)
                if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) return i;
            return 31;
        }

        void ResetPose()
        {
            _dead = false;
            _braceGlow = 0f;
            if (_clawCo != null) StopCoroutine(_clawCo);
            if (_braceCo != null) StopCoroutine(_braceCo);
            _clawCo = null;
            _braceCo = null;
            if (_l != null) _l.off = default;
            if (_r != null) _r.off = default;
            if (_streaks != null) foreach (var s in _streaks) if (s != null) s.gameObject.SetActive(false);
            if (_rings != null) foreach (var s in _rings) if (s != null) s.enabled = false;
        }

        void OnDied() { PlayBraceletActivation(true, -1f); }

        void OnHearts(float hearts)
        {
            if (hearts > 0f) _dead = false;
        }

        // ---------------------------------------------------------------- build

        // A script reload while playing wipes the runtime-built rig references; rebuild instead of throwing.
        void Rebuild()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            _main = GetComponentInParent<Camera>();
            if (health == null) health = GetComponentInParent<PlayerHealth>();
            _cc = GetComponentInParent<CharacterController>();
            _layer = PickLayer();
            _braceMat = null;
            _gemMat = null;
            _braceLight = null;
            _gem = null;
            Build();
            if (health != null)
            {
                health.Died -= OnDied;
                health.HeartsChanged -= OnHearts;
                health.Died += OnDied;
                health.HeartsChanged += OnHearts;
            }
        }

        void Build()
        {
            var camGo = new GameObject("HandsCamera");
            camGo.transform.SetParent(transform, false);
            _handsCam = camGo.AddComponent<Camera>();
            _handsCam.clearFlags = CameraClearFlags.Depth;
            _handsCam.cullingMask = 1 << _layer;
            _handsCam.fieldOfView = 62f;
            _handsCam.nearClipPlane = 0.02f;
            _handsCam.farClipPlane = 6f;
            _handsCam.allowMSAA = true;
            _handsCam.depth = (_main != null ? _main.depth : 0f) + 5f;
            if (_main != null) _main.cullingMask &= ~(1 << _layer);

            _root = new GameObject("HandsRoot").transform;
            _root.SetParent(camGo.transform, false);

            var fill = new GameObject("HandsFill").AddComponent<Light>();
            fill.transform.SetParent(_root, false);
            fill.transform.localPosition = new Vector3(0f, 0.25f, -0.1f);
            fill.type = LightType.Point;
            fill.range = 2.5f;
            fill.intensity = 0.35f;
            fill.color = new Color(1f, 0.92f, 0.85f);
            fill.cullingMask = 1 << _layer;

            _r = BuildHand(false);
            _l = BuildHand(true);

            _rings = new LineRenderer[2];
            _ringT = new float[2] { -1f, -1f };
            for (int i = 0; i < 2; i++) _rings[i] = BuildRing("BraceletRing" + i);

            _streaks = new Transform[3];
            _streakMats = new Material[3];
            for (int i = 0; i < 3; i++)
            {
                _streakMats[i] = ArcFx.Translucent(new Color(0.85f, 1f, 1f, 1f));
                var go = Part(PrimitiveType.Cube, "ClawStreak" + i, _root, Vector3.zero, Vector3.zero, new Vector3(0.01f, 0.03f, 0.004f), _streakMats[i]);
                go.SetActive(false);
                _streaks[i] = go.transform;
            }
        }

        LineRenderer BuildRing(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.layer = _layer;
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = ArcFx.Translucent(Color.white);
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 40;
            lr.widthMultiplier = 0.012f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
        {
            var go = ArcFx.Prim(type, name, parent, pos, euler, scale, mat);
            go.layer = _layer;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return go;
        }

        HandRig BuildHand(bool left)
        {
            float s = left ? -1f : 1f;
            var rig = new HandRig();
            var pivot = new GameObject(left ? "LeftHand" : "RightHand").transform;
            pivot.SetParent(_root, false);
            rig.pivot = pivot;
            rig.basePos = new Vector3(s * 0.30f, -0.31f, 0.24f);
            rig.baseRot = Quaternion.Euler(-24f, -s * 13f, s * -6f);
            pivot.localPosition = rig.basePos;
            pivot.localRotation = rig.baseRot;

            var fur = ArcFx.Lit(Fur, 0.1f, 0f);
            var furDark = ArcFx.Lit(FurDark, 0.1f, 0f);
            var paw = ArcFx.Lit(Paw, 0.15f, 0f);
            var claw = ArcFx.Lit(Claw, 0.5f, 0f);
            var strap = ArcFx.Lit(Strap, 0.3f, 0.2f);

            Part(PrimitiveType.Capsule, "Forearm", pivot, new Vector3(0f, 0f, 0.14f), new Vector3(90f, 0f, 0f), new Vector3(0.105f, 0.16f, 0.105f), fur);
            Part(PrimitiveType.Cylinder, "Cuff", pivot, new Vector3(0f, 0f, 0.31f), new Vector3(90f, 0f, 0f), new Vector3(0.113f, 0.012f, 0.113f), strap);
            for (int i = 0; i < 6; i++)
            {
                float z = 0.03f + i * 0.045f;
                Part(PrimitiveType.Sphere, "Quill" + i, pivot, new Vector3(((i % 2) - 0.5f) * 0.03f, 0.05f, z),
                    new Vector3(-42f, 0f, 0f), new Vector3(0.013f, 0.06f, 0.013f), furDark);
            }

            Part(PrimitiveType.Sphere, "Palm", pivot, new Vector3(0f, -0.004f, 0.385f), Vector3.zero, new Vector3(0.14f, 0.085f, 0.15f), paw);

            rig.fingers = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var j = new GameObject("Finger" + i).transform;
                j.SetParent(pivot, false);
                j.localPosition = new Vector3(-0.045f + i * 0.03f, 0.002f, 0.445f);
                float len = (i == 0 || i == 3) ? 0.04f : 0.05f;
                Part(PrimitiveType.Capsule, "Digit", j, new Vector3(0f, 0f, len * 0.5f), new Vector3(90f, 0f, 0f),
                    new Vector3(0.038f, len * 0.5f, 0.038f), paw);
                Part(PrimitiveType.Sphere, "Claw", j, new Vector3(0f, -0.004f, len + 0.026f), new Vector3(28f, 0f, 0f),
                    new Vector3(0.018f, 0.018f, 0.07f), claw);
                rig.fingers[i] = j;
            }

            var th = new GameObject("Thumb").transform;
            th.SetParent(pivot, false);
            th.localPosition = new Vector3(-s * 0.055f, -0.008f, 0.375f);
            th.localRotation = Quaternion.Euler(8f, -s * 42f, 0f);
            Part(PrimitiveType.Capsule, "Digit", th, new Vector3(0f, 0f, 0.025f), new Vector3(90f, 0f, 0f), new Vector3(0.042f, 0.04f, 0.04f), paw);
            Part(PrimitiveType.Sphere, "Claw", th, new Vector3(0f, -0.004f, 0.066f), new Vector3(24f, 0f, 0f), new Vector3(0.017f, 0.017f, 0.06f), claw);
            rig.thumb = th;

            if (left) BuildBracelet(pivot);
            return rig;
        }

        void BuildBracelet(Transform pivot)
        {
            _braceMat = ArcFx.Glow(BraceCyan);
            _gemMat = ArcFx.Glow(Color.white);
            Part(PrimitiveType.Cylinder, "BraceletBand", pivot, new Vector3(0f, 0f, 0.255f), new Vector3(90f, 0f, 0f), new Vector3(0.12f, 0.014f, 0.12f), _braceMat);
            Part(PrimitiveType.Cylinder, "BraceletBand2", pivot, new Vector3(0f, 0f, 0.222f), new Vector3(90f, 0f, 0f), new Vector3(0.116f, 0.008f, 0.116f), _braceMat);
            Part(PrimitiveType.Cylinder, "BraceletPlate", pivot, new Vector3(0f, 0.052f, 0.255f), new Vector3(90f, 0f, 0f), new Vector3(0.07f, 0.01f, 0.05f), ArcFx.Lit(Strap, 0.6f, 0.4f));
            var gem = Part(PrimitiveType.Sphere, "BraceletGem", pivot, new Vector3(0f, 0.062f, 0.255f), Vector3.zero, new Vector3(0.036f, 0.026f, 0.036f), _gemMat);
            _gem = gem.transform;

            var lightGo = new GameObject("BraceletLight");
            lightGo.transform.SetParent(pivot, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.09f, 0.25f);
            _braceLight = lightGo.AddComponent<Light>();
            _braceLight.type = LightType.Point;
            _braceLight.color = BraceCyan;
            _braceLight.range = 3f;
            _braceLight.intensity = 0.4f;
        }

        // ---------------------------------------------------------------- API

        public void PlayBite() { PlayClaw(); }

        public void PlayClaw()
        {
            if (!isActiveAndEnabled || _dead || _braceCo != null) return;
            if (_r == null) Rebuild();
            if (_clawCo != null) StopCoroutine(_clawCo);
            _clawCo = StartCoroutine(ClawRoutine());
        }

        public void PlayBraceletActivation(bool hold = true, float seconds = -1f)
        {
            if (!isActiveAndEnabled) return;
            if (_l == null) Rebuild();
            if (_braceCo != null) StopCoroutine(_braceCo);
            _braceCo = StartCoroutine(ActivationRoutine(hold, seconds));
        }

        // ---------------------------------------------------------------- animation

        void LateUpdate()
        {
            if (_r == null || _l == null || _root == null) Rebuild();
            if (_root == null) return;
            float t = Time.time;
            float speed = _cc != null ? new Vector3(_cc.velocity.x, 0f, _cc.velocity.z).magnitude : 0f;
            float walk = Mathf.Clamp01(speed / 6f);
            _bob += Time.deltaTime * (2f + walk * 8f);

            Vector3 swayR = new Vector3(Mathf.Sin(t * 1.3f) * 0.004f, Mathf.Sin(t * 1.9f) * 0.005f, 0f)
                            + new Vector3(Mathf.Cos(_bob * 0.5f) * 0.012f, Mathf.Abs(Mathf.Sin(_bob)) * -0.014f, 0f) * walk;
            Vector3 swayL = new Vector3(Mathf.Sin(t * 1.1f + 1f) * 0.004f, Mathf.Sin(t * 1.7f + 2f) * 0.005f, 0f)
                            + new Vector3(Mathf.Cos(_bob * 0.5f + 1f) * 0.012f, Mathf.Abs(Mathf.Sin(_bob + 1f)) * -0.014f, 0f) * walk;

            Apply(_r, swayR);
            Apply(_l, swayL);
            UpdateBracelet(t);
            UpdateRings();
        }

        void Apply(HandRig h, Vector3 sway)
        {
            if (h == null) return;
            h.pivot.localPosition = h.basePos + sway + h.off.pos;
            h.pivot.localRotation = h.baseRot * Quaternion.Euler(h.off.euler);
            float curl = h.restCurl + h.off.curl;
            float spread = h.restSpread + h.off.spread;
            for (int i = 0; i < h.fingers.Length; i++)
            {
                float k = i - 1.5f;
                float c = curl + (i == 1 || i == 2 ? 4f : 0f);
                h.fingers[i].localRotation = Quaternion.Euler(c, k * spread, 0f);
            }
            h.thumb.localRotation = Quaternion.Euler(8f + h.off.curl * 0.35f, (h == _l ? 1f : -1f) * (42f - h.off.curl * 0.2f), 0f);
        }

        void UpdateBracelet(float t)
        {
            if (_braceMat == null) return;
            float idle = 0.55f + 0.12f * Mathf.Sin(t * 2.4f);
            float g = Mathf.Max(idle, _braceGlow);
            Color c = Color.Lerp(BraceCyan * (0.55f + 0.45f * g), Color.white, Mathf.Clamp01(_braceGlow * 0.8f));
            c.a = 1f;
            _braceMat.color = c;
            if (_gemMat != null) _gemMat.color = Color.Lerp(new Color(0.6f, 1f, 1f), Color.white, _braceGlow);
            if (_braceLight != null)
            {
                _braceLight.intensity = 0.12f + _braceGlow * 1.6f;
                _braceLight.range = 1.2f + _braceGlow * 2f;
            }
        }

        void UpdateRings()
        {
            if (_rings == null || _gem == null) return;
            Vector3 centre = _root.InverseTransformPoint(_gem.position);
            for (int i = 0; i < _rings.Length; i++)
            {
                var lr = _rings[i];
                if (_ringT[i] < 0f)
                {
                    if (lr.enabled) lr.enabled = false;
                    continue;
                }
                _ringT[i] += Time.deltaTime / 0.55f;
                float u = _ringT[i];
                if (u >= 1f)
                {
                    _ringT[i] = -1f;
                    lr.enabled = false;
                    continue;
                }
                lr.enabled = true;
                float r = Mathf.Lerp(0.03f, 0.3f, 1f - (1f - u) * (1f - u));
                for (int p = 0; p < lr.positionCount; p++)
                {
                    float a = p / (float)lr.positionCount * Mathf.PI * 2f;
                    lr.SetPosition(p, centre + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
                }
                Color col = Color.Lerp(Color.white, BraceCyan, u);
                col.a = 1f - u;
                lr.startColor = col;
                lr.endColor = col;
                lr.sharedMaterial.color = Color.white;
            }
        }

        void Flare()
        {
            for (int i = 0; i < _ringT.Length; i++)
            {
                if (_ringT[i] < 0f) { _ringT[i] = 0f; return; }
            }
            _ringT[0] = 0f;
        }

        static float Ease(float u) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u)); }

        IEnumerator ClawRoutine()
        {
            var h = _r;
            float wind = 0.13f, strike = 0.12f, recover = 0.26f;
            Vector3 windPos = new Vector3(0.04f, 0.13f, -0.02f);
            Vector3 windEul = new Vector3(-12f, 12f, 30f);
            Vector3 hitPos = new Vector3(-0.26f, -0.1f, 0.2f);
            Vector3 hitEul = new Vector3(12f, -36f, -34f);

            for (float t = 0f; t < wind; t += Time.deltaTime)
            {
                float k = Ease(t / wind);
                h.off.pos = Vector3.Lerp(Vector3.zero, windPos, k);
                h.off.euler = Vector3.Lerp(Vector3.zero, windEul, k);
                h.off.curl = Mathf.Lerp(0f, -16f, k);
                h.off.spread = Mathf.Lerp(0f, 12f, k);
                yield return null;
            }

            // Streak geometry in HandsRoot space: three parallel rakes, upper-right to lower-left.
            Vector3 a = new Vector3(0.2f, 0.17f, 0.6f);
            Vector3 b = new Vector3(-0.3f, -0.2f, 0.6f);
            Vector3 dir = (b - a).normalized;
            Vector3 perp = new Vector3(-dir.y, dir.x, 0f);

            for (float t = 0f; t < strike; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / strike);
                float k = 1f - (1f - u) * (1f - u);
                h.off.pos = Vector3.Lerp(windPos, hitPos, k);
                h.off.euler = Vector3.Lerp(windEul, hitEul, k);
                h.off.curl = Mathf.Lerp(-16f, 48f, k);
                h.off.spread = Mathf.Lerp(12f, 3f, k);
                DrawStreaks(a, b, perp, dir, k);
                yield return null;
            }
            h.off.pos = hitPos;
            h.off.euler = hitEul;
            h.off.curl = 48f;
            h.off.spread = 3f;
            DrawStreaks(a, b, perp, dir, 1f);
            yield return null;

            for (float t = 0f; t < recover; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / recover);
                float k = Ease(u);
                h.off.pos = Vector3.Lerp(hitPos, Vector3.zero, k);
                h.off.euler = Vector3.Lerp(hitEul, Vector3.zero, k);
                h.off.curl = Mathf.Lerp(48f, 0f, k);
                h.off.spread = Mathf.Lerp(3f, 0f, k);
                for (int i = 0; i < 3; i++) SetStreakAlpha(i, 1f - u * u);
                yield return null;
            }

            for (int i = 0; i < 3; i++) _streaks[i].gameObject.SetActive(false);
            h.off = default;
            _clawCo = null;
        }

        void DrawStreaks(Vector3 a, Vector3 b, Vector3 perp, Vector3 dir, float k)
        {
            Vector3 seg = Vector3.Lerp(a, b, k) - a;
            for (int i = 0; i < 3; i++)
            {
                var st = _streaks[i];
                st.gameObject.SetActive(true);
                Vector3 o = perp * ((i - 1) * 0.06f);
                st.localPosition = a + o + seg * 0.5f;
                st.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                st.localScale = new Vector3(Mathf.Max(0.01f, seg.magnitude), 0.011f, 0.004f);
                SetStreakAlpha(i, 1f);
            }
        }

        void SetStreakAlpha(int i, float a)
        {
            Color c = new Color(0.85f, 1f, 1f, Mathf.Clamp01(a) * 0.85f);
            _streakMats[i].color = c;
        }

        IEnumerator ActivationRoutine(bool hold, float seconds)
        {
            _dead = hold;
            if (_clawCo != null)
            {
                StopCoroutine(_clawCo);
                _clawCo = null;
                _r.off = default;
                foreach (var s in _streaks) s.gameObject.SetActive(false);
            }

            Vector3 liftPos = new Vector3(0.22f, 0.12f, 0.1f);
            Vector3 liftEul = new Vector3(-40f, 6f, 14f);
            float dur = Mathf.Max(0.4f, seconds > 0f ? seconds : deathActivationSeconds);
            bool f1 = false, f2 = false;

            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = t / dur;
                float lift = Ease(u / 0.38f);
                _l.off.pos = Vector3.Lerp(Vector3.zero, liftPos, lift);
                _l.off.euler = Vector3.Lerp(Vector3.zero, liftEul, lift);
                _l.off.curl = Mathf.Lerp(0f, 62f, lift);
                _l.off.spread = Mathf.Lerp(0f, -3f, lift);

                _r.off.pos = Vector3.Lerp(Vector3.zero, new Vector3(0.05f, -0.16f, -0.04f), lift);
                _r.off.euler = Vector3.Lerp(Vector3.zero, new Vector3(18f, 0f, 0f), lift);
                _r.off.curl = Mathf.Lerp(0f, 20f, lift);

                _braceGlow = Ease((u - 0.25f) / 0.55f);
                if (!f1 && u > 0.45f) { f1 = true; Flare(); }
                if (!f2 && u > 0.72f) { f2 = true; Flare(); }
                if (u > 0.5f)
                {
                    float shake = (1f - u) * 0.006f;
                    _l.off.pos += new Vector3(Random.Range(-shake, shake), Random.Range(-shake, shake), 0f);
                }
                yield return null;
            }

            while (hold && _dead)
            {
                _braceGlow = 0.85f + 0.15f * Mathf.Sin(Time.time * 9f);
                yield return null;
            }

            Vector3 lp = _l.off.pos, le = _l.off.euler, rp = _r.off.pos, re = _r.off.euler;
            float lc = _l.off.curl, rc = _r.off.curl, g0 = _braceGlow;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                float k = Ease(t / 0.35f);
                _l.off.pos = Vector3.Lerp(lp, Vector3.zero, k);
                _l.off.euler = Vector3.Lerp(le, Vector3.zero, k);
                _l.off.curl = Mathf.Lerp(lc, 0f, k);
                _r.off.pos = Vector3.Lerp(rp, Vector3.zero, k);
                _r.off.euler = Vector3.Lerp(re, Vector3.zero, k);
                _r.off.curl = Mathf.Lerp(rc, 0f, k);
                _braceGlow = Mathf.Lerp(g0, 0f, k);
                yield return null;
            }
            _l.off = default;
            _r.off = default;
            _braceGlow = 0f;
            _braceCo = null;
        }
    }
}
