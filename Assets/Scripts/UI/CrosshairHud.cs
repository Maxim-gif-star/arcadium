using UnityEngine;
using UnityEngine.UI;

namespace Arcadium
{
    /// <summary>Centre crosshair that flares when a boss part is inside melee bite range.</summary>
    public class CrosshairHud : MonoBehaviour
    {
        public PlayerCombat combat;
        Image[] _bars;
        Image _dot;
        RectTransform _root;
        Text _hint;

        void Start()
        {
            if (combat == null) combat = FindObjectOfType<PlayerCombat>();
            Build();
        }

        void Build()
        {
            var rootGo = new GameObject("Crosshair", typeof(RectTransform));
            rootGo.transform.SetParent(transform, false);
            _root = rootGo.GetComponent<RectTransform>();
            _root.anchorMin = new Vector2(0.5f, 0.5f);
            _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.sizeDelta = new Vector2(60f, 60f);

            _dot = MakeBar("Dot", Vector2.zero, new Vector2(5f, 5f));
            _bars = new[]
            {
                MakeBar("Up", new Vector2(0f, 16f), new Vector2(4f, 12f)),
                MakeBar("Down", new Vector2(0f, -16f), new Vector2(4f, 12f)),
                MakeBar("Left", new Vector2(-16f, 0f), new Vector2(12f, 4f)),
                MakeBar("Right", new Vector2(16f, 0f), new Vector2(12f, 4f))
            };

            var hintGo = new GameObject("BiteHint", typeof(RectTransform), typeof(Text), typeof(Outline));
            hintGo.transform.SetParent(_root, false);
            var rt = hintGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(300f, 30f);
            rt.anchoredPosition = new Vector2(0f, -44f);
            _hint = hintGo.GetComponent<Text>();
            _hint.font = ArcFx.UiFont();
            _hint.fontSize = 22;
            _hint.fontStyle = FontStyle.Bold;
            _hint.alignment = TextAnchor.MiddleCenter;
            _hint.color = new Color(1f, 0.4f, 0.3f, 0.95f);
            _hint.text = "BITE!";
            _hint.raycastTarget = false;
            hintGo.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            _hint.enabled = false;
        }

        Image MakeBar(string name, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_root, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        void Update()
        {
            if (_root == null) return;
            // Curl / 3rd-person ball: no FPS crosshair (move-only, no attack).
            bool curled = combat != null && combat.IsReflecting;
            if (curled)
            {
                _root.gameObject.SetActive(false);
                return;
            }
            if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);

            bool inRange = combat != null && combat.TargetInRange;
            Color c = inRange ? new Color(1f, 0.35f, 0.25f, 1f) : new Color(1f, 1f, 1f, 0.5f);
            _dot.color = c;
            foreach (var b in _bars) b.color = c;
            float s = inRange ? 0.7f + Mathf.Sin(Time.time * 14f) * 0.05f : 1f;
            _root.localScale = new Vector3(s, s, 1f);
            if (_hint != null) _hint.enabled = inRange;
        }
    }
}
