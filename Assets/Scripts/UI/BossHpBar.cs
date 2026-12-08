using UnityEngine;
using UnityEngine.UI;

namespace Arcadium
{
    /// <summary>
    /// Boss health: a world-space bar floating ABOVE the boss (always facing the camera) with a numeric value,
    /// plus a compact screen-space copy at the top so it never goes off-screen. Updates live from BossController.hp.
    /// </summary>
    public class BossHpBar : MonoBehaviour
    {
        public BossController boss;
        public float heightAboveFloor = 14.5f;
        public float worldScale = 0.018f;
        public string bossName = "ARKAVRIK";
        public bool showScreenBar = true;

        class BarUi
        {
            public RectTransform fill;
            public RectTransform chip;
            public Text value;
            public Text phaseLabel;
        }

        BarUi _world;
        BarUi _screen;
        Transform _worldRoot;
        float _chip = 1f;
        float _shownRatio = 1f;

        void Start()
        {
            if (boss == null) boss = GetComponent<BossController>();
            if (boss == null) boss = FindObjectOfType<BossController>();
            BuildWorld();
            if (showScreenBar) BuildScreen();
            Refresh(true);
        }

        void BuildWorld()
        {
            var go = new GameObject("BossHpWorld", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            _worldRoot = go.transform;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(640f, 150f);
            rt.localScale = Vector3.one * worldScale;

            var nameGo = MakeText(go.transform, "BossName", bossName, 46, TextAnchor.MiddleCenter);
            var nrt = nameGo.rectTransform;
            nrt.anchorMin = new Vector2(0f, 0.62f);
            nrt.anchorMax = new Vector2(1f, 1f);
            nrt.offsetMin = Vector2.zero;
            nrt.offsetMax = Vector2.zero;
            nameGo.color = new Color(1f, 0.85f, 1f);

            var barRoot = new GameObject("Bar", typeof(RectTransform));
            barRoot.transform.SetParent(go.transform, false);
            var brt = barRoot.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0.02f);
            brt.anchorMax = new Vector2(1f, 0.6f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            _world = MakeBar(barRoot.transform, 50);
        }

        void BuildScreen()
        {
            var canvasGo = new GameObject("BossHpScreen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);


            var barRoot = new GameObject("Bar", typeof(RectTransform));
            barRoot.transform.SetParent(canvasGo.transform, false);
            var brt = barRoot.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 1f);
            brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.sizeDelta = new Vector2(440f, 30f);
            brt.anchoredPosition = new Vector2(0f, -45f);
            _screen = MakeBar(barRoot.transform, 22);
            if (_screen.value != null) _screen.value.gameObject.SetActive(false);
        }

        static Text MakeText(Transform parent, string name, string text, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = ArcFx.UiFont();
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = anchor;
            t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.95f);
            ol.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        static Image MakeRect(Transform parent, string name, Color color)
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

        static BarUi MakeBar(Transform parent, int valueFontSize)
        {
            var ui = new BarUi();
            MakeRect(parent, "Frame", new Color(0.85f, 0.65f, 1f, 0.95f));
            var back = MakeRect(parent, "Back", new Color(0.06f, 0.02f, 0.1f, 0.92f));
            back.rectTransform.offsetMin = new Vector2(4f, 4f);
            back.rectTransform.offsetMax = new Vector2(-4f, -4f);

            var chip = MakeRect(back.transform, "Chip", new Color(1f, 0.92f, 0.55f, 0.9f));
            var fill = MakeRect(back.transform, "Fill", new Color(0.95f, 0.18f, 0.34f, 1f));
            ui.chip = chip.rectTransform;
            ui.fill = fill.rectTransform;

            // Clear 3 phase segments (20 HP each on a 60 HP boss).
            MakePhaseTick(back.transform, 1f / 3f);
            MakePhaseTick(back.transform, 2f / 3f);

            ui.value = MakeText(parent, "Value", "", valueFontSize, TextAnchor.MiddleCenter);
            var vrt = ui.value.rectTransform;
            vrt.anchorMin = Vector2.zero;
            vrt.anchorMax = Vector2.one;
            vrt.offsetMin = Vector2.zero;
            vrt.offsetMax = Vector2.zero;

            ui.phaseLabel = MakeText(parent, "Phase", "PHASE 1", Mathf.Max(14, valueFontSize - 18), TextAnchor.UpperRight);
            var prt = ui.phaseLabel.rectTransform;
            prt.anchorMin = new Vector2(0.55f, 0.55f);
            prt.anchorMax = new Vector2(1f, 1.35f);
            prt.offsetMin = Vector2.zero;
            prt.offsetMax = Vector2.zero;
            ui.phaseLabel.fontSize = Mathf.Max(12, valueFontSize / 2);
            ui.phaseLabel.color = new Color(1f, 0.85f, 0.55f);
            return ui;
        }

        static void MakePhaseTick(Transform parent, float x)
        {
            var go = new GameObject("PhaseTick", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.85f);
            img.raycastTarget = false;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(x, 0f);
            rt.anchorMax = new Vector2(x, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(3f, 0f);
            rt.anchoredPosition = Vector2.zero;
        }

        void Update()
        {
            Refresh(false);
        }

        void LateUpdate()
        {
            if (_worldRoot == null || boss == null) return;
            Transform follow = boss.platform != null ? boss.platform : boss.transform;
            // Above the sticking-out torso (pedestal top + dino height).
            float top = boss.platform != null ? ArkavrikRig.CubeTopY + 5.5f : heightAboveFloor;
            _worldRoot.position = follow.position + Vector3.up * top;
            var cam = Camera.main;
            if (cam != null) _worldRoot.rotation = cam.transform.rotation;
        }

        void Refresh(bool snap)
        {
            if (boss == null) return;
            float max = Mathf.Max(1f, boss.maxHp);
            float ratio = Mathf.Clamp01(boss.hp / max);

            if (snap)
            {
                _shownRatio = ratio;
                _chip = ratio;
            }
            else
            {
                _shownRatio = Mathf.MoveTowards(_shownRatio, ratio, Time.deltaTime * 4f);
                _chip = Mathf.MoveTowards(_chip, _shownRatio, Time.deltaTime * 0.35f);
            }

            string label = Mathf.CeilToInt(Mathf.Max(0f, boss.hp)) + " / " + Mathf.RoundToInt(max);
            string phase = "PHASE " + Mathf.Clamp(boss.wave, 1, 3);
            Apply(_world, _shownRatio, label, phase);
            Apply(_screen, _shownRatio, label, phase);
        }

        void Apply(BarUi ui, float ratio, string label, string phase)
        {
            if (ui == null) return;
            SetWidth(ui.fill, ratio);
            SetWidth(ui.chip, Mathf.Max(_chip, ratio));
            if (ui.value != null) ui.value.text = label;
            if (ui.phaseLabel != null) ui.phaseLabel.text = phase;
        }

        static void SetWidth(RectTransform rt, float ratio)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
