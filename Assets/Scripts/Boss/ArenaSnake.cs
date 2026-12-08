using UnityEngine;
using UnityEngine.UI;

namespace Arcadium
{
    /// <summary>
    /// Phase-3 arena snake: procedural 3D body + fangs, chases the player on the floor.
    /// Killable via paw bites; small world HP bar above the head. Stamp: combat-snake-reflect-crush-v24
    /// </summary>
    public class ArenaSnake : MonoBehaviour
    {
        public Transform target;
        public float speed = 5.2f;
        public float turnSpeed = 220f;
        public float damage = 0.5f;
        public float biteCooldown = 1.15f;
        public float hopAmp = 0.08f;
        public float maxHp = 3f;
        public float hp = 3f;

        float _biteReadyAt;
        float _phase;
        Transform _head;
        Transform _hpRoot;
        RectTransform _hpFill;
        bool _dead;

        public bool IsDead => _dead;

        public static ArenaSnake Spawn(Transform parent, Vector3 worldPos, Transform chaseTarget)
        {
            var go = new GameObject("ArenaSnake");
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            var snake = go.AddComponent<ArenaSnake>();
            snake.target = chaseTarget;
            snake.hp = snake.maxHp;
            snake.BuildVisual();
            return snake;
        }

        void BuildVisual()
        {
            var skin = ArcFx.Lit(new Color(0.22f, 0.55f, 0.28f), 0.35f, 0.05f);
            var belly = ArcFx.Lit(new Color(0.45f, 0.7f, 0.35f), 0.3f, 0f);
            var fang = ArcFx.Lit(new Color(0.98f, 0.93f, 0.78f), 0.55f, 0.1f);
            var eye = ArcFx.Glow(new Color(1f, 0.85f, 0.15f));

            _head = new GameObject("Head").transform;
            _head.SetParent(transform, false);
            _head.localPosition = new Vector3(0f, 0.22f, 0.55f);

            ArcFx.Prim(PrimitiveType.Sphere, "Skull", _head, Vector3.zero, Vector3.zero,
                new Vector3(0.38f, 0.32f, 0.5f), skin);
            ArcFx.Prim(PrimitiveType.Sphere, "EyeL", _head, new Vector3(-0.14f, 0.08f, 0.12f), Vector3.zero,
                new Vector3(0.1f, 0.1f, 0.1f), eye);
            ArcFx.Prim(PrimitiveType.Sphere, "EyeR", _head, new Vector3(0.14f, 0.08f, 0.12f), Vector3.zero,
                new Vector3(0.1f, 0.1f, 0.1f), eye);

            ArkavrikRig.Fang(_head, "FangL", new Vector3(-0.08f, -0.06f, 0.22f), new Vector3(25f, 0f, 12f), 0.16f, 0.035f, fang);
            ArkavrikRig.Fang(_head, "FangR", new Vector3(0.08f, -0.06f, 0.22f), new Vector3(25f, 0f, -12f), 0.16f, 0.035f, fang);

            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f;
                float r = Mathf.Lerp(0.28f, 0.1f, t);
                ArcFx.Prim(PrimitiveType.Sphere, "Seg" + i, transform,
                    new Vector3(0f, 0.16f, -0.05f - i * 0.32f), Vector3.zero,
                    new Vector3(r * 2f, r * 1.6f, r * 2.1f), (i % 2 == 0) ? skin : belly);
            }

            ArcFx.Prim(PrimitiveType.Sphere, "TailTip", transform,
                new Vector3(0f, 0.12f, -2.4f), Vector3.zero, new Vector3(0.12f, 0.1f, 0.18f), skin);

            var hurt = gameObject.AddComponent<SphereCollider>();
            hurt.isTrigger = true;
            hurt.center = new Vector3(0f, 0.25f, 0.35f);
            hurt.radius = 0.55f;
            ArcFx.SafeLayer(gameObject, "Boss");

