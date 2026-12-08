using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Arcadium
{
    /// <summary>
    /// Esc pause menu built at runtime: Resume / Settings / Quit. Settings has independent Music and SFX
    /// volume sliders and a "Controls" window where every action can be rebound.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public static bool IsPaused { get; private set; }

        [Tooltip("Entry menu mode: Start / Settings / Quit, always visible, no time freeze.")]
        public bool mainMenuMode;

        enum Page { None, Main, Settings, Keys }

        static readonly Color PanelColor = new Color(0.07f, 0.04f, 0.13f, 0.96f);
        static readonly Color Accent = new Color(0.55f, 0.95f, 1f, 1f);
        static readonly Color ButtonColor = new Color(0.22f, 0.12f, 0.38f, 1f);

        GameObject _root;
        GameObject _main;
        GameObject _settings;
        GameObject _keys;
        Page _page = Page.None;

        Slider _musicSlider;
        Slider _sfxSlider;
        Text _musicValue;
        Text _sfxValue;
        Text _prompt;
        readonly Dictionary<GameAction, Text> _keyTexts = new Dictionary<GameAction, Text>();
        GameAction? _waiting;
        bool _building;

        PlayerMotor _motor;
        bool _prevLook;
        bool _prevMove;
        float _prevScale = 1f;

        static KeyCode[] _candidates;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsPaused = false;
        }

        void Awake()
        {
            Build();
        }

        void Start()
        {
            if (!mainMenuMode) return;
            AudioDirector.EnsureExists();
            // Hub = silence after fights (no white-noise amb / leftover BGM). UI clicks only.
            AudioDirector.Instance?.SilenceHub();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _root.SetActive(true);
            ShowPage(Page.Main);
        }

        void OnDestroy()
        {
            if (IsPaused)
            {
                Time.timeScale = 1f;
                IsPaused = false;
            }
        }

        void Update()
        {
            if (_waiting.HasValue)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    _waiting = null;
                    if (_prompt != null) _prompt.text = "Rebind cancelled.";
                    RefreshKeyTexts();
                    return;
                }
                foreach (var k in Candidates())
                {
                    if (!Input.GetKeyDown(k)) continue;
                    GameSettings.Set(_waiting.Value, k);
                    if (_prompt != null) _prompt.text = GameSettings.ActionLabel(_waiting.Value) + " → " + GameSettings.KeyLabel(k);
                    _waiting = null;
                    RefreshKeyTexts();
                    break;
                }
                return;
            }

            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            switch (_page)
            {
                case Page.None: if (!mainMenuMode) Pause(); break;
                case Page.Main: if (!mainMenuMode) Resume(); break;
                case Page.Settings: ShowPage(Page.Main); break;
                case Page.Keys: ShowPage(Page.Settings); break;
            }
        }

        static KeyCode[] Candidates()
        {
            if (_candidates != null) return _candidates;
            var list = new List<KeyCode>();
            foreach (KeyCode k in Enum.GetValues(typeof(KeyCode)))
            {
                if (k == KeyCode.None || k == KeyCode.Escape) continue;
                if ((int)k >= (int)KeyCode.JoystickButton0) continue;
                list.Add(k);
            }
            _candidates = list.ToArray();
            return _candidates;
        }

        // ------------------------------------------------------------------ state

        public void Pause()
        {
            if (IsPaused) return;
            _motor = FindObjectOfType<PlayerMotor>();
            if (_motor != null)
            {
                _prevLook = _motor.lookEnabled;
                _prevMove = _motor.moveEnabled;
                _motor.lookEnabled = false;
                _motor.moveEnabled = false;
            }
            _prevScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            IsPaused = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _root.SetActive(true);
            ShowPage(Page.Main);
        }

        public void OpenSettings() { if (IsPaused || mainMenuMode) ShowPage(Page.Settings); }
        public void OpenControls() { if (IsPaused || mainMenuMode) ShowPage(Page.Keys); }

        public void Resume()
        {
            if (!IsPaused) return;
            _waiting = null;
            Time.timeScale = _prevScale;
            IsPaused = false;
            _root.SetActive(false);
            _page = Page.None;
            if (_motor != null)
            {
                _motor.lookEnabled = _prevLook;
                _motor.moveEnabled = _prevMove;
            }
            if (_prevLook)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void QuitGame()
        {
            Time.timeScale = 1f;
            IsPaused = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void ShowPage(Page page)
        {
            _page = page;
            _waiting = null;
            _main.SetActive(page == Page.Main);
            _settings.SetActive(page == Page.Settings);
            _keys.SetActive(page == Page.Keys);
            if (page == Page.Settings)
            {
                _building = true;
                _musicSlider.value = GameSettings.MusicVolume;
                _sfxSlider.value = GameSettings.SfxVolume;
                _building = false;
                RefreshVolumeLabels();
            }
            if (page == Page.Keys)
            {
                if (_prompt != null) _prompt.text = "Click an action, then press a new key. Esc to cancel.";
                RefreshKeyTexts();
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            if (FindObjectOfType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            _root = new GameObject("PauseCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _root.transform.SetParent(transform, false);
            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = _root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            if (mainMenuMode)
            {
                var art = Resources.Load<Texture2D>("cs_cover");
                if (art != null)
                {
                    var bgGo = new GameObject("MenuBackdrop", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                    bgGo.transform.SetParent(_root.transform, false);
                    Stretch(bgGo.GetComponent<RectTransform>());
                    var raw = bgGo.GetComponent<RawImage>();
                    raw.texture = art;
                    raw.raycastTarget = false;
                    var fit = bgGo.GetComponent<AspectRatioFitter>();
                    fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    fit.aspectRatio = art.width / (float)art.height;
                }
            }

            var dim = NewImage(_root.transform, "Dim", new Color(0f, 0f, 0f, mainMenuMode ? 0.55f : 0.68f));
            Stretch(dim.rectTransform);

            _main = mainMenuMode ? BuildMenuMain() : BuildMain();
            _settings = BuildSettings();
            _keys = BuildKeys();
            _root.SetActive(false);
        }

        GameObject BuildMenuMain()
        {
            var panel = NewPanel("MenuPanel", new Vector2(520f, 440f));
            AddTitle(panel.transform, "ARCADIUM", 84f);
            AddButton(panel.transform, "Play", StartGame);
            AddWavesButton(panel.transform);
            AddButton(panel.transform, "Settings", () => ShowPage(Page.Settings));
            return panel;
        }

        void AddWavesButton(Transform parent)
        {
            bool unlocked = GameProgress.StoryCleared;
            string label = unlocked ? "Waves" : "Waves  (locked)";
            AddButton(parent, label, () =>
            {
                if (!GameProgress.StoryCleared)
                {
                    AudioDirector.Instance?.PlayUiClick();
                    return;
                }
                StartWaves();
            });
            // Subtitle under Waves.
            var sub = NewText(parent, "WavesSub", unlocked ? "Survival" : "Clear story once to unlock", 18, TextAnchor.MiddleCenter);
            sub.color = new Color(0.75f, 0.8f, 0.95f, 0.75f);
            var le = sub.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 22f;
        }

        void StartGame()
        {
            Time.timeScale = 1f;
            IsPaused = false;
            GameProgress.PendingMode = GameProgress.Mode.Story;
            SceneManager.LoadScene("Boot");
        }

        void StartWaves()
        {
            Time.timeScale = 1f;
            IsPaused = false;
            GameProgress.PendingMode = GameProgress.Mode.Waves;
            AudioDirector.Instance?.SilenceHub();
            SceneManager.LoadScene("Arena");
        }

        void ToMainMenu()
        {
            Time.timeScale = 1f;
            IsPaused = false;
            AudioDirector.Instance?.SilenceHub();
            SceneManager.LoadScene("MainMenu");
        }

        GameObject BuildMain()
        {
            var panel = NewPanel("MainPanel", new Vector2(460f, 450f));
            AddTitle(panel.transform, "PAUSE");
            AddButton(panel.transform, "Resume", Resume);
            AddButton(panel.transform, "Settings", () => ShowPage(Page.Settings));
            AddButton(panel.transform, "Main Menu", ToMainMenu);
            AddButton(panel.transform, "Quit", QuitGame);
            return panel;
        }

        GameObject BuildSettings()
        {
            var panel = NewPanel("SettingsPanel", new Vector2(560f, 470f));
            AddTitle(panel.transform, "SETTINGS");

            _musicSlider = AddSliderRow(panel.transform, "Music", out _musicValue, v =>
            {
                if (_building) return;
                GameSettings.MusicVolume = v;
                RefreshVolumeLabels();
            }, false);
            _sfxSlider = AddSliderRow(panel.transform, "SFX", out _sfxValue, v =>
            {
                if (_building) return;
                GameSettings.SfxVolume = v;
                RefreshVolumeLabels();
            }, true);

            AddButton(panel.transform, "Controls…", () => ShowPage(Page.Keys));
            AddButton(panel.transform, "Back", () => ShowPage(Page.Main));
            return panel;
        }

        GameObject BuildKeys()
        {
            var panel = NewPanel("ControlsWindow", new Vector2(700f, 620f), 6f, 20);
            AddTitle(panel.transform, "CONTROLS", 50f);

            foreach (var action in GameSettings.AllActions)
            {
                var a = action;
                var row = new GameObject("Row_" + a, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                row.transform.SetParent(panel.transform, false);
                var h = row.GetComponent<HorizontalLayoutGroup>();
                h.spacing = 12f;
                h.childControlWidth = true;
                h.childControlHeight = true;
                h.childForceExpandWidth = false;
                h.childForceExpandHeight = true;
                row.GetComponent<LayoutElement>().preferredHeight = 38f;

                var label = NewText(row.transform, "Label", GameSettings.ActionLabel(a), 24, TextAnchor.MiddleLeft);
                label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

                var btn = NewButton(row.transform, "", () => BeginRebind(a), 22);
                var le = btn.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = 230f;
                _keyTexts[a] = btn.GetComponentInChildren<Text>();
            }

            _prompt = NewText(panel.transform, "Prompt", "", 20, TextAnchor.MiddleCenter);
            _prompt.color = Accent;
            _prompt.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;

            AddButton(panel.transform, "Reset defaults", () =>
            {
                GameSettings.ResetKeys();
                _prompt.text = "Controls reset.";
                RefreshKeyTexts();
            }, 46f, 24);
            AddButton(panel.transform, "Back", () => ShowPage(Page.Settings), 46f, 24);
            return panel;
        }

        void BeginRebind(GameAction action)
        {
            _waiting = action;
            if (_prompt != null) _prompt.text = "\"" + GameSettings.ActionLabel(action) + "\": press a new key (Esc to cancel)…";
            RefreshKeyTexts();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void RefreshKeyTexts()
        {
            foreach (var kv in _keyTexts)
            {
                bool waiting = _waiting.HasValue && _waiting.Value == kv.Key;
                kv.Value.text = waiting ? "…" : GameSettings.KeyLabel(GameSettings.Get(kv.Key));
                kv.Value.color = waiting ? new Color(1f, 0.9f, 0.4f) : Color.white;
            }
        }

        void RefreshVolumeLabels()
        {
            if (_musicValue != null) _musicValue.text = Mathf.RoundToInt(GameSettings.MusicVolume * 100f) + "%";
            if (_sfxValue != null) _sfxValue.text = Mathf.RoundToInt(GameSettings.SfxVolume * 100f) + "%";
        }

        // ------------------------------------------------------------------ widgets

        GameObject NewPanel(string name, Vector2 size, float spacing = 14f, int pad = 28)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(Outline));
            go.transform.SetParent(_root.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = PanelColor;
            var ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(0.7f, 0.5f, 1f, 0.9f);
            ol.effectDistance = new Vector2(3f, -3f);
            var v = go.GetComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(34, 34, pad, pad);
            v.spacing = spacing;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return go;
        }

        void AddTitle(Transform parent, string text, float height = 64f)
        {
            var t = NewText(parent, "Title", text, 40, TextAnchor.MiddleCenter);
            t.color = Accent;
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        }

        void AddButton(Transform parent, string label, Action onClick, float height = 56f, int fontSize = 28)
        {
            var b = NewButton(parent, label, onClick, fontSize);
            b.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        }

        Slider AddSliderRow(Transform parent, string label, out Text valueText, Action<float> onChanged, bool sfxPreview)
        {
            var row = new GameObject("Row_" + label, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            var v = row.GetComponent<VerticalLayoutGroup>();
            v.spacing = 6f;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandHeight = false;
            row.GetComponent<LayoutElement>().preferredHeight = 76f;

            var top = new GameObject("Top", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            top.transform.SetParent(row.transform, false);
            var h = top.GetComponent<HorizontalLayoutGroup>();
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            top.GetComponent<LayoutElement>().preferredHeight = 32f;
            var name = NewText(top.transform, "Name", label, 26, TextAnchor.MiddleLeft);
            name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            valueText = NewText(top.transform, "Value", "100%", 26, TextAnchor.MiddleRight);
            valueText.color = Accent;
            valueText.gameObject.AddComponent<LayoutElement>().preferredWidth = 90f;

            var slider = NewSlider(row.transform, onChanged, sfxPreview);
            slider.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;
            return slider;
        }

        Slider NewSlider(Transform parent, Action<float> onChanged, bool sfxPreview)
        {
            var go = new GameObject("Slider", typeof(RectTransform), typeof(Image), typeof(Slider));
            go.transform.SetParent(parent, false);
            var hit = go.GetComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0.004f);
            hit.raycastTarget = true;

            var bg = NewImage(go.transform, "Background", new Color(0.12f, 0.07f, 0.2f, 1f));
            var bgRt = bg.rectTransform;
            bgRt.anchorMin = new Vector2(0f, 0.5f);
            bgRt.anchorMax = new Vector2(1f, 0.5f);
            bgRt.sizeDelta = new Vector2(0f, 12f);

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            var faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.5f);
            faRt.anchorMax = new Vector2(1f, 0.5f);
            faRt.sizeDelta = new Vector2(-16f, 12f);
            var fill = NewImage(fillArea.transform, "Fill", Accent);
            fill.rectTransform.anchorMin = new Vector2(0f, 0f);
            fill.rectTransform.anchorMax = new Vector2(1f, 1f);
            fill.rectTransform.sizeDelta = new Vector2(10f, 0f);

            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            var haRt = handleArea.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(8f, 0f);
            haRt.offsetMax = new Vector2(-8f, 0f);
            var handle = NewImage(handleArea.transform, "Handle", Color.white);
            handle.rectTransform.anchorMin = new Vector2(0f, 0f);
            handle.rectTransform.anchorMax = new Vector2(0f, 1f);
            handle.rectTransform.sizeDelta = new Vector2(20f, 0f);
            handle.raycastTarget = true;

            var s = go.GetComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.wholeNumbers = false;
            s.value = 1f;
            var nav = s.navigation;
            nav.mode = Navigation.Mode.None;
            s.navigation = nav;
            s.onValueChanged.AddListener(v => onChanged(v));

            if (sfxPreview)
            {
                var trigger = go.AddComponent<EventTrigger>();
                var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
                entry.callback.AddListener(_ => AudioDirector.Instance?.PlayUiClick());
                trigger.triggers.Add(entry);
            }
            return s;
        }

        Button NewButton(Transform parent, string label, Action onClick, int fontSize)
        {
            var go = new GameObject("Button_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = Color.white;
            var b = go.GetComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.normalColor = ButtonColor;
            colors.highlightedColor = new Color(0.38f, 0.22f, 0.62f, 1f);
            colors.pressedColor = new Color(0.55f, 0.35f, 0.85f, 1f);
            colors.selectedColor = ButtonColor;
            colors.fadeDuration = 0.05f;
            b.colors = colors;
            var nav = b.navigation;
            nav.mode = Navigation.Mode.None;
            b.navigation = nav;
            b.onClick.AddListener(() =>
            {
                onClick();
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            });

            var t = NewText(go.transform, "Label", label, fontSize, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform);
            return b;
        }

        static Text NewText(Transform parent, string name, string text, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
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
            return t;
        }

        static Image NewImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }

    /// <summary>Bottom-centre hint for the Super (bracelet) ability: ready / cooldown / "press to return".</summary>
    public class SuperHud : MonoBehaviour
    {
        ArenaDirector _director;
        PlayerHealth _health;
        Text _text;

        void Awake()
        {
            var go = new GameObject("SuperHudCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 450;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);

            var tgo = new GameObject("SuperText", typeof(RectTransform), typeof(Text), typeof(Outline));
            tgo.transform.SetParent(go.transform, false);
            _text = tgo.GetComponent<Text>();
            _text.font = ArcFx.UiFont();
            _text.fontSize = 24;
            _text.fontStyle = FontStyle.Bold;
            _text.alignment = TextAnchor.LowerCenter;
            _text.horizontalOverflow = HorizontalWrapMode.Overflow;
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            _text.raycastTarget = false;
            var ol = tgo.GetComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.95f);
            ol.effectDistance = new Vector2(2f, -2f);
            var rt = _text.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(700f, 40f);
            rt.anchoredPosition = new Vector2(0f, 18f);
        }

        void Update()
        {
            if (_director == null) _director = FindObjectOfType<ArenaDirector>();
            if (_health == null) _health = FindObjectOfType<PlayerHealth>();
            if (_text == null) return;
            if (PauseMenu.IsPaused) { _text.text = ""; return; }

            string key = GameSettings.KeyLabel(GameSettings.Get(GameAction.Super));
            // Death auto-returns; hint is only for optional mid-fight reset.
            if (_health != null && _health.IsDead)
            {
                _text.text = "Returning to the fight...";
                _text.color = new Color(1f, 0.85f, 0.55f, 0.9f);
                return;
            }
            float cd = _director != null ? _director.SuperCooldownRemaining : 0f;
            if (cd > 0.05f)
            {
                _text.text = "[" + key + "] RESET - " + Mathf.CeilToInt(cd) + "s";
                _text.color = new Color(0.75f, 0.75f, 0.85f, 0.8f);
            }
            else
            {
                _text.text = "[" + key + "] optional fight reset";
                _text.color = new Color(0.55f, 0.95f, 1f, 0.9f);
            }
        }
    }

    /// <summary>Adds the pause menu and super hint to any scene that has a player (the arena).</summary>
    public static class ArcadiumRuntime
    {
        static bool _hooked;

        static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            SceneManager.sceneLoaded += (scene, mode) => Install();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            Hook();
            if (UnityEngine.Object.FindObjectOfType<PlayerMotor>() == null) return;
            if (UnityEngine.Object.FindObjectOfType<PauseMenu>() == null)
            {
                var go = new GameObject("PauseMenu");
                go.AddComponent<PauseMenu>();
            }
            if (UnityEngine.Object.FindObjectOfType<SuperHud>() == null)
            {
                var go = new GameObject("SuperHud");
                go.AddComponent<SuperHud>();
            }
        }
    }
}
