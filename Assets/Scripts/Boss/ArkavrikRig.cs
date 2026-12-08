using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arcadium
{
    public enum RigAttack
    {
        Slam,
        Tail,
        Laser,
        Claw,
        BiteLunge,
        ChargeStomp,
        RoarSwing
    }

    /// <summary>
    /// Arkavrik as a real 3D mesh: a procedural purple tyrannosaur built from primitives (no sprite alpha),
    /// with joint-driven idle, windup and strike animations for every attack, bite colliders on the limbs,
    /// and a death collapse. Built at runtime in Awake so the scene never depends on baked textures.
    /// </summary>
    public class ArkavrikRig : MonoBehaviour
    {
        public Transform lookTarget;
        public float turnSpeed = 80f;

        public Transform MouthPoint { get; private set; }
        public Transform ClawTipL { get; private set; }
        public Transform ClawTipR { get; private set; }
        public Transform TailTip { get; private set; }
        public Transform HeadJoint { get; private set; }
        public bool Busy { get; private set; }

        public Vector3 Forward
        {
            get
            {
                Vector3 f = transform.forward;
                f.y = 0f;
                return f.sqrMagnitude < 0.0001f ? Vector3.forward : f.normalized;
            }
        }

        public Vector3 TailDirection => -Forward;

        class Joint
        {
            public Transform t;
            public Vector3 basePos;
            public Quaternion baseRot;
        }

        class Pose
        {
            public Vector3 hipsPos, hips, neck, head, jaw, armL, armR, foreL, foreR;
            public Vector3 tail0, tail1, tail2, legL, legR;
            public float rootYaw;
            public float rootRoll;

            public Pose Clone() => (Pose)MemberwiseClone();

            public static Pose Lerp(Pose a, Pose b, float t)
            {
                return new Pose
                {
                    hipsPos = Vector3.Lerp(a.hipsPos, b.hipsPos, t),
                    hips = Vector3.Lerp(a.hips, b.hips, t),
                    neck = Vector3.Lerp(a.neck, b.neck, t),
                    head = Vector3.Lerp(a.head, b.head, t),
                    jaw = Vector3.Lerp(a.jaw, b.jaw, t),
                    armL = Vector3.Lerp(a.armL, b.armL, t),
                    armR = Vector3.Lerp(a.armR, b.armR, t),
                    foreL = Vector3.Lerp(a.foreL, b.foreL, t),
                    foreR = Vector3.Lerp(a.foreR, b.foreR, t),
                    tail0 = Vector3.Lerp(a.tail0, b.tail0, t),
                    tail1 = Vector3.Lerp(a.tail1, b.tail1, t),
                    tail2 = Vector3.Lerp(a.tail2, b.tail2, t),
                    legL = Vector3.Lerp(a.legL, b.legL, t),
                    legR = Vector3.Lerp(a.legR, b.legR, t),
                    rootYaw = Mathf.Lerp(a.rootYaw, b.rootYaw, t),
                    rootRoll = Mathf.Lerp(a.rootRoll, b.rootRoll, t)
                };
            }
        }

        Joint _hips, _neck, _head, _jaw, _armL, _armR, _foreL, _foreR, _tail0, _tail1, _tail2, _legL, _legR;
        Pose _cur = new Pose();
        float _faceYaw;
        bool _lockFacing;
        float _idleW = 1f;
        bool _dead;
        float _biteChomp;
        Renderer[] _lowerFangRenderers;
        bool _built;

        Material _skin;
        Color _skinColor = new Color(0.42f, 0.2f, 0.62f);
        Coroutine _flash;
        GameObject _mouthGlow;
        TrailRenderer _trailL, _trailR, _trailTail;
        ArkavrikTrexHost _trex;
        bool _useQuaternius;

        void Awake()
        {
            Build();
            StartCoroutine(FinishQuaterniusLoad());
        }

        IEnumerator FinishQuaterniusLoad()
        {
            // Instant silhouette so the open shell is NEVER empty while GLB loads.
            if (!HasVisibleBody())
            {
                bool wantQ = true;
                _built = false;
                BuildProcedural();
                _useQuaternius = wantQ;
            }

            if (_trex == null) yield break;
            yield return _trex.EnsureLoaded();
            if (_trex.Ready && _trex.HasVisibleMesh)
            {
                HideProceduralModel();
                _useQuaternius = true;
                MouthPoint = _trex.MouthPoint;
                HeadJoint = _trex.HeadBone;
                ClawTipL = _trex.ClawTipL;
                ClawTipR = _trex.ClawTipR;
                TailTip = _trex.TailTip;
                if (ClawTipL != null) _trailL = MakeTrail(ClawTipL, new Color(1f, 0.55f, 0.2f, 0.85f), 0.45f, 0.28f);
                if (ClawTipR != null) _trailR = MakeTrail(ClawTipR, new Color(1f, 0.55f, 0.2f, 0.85f), 0.45f, 0.28f);
                if (TailTip != null) _trailTail = MakeTrail(TailTip, new Color(0.85f, 0.3f, 1f, 0.8f), 0.9f, 0.45f);
                SeatInShell();
                EnsureContactHurt();
            }
            else
            {
                // Quaternius missing / empty instantiate - keep or rebuild procedural.
                _useQuaternius = false;
                if (!HasVisibleBody())
                {
                    _built = false;
                    BuildProcedural();
                }
                SeatInShell();
                EnsureContactHurt();
            }
        }

        bool HasVisibleBody()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled) continue;
                string n = r.gameObject.name;
                if (n.StartsWith("Shell") || n.StartsWith("BodyBlocker")) continue;
                if (n == "MouthGlow" || n.StartsWith("Neon")) continue;
                // Procedural Model / QuaterniusTrex meshes count.
                return true;
            }
            return transform.Find("Model") != null || transform.Find("QuaterniusTrex") != null;
        }

        void HideProceduralModel()
        {
            var model = transform.Find("Model");
            if (model != null) ArcFx.Kill(model.gameObject);
            _hips = _neck = _head = _jaw = null;
            _armL = _armR = _foreL = _foreR = null;
            _tail0 = _tail1 = _tail2 = _legL = _legR = null;
        }

        public void EnsureVisibleBoss()
        {
            if (!HasVisibleBody())
            {
                _useQuaternius = false;
                _built = false;
                BuildProcedural();
            }
            SeatInShell();
            EnsureContactHurt();
        }

        public void Build()
        {
            if (_built) return;
            _built = true;
            _faceYaw = transform.eulerAngles.y;

            _trex = GetComponent<ArkavrikTrexHost>();
            if (_trex == null) _trex = gameObject.AddComponent<ArkavrikTrexHost>();
            // Prefer Quaternius T-Rex mesh; procedural stays as fallback if load fails.
            _useQuaternius = true;
            ArcFx.SafeTag(gameObject, "Boss");
            ArcFx.SafeLayer(gameObject, "Boss");

            // Body blocker so the player cannot walk through the boss.
            var blocker = transform.Find("BodyBlocker");
            if (blocker == null)
            {
                var go = new GameObject("BodyBlocker");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 1.6f, 0.2f);
                var cap = go.AddComponent<CapsuleCollider>();
                cap.direction = 1;
                cap.radius = 1.1f;
                cap.height = 3.6f;
                ArcFx.SafeLayer(go, "Boss");
                var part = go.AddComponent<BiteablePart>();
                part.partId = "torso";
                part.damageMultiplier = 1.2f;
                blocker = go.transform;
            }

            EnsureContactHurt();

            // Mouth/claw/tail placeholders until Quaternius finishes loading.
            MouthPoint = transform;
            return;
        }

        void EnsureContactHurt()
        {
            // Trigger volume: body / shell touch deals 1.5 hearts (player i-frames gate spam).
            Transform hurt = transform.Find("ContactHurt");
            if (hurt == null)
            {
                var go = new GameObject("ContactHurt");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 1.4f, 0.15f);
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(3.2f, 3.8f, 3.6f);
                ArcFx.SafeLayer(go, "Boss");
                var c = go.AddComponent<ArkavrikContactHurt>();
                c.damage = 1.5f;
                hurt = go.transform;
            }
            else
            {
                var c = hurt.GetComponent<ArkavrikContactHurt>();
                if (c == null) c = hurt.gameObject.AddComponent<ArkavrikContactHurt>();
                c.damage = 1.5f;
            }

            // Also on platform shell if parented under flying cube.
            var plat = transform.parent;
            if (plat != null)
            {
                Transform shellHurt = plat.Find("ShellContactHurt");
                if (shellHurt == null)
                {
                    var go = new GameObject("ShellContactHurt");
                    go.transform.SetParent(plat, false);
                    go.transform.localPosition = new Vector3(0f, CubeHeight * 0.5f, 0f);
                    var box = go.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.size = new Vector3(CubeSize * 0.92f, CubeHeight * 0.95f, CubeSize * 0.92f);
                    ArcFx.SafeLayer(go, "Boss");
                    var c = go.AddComponent<ArkavrikContactHurt>();
                    c.damage = 1.5f;
                }
            }
        }

        void BuildProcedural()
        {
            if (transform.Find("Model") != null && _hips != null)
            {
                _built = true;
                return;
            }
            _built = true;
            _useQuaternius = false;
            _faceYaw = transform.eulerAngles.y;

            var model = new GameObject("Model").transform;
            model.SetParent(transform, false);

            _skin = ArcFx.Lit(_skinColor, 0.4f, 0.05f);
            var belly = ArcFx.Lit(new Color(0.66f, 0.5f, 0.74f), 0.3f, 0f);
            var ivory = FangMaterial();
            var tongue = ArcFx.Lit(new Color(0.85f, 0.25f, 0.4f), 0.2f, 0f);
            var eye = ArcFx.Glow(new Color(1f, 0.85f, 0.1f));
            var neon = ArcFx.Glow(new Color(0.2f, 0.95f, 1f));
            var mouthGlow = ArcFx.Glow(new Color(1f, 0.25f, 0.85f));
            var stripe = ArcFx.Lit(new Color(0.95f, 0.8f, 0.2f), 0.3f, 0f);

            var hips = Reg(MakeJoint("Hips", model, new Vector3(0f, 2.85f, -0.4f), Vector3.zero), out _hips);
            ArcFx.Prim(PrimitiveType.Sphere, "Torso", hips, new Vector3(0f, 0.15f, 0.5f), Vector3.zero, new Vector3(2.1f, 2.3f, 3.5f), _skin);
            ArcFx.Prim(PrimitiveType.Sphere, "Belly", hips, new Vector3(0f, -0.35f, 0.75f), Vector3.zero, new Vector3(1.7f, 1.7f, 2.8f), belly);
            ArcFx.Prim(PrimitiveType.Sphere, "Haunch", hips, new Vector3(0f, 0f, -0.9f), Vector3.zero, new Vector3(2.0f, 2.1f, 1.9f), _skin);
            for (int k = -1; k <= 1; k += 2)
                ArcFx.Prim(PrimitiveType.Cube, "FlankStripe", hips, new Vector3(k * 1.03f, 0.3f, 0.5f), new Vector3(0f, 0f, 0f), new Vector3(0.06f, 0.18f, 2.2f), stripe);

            for (int k = 0; k < 4; k++)
                Spike(hips, "Spike_H" + k, new Vector3(0f, 1.18f, -0.4f + k * 0.85f), 0.38f, neon);

            var chest = MakeJoint("Chest", hips, new Vector3(0f, 0.45f, 1.5f), Vector3.zero);

            var neck = Reg(MakeJoint("Neck", chest, new Vector3(0f, 0.2f, 0.3f), new Vector3(-52f, 0f, 0f)), out _neck);
            Limb(neck, "NeckMesh", 2.3f, 0.72f, _skin);
            for (int k = 0; k < 3; k++)
                Spike(neck, "Spike_N" + k, new Vector3(0f, 0.62f, 0.45f + k * 0.7f), 0.3f, neon);

            var head = Reg(MakeJoint("Head", neck, new Vector3(0f, 0f, 2.3f), new Vector3(47f, 0f, 0f)), out _head);
            HeadJoint = head;
            ArcFx.Prim(PrimitiveType.Sphere, "Skull", head, new Vector3(0f, 0.05f, 0.3f), Vector3.zero, new Vector3(1.55f, 1.35f, 1.7f), _skin);
            ArcFx.Prim(PrimitiveType.Cube, "Snout", head, new Vector3(0f, -0.15f, 1.35f), Vector3.zero, new Vector3(1.05f, 0.7f, 1.7f), _skin);
            ArcFx.Prim(PrimitiveType.Cube, "Nose", head, new Vector3(0f, 0.12f, 2.1f), Vector3.zero, new Vector3(0.7f, 0.3f, 0.5f), _skin);
            for (int k = -1; k <= 1; k += 2)
            {
                ArcFx.Prim(PrimitiveType.Sphere, "Eye", head, new Vector3(k * 0.62f, 0.38f, 0.8f), Vector3.zero, new Vector3(0.3f, 0.3f, 0.3f), eye);
                ArcFx.Prim(PrimitiveType.Cube, "Brow", head, new Vector3(k * 0.58f, 0.62f, 0.75f), new Vector3(0f, k * 12f, k * -14f), new Vector3(0.55f, 0.14f, 0.55f), _skin);
                // Upper fangs tucked into palate - tip stays inside the closed snout.
                for (int z = 0; z < 5; z++)
                {
                    float len = z == 0 ? 0.28f : 0.2f - z * 0.015f;
                    float thick = z == 0 ? 0.07f : 0.05f;
                    Fang(head, "ToothU", new Vector3(k * (0.28f + z * 0.02f), -0.18f, 0.7f + z * 0.26f),
                        new Vector3(8f + z * 3f, k * 4f, 0f), len, thick, ivory);
                }
            }

            var jaw = Reg(MakeJoint("Jaw", head, new Vector3(0f, -0.42f, 0.35f), Vector3.zero), out _jaw);
            ArcFx.Prim(PrimitiveType.Cube, "LowerJaw", jaw, new Vector3(0f, -0.12f, 0.95f), Vector3.zero, new Vector3(0.95f, 0.28f, 1.9f), _skin);
            ArcFx.Prim(PrimitiveType.Cube, "Tongue", jaw, new Vector3(0f, 0.04f, 0.9f), Vector3.zero, new Vector3(0.6f, 0.1f, 1.4f), tongue);
            // Lower fangs sit in the jaw trough; they only clear the chin when the jaw opens.
            for (int k = -1; k <= 1; k += 2)
                for (int z = 0; z < 4; z++)
                {
                    float len = z == 0 ? 0.22f : 0.16f - z * 0.015f;
                    Fang(jaw, "ToothL", new Vector3(k * (0.26f + z * 0.02f), 0.02f, 0.55f + z * 0.3f),
                        new Vector3(-95f - z * 2f, k * -6f, 0f), len, 0.045f, ivory);
                }
            CacheFangRenderers();

            _mouthGlow = ArcFx.Prim(PrimitiveType.Sphere, "MouthGlow", head, new Vector3(0f, -0.3f, 1.55f), Vector3.zero, new Vector3(0.7f, 0.5f, 0.7f), mouthGlow);
            _mouthGlow.SetActive(false);
            MouthPoint = MakeJoint("MouthPoint", head, new Vector3(0f, -0.35f, 2.35f), Vector3.zero);

            AddBite(head, "Bite_Head", new Vector3(0f, -0.1f, 1.0f), new Vector3(1.9f, 1.9f, 3.2f), "head", 1.5f);

            BuildArm(chest, -1, out _armL, out _foreL, ivory, out var clawL);
            BuildArm(chest, +1, out _armR, out _foreR, ivory, out var clawR);
            ClawTipL = clawL;
            ClawTipR = clawR;

            BuildLeg(hips, -1, out _legL, ivory);
            BuildLeg(hips, +1, out _legR, ivory);

            var tailRoot = MakeJoint("TailRoot", hips, new Vector3(0f, 0.1f, -1.6f), new Vector3(0f, 180f, 0f));
            var t0 = Reg(MakeJoint("Tail0", tailRoot, Vector3.zero, new Vector3(10f, 0f, 0f)), out _tail0);
            Limb(t0, "TailMesh0", 2.3f, 0.85f, _skin);
            Spike(t0, "Spike_T0", new Vector3(0f, 0.66f, 1.2f), 0.3f, neon);
            AddBite(t0, "Bite_Tail0", new Vector3(0f, 0f, 1.1f), new Vector3(1.7f, 1.7f, 2.5f), "tail", 0.9f);
            var t1 = Reg(MakeJoint("Tail1", t0, new Vector3(0f, 0f, 2.2f), new Vector3(12f, 0f, 0f)), out _tail1);
            Limb(t1, "TailMesh1", 2.3f, 0.58f, _skin);
            Spike(t1, "Spike_T1", new Vector3(0f, 0.46f, 1.2f), 0.26f, neon);
            AddBite(t1, "Bite_Tail1", new Vector3(0f, 0f, 1.1f), new Vector3(1.2f, 1.2f, 2.5f), "tail", 0.9f);
            var t2 = Reg(MakeJoint("Tail2", t1, new Vector3(0f, 0f, 2.2f), new Vector3(10f, 0f, 0f)), out _tail2);
            Limb(t2, "TailMesh2", 2.1f, 0.38f, _skin);
            AddBite(t2, "Bite_Tail2", new Vector3(0f, 0f, 1.0f), new Vector3(1.0f, 1.0f, 2.3f), "tail", 1f);
            var t3 = MakeJoint("Tail3", t2, new Vector3(0f, 0f, 2.0f), new Vector3(2f, 0f, 0f));
            Limb(t3, "TailMesh3", 1.5f, 0.22f, _skin);
            ArcFx.Prim(PrimitiveType.Sphere, "TailBulb", t3, new Vector3(0f, 0f, 1.5f), Vector3.zero, new Vector3(0.5f, 0.5f, 0.5f), neon);
            AddBite(t3, "Bite_TailTip", new Vector3(0f, 0f, 0.8f), new Vector3(0.9f, 0.9f, 1.8f), "tail-tip", 1.2f);
            TailTip = MakeJoint("TailTip", t3, new Vector3(0f, 0f, 1.5f), Vector3.zero);

            _trailL = MakeTrail(ClawTipL, new Color(1f, 0.55f, 0.2f, 0.85f), 0.45f, 0.28f);
            _trailR = MakeTrail(ClawTipR, new Color(1f, 0.55f, 0.2f, 0.85f), 0.45f, 0.28f);
            _trailTail = MakeTrail(TailTip, new Color(0.85f, 0.3f, 1f, 0.8f), 0.9f, 0.45f);

            // Solid centre mass: the player cannot walk through the boss, and bites on it count.
            var blocker = new GameObject("BodyBlocker");
            blocker.transform.SetParent(transform, false);
            blocker.transform.localPosition = new Vector3(0f, 3.0f, 0.2f);
            var cap = blocker.AddComponent<CapsuleCollider>();
            cap.direction = 1;
            cap.radius = 1.3f;
            cap.height = 5.2f;
            ArcFx.SafeLayer(blocker, "Boss");
            var part = blocker.AddComponent<BiteablePart>();
            part.partId = "torso";
            part.damageMultiplier = 1.2f;

            ArcFx.SafeTag(gameObject, "Boss");
            ArcFx.SafeLayer(gameObject, "Boss");
            ApplyPose(_cur, 1f);
            SeatInShell();
        }

        static Material FangMaterial()
        {
            // Bone ivory with a slight warm highlight - not grey cubes.
            return ArcFx.Lit(new Color(0.98f, 0.93f, 0.78f), 0.12f, 0.55f);
        }

        /// <summary>Pointed T-rex fang (capsule tapered by scale), tip toward bite.</summary>
        public static void Fang(Transform parent, string name, Vector3 localPos, Vector3 localEuler, float length, float thick, Material mat)
        {
            ArcFx.Prim(PrimitiveType.Capsule, name, parent, localPos, localEuler,
                new Vector3(thick, Mathf.Max(0.08f, length * 0.5f), thick * 0.65f), mat);
        }

        /// <summary>
        /// Place feet on shell floor; scale so only legs sit in the open box and torso clears the rim.
        /// </summary>
        public void SeatInShell()
        {
            Transform visual = transform.Find("QuaterniusTrex");
            if (visual == null) visual = transform.Find("Model");
            if (visual == null) return;

            // Reset to a known base so repeated calls stay idempotent.
            var host = GetComponent<ArkavrikTrexHost>();
            if (visual.name == "QuaterniusTrex" && host != null)
                visual.localScale = Vector3.one * host.modelScale;
            else
                visual.localScale = Vector3.one;
            visual.localPosition = Vector3.zero;

            if (!TryVisualBounds(visual, out Bounds b)) return;

            float feetLocal = transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z)).y;
            float topLocal = transform.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z)).y;
            float height = Mathf.Max(0.05f, topLocal - feetLocal);
            float scaleMul = Mathf.Clamp(SeatTargetHeight / height, 0.55f, 1.85f);
            visual.localScale *= scaleMul;

            if (!TryVisualBounds(visual, out b)) return;
            feetLocal = transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z)).y;
            // Feet on floor (local Y ~ 0; rig itself sits on CubeFloor of the shell).
            visual.localPosition = new Vector3(0f, -feetLocal + 0.02f, 0f);
        }

        static bool TryVisualBounds(Transform visual, out Bounds b)
        {
            b = new Bounds();
            var rends = visual.GetComponentsInChildren<Renderer>(true);
            bool any = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                string n = rends[i].name;
                if (n.StartsWith("Bite_") || n.StartsWith("Contact") || n == "MouthGlow") continue;
                if (n.StartsWith("Fang") || n.StartsWith("Neon") || n.StartsWith("Tooth")) continue;
                if (!any) { b = rends[i].bounds; any = true; }
                else b.Encapsulate(rends[i].bounds);
            }
            return any;
        }

        Transform Reg(Transform t, out Joint j)
        {
            j = new Joint { t = t, basePos = t.localPosition, baseRot = t.localRotation };
            return t;
        }

        Transform MakeJoint(string name, Transform parent, Vector3 pos, Vector3 euler)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            return go.transform;
        }

        static GameObject Limb(Transform parent, string name, float len, float radius, Material m)
        {
            return ArcFx.Prim(PrimitiveType.Capsule, name, parent, new Vector3(0f, 0f, len * 0.5f),
                new Vector3(90f, 0f, 0f), new Vector3(radius * 2f, len * 0.5f, radius * 2f), m);
        }

        static void Spike(Transform parent, string name, Vector3 pos, float size, Material m)
        {
            ArcFx.Prim(PrimitiveType.Cube, name, parent, pos, new Vector3(0f, 0f, 45f), new Vector3(size, size, size * 0.9f), m);
        }

        void AddBite(Transform parent, string name, Vector3 center, Vector3 size, string id, float mult)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            ArcFx.SafeTag(go, "Biteable");
            ArcFx.SafeLayer(go, "Biteable");
            var part = go.AddComponent<BiteablePart>();
            part.partId = id;
            part.damageMultiplier = mult;
        }

        void BuildArm(Transform chest, int side, out Joint armJ, out Joint foreJ, Material ivory, out Transform clawTip)
        {
            var arm = Reg(MakeJoint(side < 0 ? "ArmL" : "ArmR", chest, new Vector3(side * 0.95f, -0.45f, 0.9f), new Vector3(60f, 0f, 0f)), out armJ);
            Limb(arm, "UpperArm", 1.0f, 0.3f, _skin);
            var fore = Reg(MakeJoint("Fore", arm, new Vector3(0f, 0f, 1.0f), new Vector3(-30f, 0f, 0f)), out foreJ);
            Limb(fore, "Forearm", 0.9f, 0.24f, _skin);
            ArcFx.Prim(PrimitiveType.Sphere, "Hand", fore, new Vector3(0f, 0f, 0.95f), Vector3.zero, new Vector3(0.42f, 0.42f, 0.42f), _skin);
            for (int k = -1; k <= 1; k++)
                ArcFx.Prim(PrimitiveType.Capsule, "Claw", fore, new Vector3(k * 0.14f, -0.06f, 1.28f),
                    new Vector3(90f, 0f, k * 10f), new Vector3(0.09f, 0.2f, 0.09f), ivory);
            clawTip = MakeJoint("ClawTip", fore, new Vector3(0f, -0.05f, 1.5f), Vector3.zero);
            AddBite(arm, "Bite_Arm" + (side < 0 ? "L" : "R"), new Vector3(0f, 0f, 1.1f), new Vector3(0.9f, 0.9f, 2.4f), "arm", 1f);
        }

        void BuildLeg(Transform hips, int side, out Joint legJ, Material ivory)
        {
            var thigh = Reg(MakeJoint(side < 0 ? "ThighL" : "ThighR", hips, new Vector3(side * 1.05f, -0.5f, 0f), new Vector3(70f, 0f, 0f)), out legJ);
            Limb(thigh, "ThighMesh", 1.8f, 0.66f, _skin);
            AddBite(thigh, "Bite_Thigh" + (side < 0 ? "L" : "R"), new Vector3(0f, 0f, 0.9f), new Vector3(1.4f, 1.4f, 2.4f), "leg", 1f);
            var shin = MakeJoint("Shin", thigh, new Vector3(0f, 0f, 1.75f), new Vector3(40f, 0f, 0f));
            Limb(shin, "ShinMesh", 1.35f, 0.4f, _skin);
            AddBite(shin, "Bite_Shin" + (side < 0 ? "L" : "R"), new Vector3(0f, 0f, 0.65f), new Vector3(0.95f, 0.95f, 1.9f), "leg", 1f);
            var foot = MakeJoint("Foot", shin, new Vector3(0f, 0f, 1.3f), new Vector3(-110f, 0f, 0f));
            ArcFx.Prim(PrimitiveType.Cube, "FootMesh", foot, new Vector3(0f, -0.05f, 0.45f), Vector3.zero, new Vector3(0.95f, 0.28f, 1.1f), _skin);
            for (int k = -1; k <= 1; k++)
            {
                ArcFx.Prim(PrimitiveType.Cube, "Toe", foot, new Vector3(k * 0.3f, -0.05f, 1.1f), Vector3.zero, new Vector3(0.24f, 0.22f, 0.5f), _skin);
                ArcFx.Prim(PrimitiveType.Cube, "ToeClaw", foot, new Vector3(k * 0.3f, -0.05f, 1.42f), Vector3.zero, new Vector3(0.13f, 0.13f, 0.22f), ivory);
            }
        }

        TrailRenderer MakeTrail(Transform on, Color c, float width, float time)
        {
            var tr = on.gameObject.AddComponent<TrailRenderer>();
            tr.time = time;
            tr.startWidth = width;
            tr.endWidth = 0f;
            tr.minVertexDistance = 0.05f;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.sharedMaterial = ArcFx.Translucent(Color.white);
            tr.startColor = c;
            tr.endColor = new Color(c.r, c.g, c.b, 0f);
            tr.emitting = false;
            return tr;
        }

        // ----------------------------------------------------------------- platform (editor/scene build)

        /// <summary>
        /// Hollow open-top purple tech shell (floor + 4 walls, NO roof).
        /// Quaternius T-Rex stands inside: legs in the box, torso sticks out the open top.
        /// </summary>
        public const float CubeSize = 4.4f;       // outer XZ
        public const float CubeHeight = 2.05f;    // wall height covers ankles~knees
        public const float CubeWall = 0.22f;      // wall thickness
        public const float CubeFloor = 0.18f;     // floor thickness
        public const float CubeCenterY = CubeHeight * 0.5f;
        /// <summary>Open rim height (local Y). Torso clears this.</summary>
        public const float CubeTopY = CubeHeight;
        /// <summary>Target full dino height so legs sit in the shell and torso clears the rim.</summary>
        public const float SeatTargetHeight = 4.15f;

        public static void BuildPlatform(Transform parent)
        {
            // Clear previous solid pedestal / glass cage (keep the rig child).
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var ch = parent.GetChild(i);
                if (ch.name == "ArkavrikRig") continue;
                ArcFx.Kill(ch.gameObject);
            }

            // Opaque purple / tech neon (no glass, no roof).
            var bodyMat = ArcFx.Lit(new Color(0.38f, 0.16f, 0.58f), 0.45f, 0.35f);
            var panelMat = ArcFx.Lit(new Color(0.28f, 0.1f, 0.45f), 0.4f, 0.45f);
            var cyan = ArcFx.Glow(new Color(0.25f, 0.95f, 1f));
            var magenta = ArcFx.Glow(new Color(0.85f, 0.3f, 1f));

            float half = CubeSize * 0.5f;
            float inner = CubeSize - CubeWall * 2f;
            float wallCy = CubeFloor + (CubeHeight - CubeFloor) * 0.5f;
            float wallH = CubeHeight - CubeFloor;

            // Floor (collider) - dino stands on this.
            ArcFx.Prim(PrimitiveType.Cube, "ShellFloor", parent,
                new Vector3(0f, CubeFloor * 0.5f, 0f), Vector3.zero,
                new Vector3(CubeSize, CubeFloor, CubeSize), bodyMat, true, "Arena");

            // Four walls (colliders), open top - no roof plate.
            for (int i = 0; i < 4; i++)
            {
                float yaw = i * 90f;
                var wall = ArcFx.Prim(PrimitiveType.Cube, "ShellWall" + i, parent,
                    Vector3.zero, new Vector3(0f, yaw, 0f),
                    new Vector3(CubeSize, wallH, CubeWall), panelMat, true, "Arena");
                wall.transform.localPosition = Quaternion.Euler(0f, yaw, 0f) *
                    new Vector3(0f, wallCy, half - CubeWall * 0.5f);

                // Outer neon kick + top rim (visual).
                var kick = ArcFx.Prim(PrimitiveType.Cube, "ShellKick" + i, parent,
                    Vector3.zero, new Vector3(0f, yaw, 0f),
                    new Vector3(CubeSize * 0.98f, 0.1f, 0.07f), (i % 2 == 0) ? cyan : magenta);
                kick.transform.localPosition = Quaternion.Euler(0f, yaw, 0f) *
                    new Vector3(0f, 0.2f, half + 0.02f);

                var rim = ArcFx.Prim(PrimitiveType.Cube, "ShellRim" + i, parent,
                    Vector3.zero, new Vector3(0f, yaw, 0f),
                    new Vector3(CubeSize + 0.04f, 0.08f, 0.08f), (i % 2 == 0) ? cyan : magenta);
                rim.transform.localPosition = Quaternion.Euler(0f, yaw, 0f) *
                    new Vector3(0f, CubeTopY + 0.02f, half);
            }

            // Corner posts (opaque).
            for (int i = 0; i < 4; i++)
            {
                float sx = (i == 0 || i == 3) ? -half : half;
                float sz = (i < 2) ? -half : half;
                ArcFx.Prim(PrimitiveType.Cube, "ShellCorner" + i, parent,
                    new Vector3(sx, wallCy, sz), Vector3.zero,
                    new Vector3(0.3f, wallH + 0.06f, 0.3f), bodyMat, true, "Arena");
                ArcFx.Prim(PrimitiveType.Cube, "ShellCornerCap" + i, parent,
                    new Vector3(sx, CubeTopY + 0.05f, sz), Vector3.zero,
                    new Vector3(0.36f, 0.1f, 0.36f), (i % 2 == 0) ? cyan : magenta);
            }

            // Marker so EnsureFlyingCube knows this is the open shell (not a solid block).
            var marker = new GameObject("ShellOpenTop");
            marker.transform.SetParent(parent, false);

            var lightGo = new GameObject("ShellLight");
            lightGo.transform.SetParent(parent, false);
            lightGo.transform.localPosition = new Vector3(0f, CubeTopY + 0.5f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.7f, 0.4f, 1f);
            l.intensity = 1.8f;
            l.range = 10f;
            l.shadows = LightShadows.None;

            // Silence unused (inner clear space for the dino).
            _ = inner;
        }

        // ----------------------------------------------------------------- public animation API

        public void LockFacing(bool locked)
        {
            _lockFacing = locked;
        }

        public void SetMouthGlow(bool on)
        {
            if (_useQuaternius && _trex != null) { _trex.SetMouthGlow(on); return; }
            if (_mouthGlow != null) _mouthGlow.SetActive(on);
        }

        public void SetTrails(bool claws, bool tail)
        {
            if (_trailL != null) { _trailL.emitting = claws; if (!claws) _trailL.Clear(); }
            if (_trailR != null) { _trailR.emitting = claws; if (!claws) _trailR.Clear(); }
            if (_trailTail != null) { _trailTail.emitting = tail; if (!tail) _trailTail.Clear(); }
        }

        /// <summary>Back to the untouched idle pose (used when the whole fight is restarted).</summary>
        public void ResetState()
        {
            _blendId++;
            _dead = false;
            _lockFacing = false;
            Busy = false;
            _cur = new Pose();
            _idleW = 1f;
            SetMouthGlow(false);
            SetTrails(false, false);
            if (_flash != null) StopCoroutine(_flash);
            _flash = null;
            if (_skin != null) _skin.color = _skinColor;
            if (_useQuaternius && _trex != null && _trex.Ready) _trex.PlayIdle();
        }

        public void HitFlash()
        {
            if (_dead) return;
            if (_useQuaternius && _trex != null) { _trex.HitFlash(); return; }
            if (_skin == null) return;
            if (_flash != null) StopCoroutine(_flash);
            _flash = StartCoroutine(FlashRoutine());
        }

        IEnumerator FlashRoutine()
        {
            float t = 0f;
            while (t < 0.16f)
            {
                t += Time.deltaTime;
                _skin.color = Color.Lerp(new Color(1f, 0.55f, 0.6f), _skinColor, t / 0.16f);
                yield return null;
            }
            _skin.color = _skinColor;
        }

        void CacheFangRenderers()
        {
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string n = r.name;
                if (n.StartsWith("ToothL") || n.StartsWith("FangL") || n == "ToothL" || n.Contains("ToothL"))
                    list.Add(r);
            }
            _lowerFangRenderers = list.ToArray();
        }

        /// <summary>Animated jaw open/close for a realistic bite (hides lower fangs when nearly shut).</summary>
        public IEnumerator BiteChomp(float seconds)
        {
            float half = Mathf.Max(0.08f, seconds * 0.45f);
            float t = 0f;
            while (t < half)
            {
                t += Time.deltaTime;
                _biteChomp = Mathf.SmoothStep(0f, 1f, t / half);
                yield return null;
            }
            t = 0f;
            float close = Mathf.Max(0.08f, seconds - half);
            while (t < close)
            {
                t += Time.deltaTime;
                _biteChomp = Mathf.SmoothStep(1f, 0f, t / close);
                yield return null;
            }
            _biteChomp = 0f;
        }

        public IEnumerator Windup(RigAttack a, float seconds)
        {
            Busy = true;
            if (a == RigAttack.Laser || a == RigAttack.BiteLunge) SetMouthGlow(true);
            if (a == RigAttack.BiteLunge) StartCoroutine(BiteChomp(seconds + 0.2f));
            if (_useQuaternius && _trex != null && _trex.Ready)
            {
                if (a == RigAttack.Slam || a == RigAttack.Claw || a == RigAttack.Tail || a == RigAttack.Laser
                    || a == RigAttack.BiteLunge || a == RigAttack.ChargeStomp || a == RigAttack.RoarSwing)
                    _trex.PlayAttack();
                float t = 0f;
                while (t < seconds) { t += Time.deltaTime; yield return null; }
                yield break;
            }
            yield return BlendTo(PoseFor(a, false), seconds, false);
        }

        public IEnumerator Strike(RigAttack a, float seconds)
        {
            Busy = true;
            if (_useQuaternius && _trex != null && _trex.Ready)
            {
                _trex.PlayAttack();
                float t = 0f;
                while (t < seconds) { t += Time.deltaTime; yield return null; }
                yield break;
            }
            yield return BlendTo(PoseFor(a, true), seconds, a != RigAttack.Tail);
            if (a == RigAttack.Tail && _cur.rootYaw > 180f) _cur.rootYaw -= 360f;
        }

        public IEnumerator Recover(float seconds)
        {
            if (_useQuaternius && _trex != null && _trex.Ready)
            {
                float t = 0f;
                while (t < seconds) { t += Time.deltaTime; yield return null; }
                _trex.PlayIdle();
                SetMouthGlow(false);
                SetTrails(false, false);
                Busy = false;
                yield break;
            }
            yield return BlendTo(new Pose(), seconds, false);
            SetMouthGlow(false);
            SetTrails(false, false);
            Busy = false;
        }

        public IEnumerator DeathCollapse(float seconds)
        {
            _dead = true;
            _lockFacing = true;
            SetMouthGlow(false);
            SetTrails(false, false);
            Busy = true;
            if (_useQuaternius && _trex != null && _trex.Ready)
            {
                _trex.PlayDeath();
                float t = 0f;
                while (t < seconds) { t += Time.deltaTime; yield return null; }
                yield break;
            }
            var p = new Pose
            {
                hipsPos = new Vector3(0f, -0.9f, 0.2f),
                hips = new Vector3(18f, 0f, 0f),
                neck = new Vector3(34f, 0f, 0f),
                head = new Vector3(30f, 14f, 0f),
                jaw = new Vector3(30f, 0f, 0f),
                armL = new Vector3(20f, -40f, 0f),
                armR = new Vector3(20f, 40f, 0f),
                foreL = new Vector3(15f, 0f, 0f),
                foreR = new Vector3(15f, 0f, 0f),
                tail0 = new Vector3(-12f, 12f, 0f),
                tail1 = new Vector3(-10f, 18f, 0f),
                tail2 = new Vector3(-8f, 22f, 0f),
                legL = new Vector3(-22f, 0f, 0f),
                legR = new Vector3(-12f, 0f, 0f),
                rootYaw = _cur.rootYaw,
                rootRoll = 84f
            };
            yield return BlendTo(p, seconds, false);
        }

        public Transform BodyCenter =>
            _useQuaternius && _trex != null && _trex.HeadBone != null ? _trex.HeadBone
            : (_hips != null ? _hips.t : transform);

        // ----------------------------------------------------------------- internals

        IEnumerator BlendTo(Pose target, float seconds, bool fastOut)
        {
            _idleW = 0.2f;
            if (seconds <= 0.001f)
            {
                _cur = target.Clone();
                yield break;
            }
            int id = ++_blendId;
            Pose from = _cur.Clone();
            float t = 0f;
            while (t < seconds)
            {
                if (id != _blendId) yield break;
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / seconds);
                u = fastOut ? 1f - Mathf.Pow(1f - u, 3f) : u * u * (3f - 2f * u);
                _cur = Pose.Lerp(from, target, u);
                yield return null;
            }
            if (id == _blendId) _cur = target.Clone();
        }

        int _blendId;

        static Pose PoseFor(RigAttack a, bool strike)
        {
            switch (a)
            {
                case RigAttack.Slam:
                    if (!strike)
                        return new Pose
                        {
                            hipsPos = new Vector3(0f, 0.85f, -0.25f), hips = new Vector3(-24f, 0f, 0f),
                            neck = new Vector3(-14f, 0f, 0f), head = new Vector3(-16f, 0f, 0f), jaw = new Vector3(32f, 0f, 0f),
                            armL = new Vector3(-85f, -28f, 0f), armR = new Vector3(-85f, 28f, 0f),
                            foreL = new Vector3(10f, 0f, 0f), foreR = new Vector3(10f, 0f, 0f),
                            tail0 = new Vector3(-10f, 0f, 0f), tail1 = new Vector3(-8f, 0f, 0f), tail2 = new Vector3(-6f, 0f, 0f),
                            legL = new Vector3(-6f, 0f, 0f), legR = new Vector3(-6f, 0f, 0f)
                        };
                    return new Pose
                    {
                        hipsPos = new Vector3(0f, -0.6f, 0.5f), hips = new Vector3(24f, 0f, 0f),
                        neck = new Vector3(20f, 0f, 0f), head = new Vector3(14f, 0f, 0f), jaw = new Vector3(6f, 0f, 0f),
                        armL = new Vector3(40f, 10f, 0f), armR = new Vector3(40f, -10f, 0f),
                        foreL = new Vector3(20f, 0f, 0f), foreR = new Vector3(20f, 0f, 0f),
                        tail0 = new Vector3(10f, 0f, 0f), tail1 = new Vector3(8f, 0f, 0f), tail2 = new Vector3(6f, 0f, 0f),
                        legL = new Vector3(16f, 0f, 0f), legR = new Vector3(16f, 0f, 0f)
                    };

                case RigAttack.Tail:
                    if (!strike)
                        return new Pose
                        {
                            rootYaw = -60f, hipsPos = new Vector3(0f, -0.3f, -0.1f), hips = new Vector3(10f, 0f, 0f),
                            neck = new Vector3(6f, 0f, 0f), head = new Vector3(-6f, 0f, 0f), jaw = new Vector3(8f, 0f, 0f),
                            armL = new Vector3(-30f, -10f, 0f), armR = new Vector3(-30f, 10f, 0f),
                            tail0 = new Vector3(-8f, -28f, 0f), tail1 = new Vector3(-6f, -34f, 0f), tail2 = new Vector3(-4f, -38f, 0f),
                            legL = new Vector3(12f, 0f, 0f), legR = new Vector3(12f, 0f, 0f)
                        };
                    return new Pose
                    {
                        rootYaw = 300f, hipsPos = new Vector3(0f, -0.35f, 0f), hips = new Vector3(14f, 0f, 0f),
                        neck = new Vector3(10f, 0f, 0f), head = new Vector3(0f, 0f, 0f), jaw = new Vector3(12f, 0f, 0f),
                        armL = new Vector3(-20f, -10f, 0f), armR = new Vector3(-20f, 10f, 0f),
                        tail0 = new Vector3(14f, -6f, 0f), tail1 = new Vector3(10f, -10f, 0f), tail2 = new Vector3(8f, -12f, 0f),
                        legL = new Vector3(12f, 0f, 0f), legR = new Vector3(12f, 0f, 0f)
                    };

                case RigAttack.Laser:
                    if (!strike)
                        return new Pose
                        {
                            hipsPos = new Vector3(0f, 0.5f, -0.3f), hips = new Vector3(-14f, 0f, 0f),
                            neck = new Vector3(-26f, 0f, 0f), head = new Vector3(-24f, 0f, 0f), jaw = new Vector3(40f, 0f, 0f),
                            armL = new Vector3(-40f, -12f, 0f), armR = new Vector3(-40f, 12f, 0f),
                            tail0 = new Vector3(-6f, 0f, 0f),
                            legL = new Vector3(-3f, 0f, 0f), legR = new Vector3(-3f, 0f, 0f)
                        };
                    return new Pose
                    {
                        hipsPos = new Vector3(0f, 0.25f, 0.35f), hips = new Vector3(-4f, 0f, 0f),
                        neck = new Vector3(-6f, 0f, 0f), head = new Vector3(10f, 0f, 0f), jaw = new Vector3(36f, 0f, 0f),
                        armL = new Vector3(-20f, -8f, 0f), armR = new Vector3(-20f, 8f, 0f),
                        legL = new Vector3(6f, 0f, 0f), legR = new Vector3(6f, 0f, 0f)
                    };

                case RigAttack.BiteLunge:
                    if (!strike)
                        return new Pose
                        {
                            hipsPos = new Vector3(0f, 0.35f, -0.55f), hips = new Vector3(-18f, 0f, 0f),
                            neck = new Vector3(-28f, 0f, 0f), head = new Vector3(-20f, 0f, 0f), jaw = new Vector3(48f, 0f, 0f),
                            armL = new Vector3(-50f, -20f, 0f), armR = new Vector3(-50f, 20f, 0f),
                            tail0 = new Vector3(-14f, 0f, 0f), tail1 = new Vector3(-10f, 0f, 0f),
                            legL = new Vector3(-8f, 0f, 0f), legR = new Vector3(-8f, 0f, 0f)
                        };
                    return new Pose
                    {
                        hipsPos = new Vector3(0f, -0.15f, 1.15f), hips = new Vector3(22f, 0f, 0f),
                        neck = new Vector3(26f, 0f, 0f), head = new Vector3(18f, 0f, 0f), jaw = new Vector3(4f, 0f, 0f),
                        armL = new Vector3(10f, -10f, 0f), armR = new Vector3(10f, 10f, 0f),
                        tail0 = new Vector3(12f, 0f, 0f),
                        legL = new Vector3(18f, 0f, 0f), legR = new Vector3(18f, 0f, 0f)
                    };

                case RigAttack.ChargeStomp:
                    if (!strike)
                        return new Pose
                        {
                            hipsPos = new Vector3(0f, 0.55f, -0.4f), hips = new Vector3(-20f, 0f, 0f),
                            neck = new Vector3(-12f, 0f, 0f), head = new Vector3(-10f, 0f, 0f), jaw = new Vector3(18f, 0f, 0f),
                            armL = new Vector3(-30f, -15f, 0f), armR = new Vector3(-30f, 15f, 0f),
                            legL = new Vector3(-25f, 0f, 0f), legR = new Vector3(8f, 0f, 0f),
                            tail0 = new Vector3(-8f, 0f, 0f)
                        };
                    return new Pose
                    {
                        hipsPos = new Vector3(0f, -0.75f, 0.65f), hips = new Vector3(28f, 0f, 0f),
                        neck = new Vector3(16f, 0f, 0f), head = new Vector3(10f, 0f, 0f), jaw = new Vector3(10f, 0f, 0f),
                        armL = new Vector3(25f, 0f, 0f), armR = new Vector3(25f, 0f, 0f),
                        legL = new Vector3(30f, 0f, 0f), legR = new Vector3(30f, 0f, 0f),
                        tail0 = new Vector3(10f, 0f, 0f)
                    };

                case RigAttack.RoarSwing:
                    if (!strike)
                        return new Pose
                        {
                            hipsPos = new Vector3(0f, 0.4f, -0.2f), hips = new Vector3(-10f, 0f, 0f),
                            neck = new Vector3(-30f, -25f, 0f), head = new Vector3(-18f, -20f, 0f), jaw = new Vector3(55f, 0f, 0f),
                            armL = new Vector3(-35f, -20f, 0f), armR = new Vector3(-35f, 20f, 0f),
                            tail0 = new Vector3(-6f, 15f, 0f)
                        };
                    return new Pose
                    {
                        hipsPos = new Vector3(0f, 0.1f, 0.3f), hips = new Vector3(8f, 0f, 0f),
                        neck = new Vector3(10f, 55f, 0f), head = new Vector3(8f, 40f, 0f), jaw = new Vector3(40f, 0f, 0f),
                        armL = new Vector3(-20f, -30f, 0f), armR = new Vector3(-20f, 30f, 0f),
                        rootYaw = 35f,
                        tail0 = new Vector3(6f, -20f, 0f)
                    };

                default:
                    if (!strike)
                        return new Pose
                        {
                            hipsPos = new Vector3(0f, 0.1f, -0.45f), hips = new Vector3(-8f, 0f, 0f),
                            neck = new Vector3(-8f, 0f, 0f), head = new Vector3(-8f, 0f, 0f), jaw = new Vector3(20f, 0f, 0f),
                            armL = new Vector3(-125f, -42f, 0f), armR = new Vector3(-125f, 42f, 0f),
                            foreL = new Vector3(-15f, 0f, 0f), foreR = new Vector3(-15f, 0f, 0f),
                            tail0 = new Vector3(-4f, 0f, 0f),
                            legL = new Vector3(4f, 0f, 0f), legR = new Vector3(4f, 0f, 0f)
                        };
                    return new Pose
                    {
                        hipsPos = new Vector3(0f, -0.25f, 0.7f), hips = new Vector3(20f, 0f, 0f),
                        neck = new Vector3(14f, 0f, 0f), head = new Vector3(8f, 0f, 0f), jaw = new Vector3(8f, 0f, 0f),
                        armL = new Vector3(-40f, 58f, 0f), armR = new Vector3(-40f, -58f, 0f),
                        foreL = new Vector3(25f, 0f, 0f), foreR = new Vector3(25f, 0f, 0f),
                        tail0 = new Vector3(6f, 0f, 0f), tail1 = new Vector3(4f, 0f, 0f), tail2 = new Vector3(2f, 0f, 0f),
                        legL = new Vector3(14f, 0f, 0f), legR = new Vector3(14f, 0f, 0f)
                    };
            }
        }

        void Update()
        {
            if (!Busy && !_dead)
                _idleW = Mathf.MoveTowards(_idleW, 1f, Time.deltaTime * 2.5f);
        }

        void LateUpdate()
        {
            if (!_lockFacing && !_dead && lookTarget != null)
            {
                Vector3 d = lookTarget.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f)
                {
                    float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    _faceYaw = Mathf.MoveTowardsAngle(_faceYaw, want, turnSpeed * Time.deltaTime);
                }
            }
            if (_useQuaternius)
            {
                transform.localRotation = Quaternion.Euler(0f, _faceYaw + _cur.rootYaw, _cur.rootRoll);
                return;
            }
            ApplyPose(_cur, _dead ? 0f : _idleW);
        }

        void ApplyPose(Pose p, float idle)
        {
            if (_hips == null) return;
            float tm = Time.time;
            float breath = Mathf.Sin(tm * 1.7f);
            float sway = Mathf.Sin(tm * 0.8f);

            transform.localRotation = Quaternion.Euler(0f, _faceYaw + p.rootYaw, p.rootRoll);

            Set(_hips, p.hipsPos + new Vector3(0f, breath * 0.07f * idle, 0f),
                p.hips + new Vector3(breath * 1.2f * idle, 0f, 0f));
            Set(_neck, Vector3.zero, p.neck + new Vector3(breath * 2.5f * idle, sway * 7f * idle, 0f));
            Set(_head, Vector3.zero, p.head + new Vector3(-breath * 2f * idle, sway * 4f * idle, 0f));
            float jawOpen = p.jaw.x + Mathf.Max(0f, breath) * 5f * idle + _biteChomp * 42f;
            Set(_jaw, Vector3.zero, new Vector3(jawOpen, p.jaw.y, p.jaw.z));
            // Lower fangs only visible once the jaw actually opens (no poking through closed chin).
            if (_lowerFangRenderers != null)
            {
                bool show = jawOpen > 14f || _biteChomp > 0.2f;
                for (int i = 0; i < _lowerFangRenderers.Length; i++)
                    if (_lowerFangRenderers[i] != null) _lowerFangRenderers[i].enabled = show;
            }
            Set(_armL, Vector3.zero, p.armL + new Vector3(breath * 4f * idle, 0f, 0f));
            Set(_armR, Vector3.zero, p.armR + new Vector3(-breath * 4f * idle, 0f, 0f));
            Set(_foreL, Vector3.zero, p.foreL);
            Set(_foreR, Vector3.zero, p.foreR);
            Set(_tail0, Vector3.zero, p.tail0 + new Vector3(0f, sway * 9f * idle, 0f));
            Set(_tail1, Vector3.zero, p.tail1 + new Vector3(0f, sway * 12f * idle, 0f));
            Set(_tail2, Vector3.zero, p.tail2 + new Vector3(0f, sway * 15f * idle, 0f));
            Set(_legL, Vector3.zero, p.legL);
            Set(_legR, Vector3.zero, p.legR);
        }

        static void Set(Joint j, Vector3 posOffset, Vector3 eulerOffset)
        {
            if (j == null || j.t == null) return;
            j.t.localPosition = j.basePos + posOffset;
            j.t.localRotation = Quaternion.Euler(eulerOffset) * j.baseRot;
        }
    }
}