            // Biteable hit volume so paw punches can kill the snake.
            var biteGo = new GameObject("Bite_Snake");
            biteGo.transform.SetParent(transform, false);
            biteGo.transform.localPosition = new Vector3(0f, 0.25f, 0.2f);
            var biteCol = biteGo.AddComponent<SphereCollider>();
            biteCol.isTrigger = true;
            biteCol.radius = 0.65f;
            ArcFx.SafeTag(biteGo, "Biteable");
            ArcFx.SafeLayer(biteGo, "Biteable");
            var part = biteGo.AddComponent<BiteablePart>();
            part.partId = "snake";
            part.damageMultiplier = 1f;

            BuildHpBar();
            _phase = Random.Range(0f, Mathf.PI * 2f);
        }

        void BuildHpBar()
        {
            var go = new GameObject("SnakeHpBar", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(_head != null ? _head : transform, false);
            go.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            _hpRoot = go.transform;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(110f, 14f);
            rt.localScale = Vector3.one * 0.012f;

            var frame = MakeImg(go.transform, "Frame", new Color(0.05f, 0.08f, 0.05f, 0.92f));
            frame.rectTransform.offsetMin = Vector2.zero;
            frame.rectTransform.offsetMax = Vector2.zero;

            var back = MakeImg(go.transform, "Back", new Color(0.12f, 0.18f, 0.1f, 0.95f));
            back.rectTransform.offsetMin = new Vector2(2f, 2f);
            back.rectTransform.offsetMax = new Vector2(-2f, -2f);

            var fill = MakeImg(back.transform, "Fill", new Color(0.35f, 0.92f, 0.4f, 1f));
            _hpFill = fill.rectTransform;
            SetFill(1f);
        }

        static Image MakeImg(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return img;
        }

        void SetFill(float ratio)
        {
            if (_hpFill == null) return;
            ratio = Mathf.Clamp01(ratio);
            _hpFill.anchorMin = Vector2.zero;
            _hpFill.anchorMax = new Vector2(ratio, 1f);
            _hpFill.offsetMin = Vector2.zero;
            _hpFill.offsetMax = Vector2.zero;
        }

        public void TakeDamage(float amount)
        {
            if (_dead || amount <= 0f) return;
            hp = Mathf.Max(0f, hp - amount);
            SetFill(hp / Mathf.Max(0.01f, maxHp));
            if (hp <= 0f) Die();
        }

        void Die()
        {
            if (_dead) return;
            _dead = true;
            if (_hpRoot != null) ArcFx.Kill(_hpRoot.gameObject);
            _hpRoot = null;
            ArcFx.Kill(gameObject);
        }

        void Update()
        {
            if (_dead || target == null) return;
            Vector3 pos = transform.position;
            Vector3 to = target.position - pos;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
            {
                Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * Time.deltaTime);
                transform.position += transform.forward * speed * Time.deltaTime;
            }

            var p = transform.position;
            p.y = 0.02f + Mathf.Sin(Time.time * 9f + _phase) * hopAmp;
            transform.position = p;

            for (int i = 0; i < transform.childCount; i++)
            {
                var ch = transform.GetChild(i);
                if (!ch.name.StartsWith("Seg")) continue;
                float wave = Mathf.Sin(Time.time * 10f + _phase + i * 0.55f) * 0.12f;
                var lp = ch.localPosition;
                lp.x = wave;
                ch.localPosition = lp;
            }
        }

        void LateUpdate()
        {
            if (_hpRoot == null) return;
            var cam = Camera.main;
            if (cam != null) _hpRoot.rotation = cam.transform.rotation;
        }

        void OnTriggerStay(Collider other)
        {
            if (_dead || Time.time < _biteReadyAt) return;
            var combat = other.GetComponentInParent<PlayerCombat>();
            if (combat == null) return;
            var boss = FindObjectOfType<BossController>();
            if (boss != null && boss.IsDead) return;

            // Curl absorbs hits with zero return damage (slice-waves-peace-v25).
            combat.ResolveIncomingAttack(damage, out _);

            _biteReadyAt = Time.time + biteCooldown;
            AudioDirector.Instance?.PlayBite();
        }
    }
}
