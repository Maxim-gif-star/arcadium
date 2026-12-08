using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Arcadium
{
    /// <summary>
    /// Opening cutscenes: seven lore beats (war, artifacts, KROSH, second personality, reaching the boss,
    /// the rules of the fight, the confrontation). Each beat fades in from black, types its lines, slowly
    /// pushes/pans the art, then fades out and advances on its own. Space / Enter / click skips a beat,
    /// Skip jumps straight into the arena.
    /// </summary>
    public class BootController : MonoBehaviour
    {
        public RawImage poster;
        public Text statusText;
        public Button skipButton;
        public Button continueButton;
        public Image fadeOverlay;
        public string arenaSceneName = "Arena";
        public float beatSeconds = 4.8f;
        public float typeCharsPerSecond = 30f;
        public float fadeSeconds = 0.6f;
        public float lineHoldSeconds = 1.35f;
        public Texture2D introLo;
        public Texture2D confrontLo;

        class Beat
        {
            public string tex;
            public string[] lines;
            public float z0 = 1f, z1 = 1f;
            public Vector2 c0 = new Vector2(0.5f, 0.5f), c1 = new Vector2(0.5f, 0.5f);
            public bool portrait;
            public bool card;
            public string namePlate;
            public string backdrop;
        }

        public float holdToSkipSeconds = 1.1f;

        bool _skipped;
        bool _skipBeat;
        float _holdTime;
        Text _holdHint;
        Image _holdBar;
        AspectRatioFitter _posterFit;
        RawImage _backdrop;
        AspectRatioFitter _backdropFit;
        RawImage _portrait;
        RectTransform _portraitBox;
        Text _cardText;
        Text _namePlate;

        void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EnsureUiChrome();
            RemoveButton(ref skipButton);
            RemoveButton(ref continueButton);
            BuildHoldHint();
        }

        static void RemoveButton(ref Button b)
        {
            if (b == null) return;
            Destroy(b.gameObject);
            b = null;
        }

        void BuildHoldHint()
        {
            var canvasTr = poster != null && poster.canvas != null ? poster.canvas.transform : transform;
            _holdHint = MakeText(canvasTr, "HoldSpaceHint", 20, TextAnchor.LowerRight);
            var rt = _holdHint.rectTransform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.sizeDelta = new Vector2(520f, 30f);
            rt.anchoredPosition = new Vector2(-24f, 22f);
            _holdHint.text = "Hold Space to skip";
            _holdHint.color = new Color(1f, 1f, 1f, 0.55f);

            var barGo = new GameObject("HoldSpaceBar", typeof(RectTransform), typeof(Image));
            barGo.transform.SetParent(canvasTr, false);
            var brt = barGo.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(1f, 0f);
            brt.anchorMax = new Vector2(1f, 0f);
            brt.pivot = new Vector2(1f, 0f);
            brt.sizeDelta = new Vector2(300f, 4f);
            brt.anchoredPosition = new Vector2(-24f, 14f);
            _holdBar = barGo.GetComponent<Image>();
            _holdBar.color = new Color(0.55f, 0.95f, 1f, 0.9f);
            _holdBar.raycastTarget = false;
            _holdBar.type = Image.Type.Filled;
            _holdBar.fillMethod = Image.FillMethod.Horizontal;
            _holdBar.fillOrigin = (int)Image.OriginHorizontal.Right;
            _holdBar.fillAmount = 0f;
            _holdHint.transform.SetAsLastSibling();
            barGo.transform.SetAsLastSibling();
        }

        void Start()
        {
            AudioDirector.EnsureExists();
            AudioDirector.Instance?.PlayWaveMusic(1);
            StartCoroutine(BootFlow());
        }

        void Update()
        {
            if (_skipped) return;
            if (Input.GetKey(KeyCode.Space))
                _holdTime += Time.unscaledDeltaTime;
            else
                _holdTime = Mathf.Max(0f, _holdTime - Time.unscaledDeltaTime * 2.5f);

            if (_holdBar != null) _holdBar.fillAmount = Mathf.Clamp01(_holdTime / holdToSkipSeconds);
            if (_holdHint != null)
                _holdHint.color = new Color(1f, 1f, 1f, 0.55f + 0.45f * Mathf.Clamp01(_holdTime / holdToSkipSeconds));

            if (_holdTime >= holdToSkipSeconds) SkipToArena();
        }

        void NextBeat()
        {
            _skipBeat = true;
        }

        void EnsureUiChrome()
        {
            if (poster != null)
            {
                poster.color = Color.white;
                poster.raycastTarget = false;
                _posterFit = poster.GetComponent<AspectRatioFitter>();
                if (_posterFit == null) _posterFit = poster.gameObject.AddComponent<AspectRatioFitter>();
                _posterFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                var rt = poster.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);
            }

            if (fadeOverlay == null && poster != null)
            {
                var canvas = poster.canvas != null ? poster.canvas.transform : transform;
                var go = new GameObject("BootFade", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(canvas, false);
                var frt = go.GetComponent<RectTransform>();
                frt.anchorMin = Vector2.zero;
                frt.anchorMax = Vector2.one;
                frt.offsetMin = Vector2.zero;
                frt.offsetMax = Vector2.zero;
                fadeOverlay = go.GetComponent<Image>();
                fadeOverlay.color = new Color(0f, 0f, 0f, 1f);
                fadeOverlay.raycastTarget = false;
                go.transform.SetAsLastSibling();
            }

            EnsureBeatUi();
        }

        void EnsureBeatUi()
        {
            if (poster == null) return;
            var stage = poster.transform.parent;
            var canvasTr = poster.canvas != null ? poster.canvas.transform : stage;

            var bd = new GameObject("BootBackdrop", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            bd.transform.SetParent(stage, false);
            bd.transform.SetAsFirstSibling();
            Stretch(bd.GetComponent<RectTransform>());
            _backdrop = bd.GetComponent<RawImage>();
            _backdrop.raycastTarget = false;
            _backdrop.color = new Color(0.35f, 0.35f, 0.45f, 1f);
            _backdropFit = bd.GetComponent<AspectRatioFitter>();
            _backdropFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            bd.SetActive(false);

            var box = new GameObject("PortraitBox", typeof(RectTransform));
            box.transform.SetParent(stage, false);
            box.transform.SetSiblingIndex(poster.transform.GetSiblingIndex() + 1);
            _portraitBox = box.GetComponent<RectTransform>();
            _portraitBox.anchorMin = new Vector2(0.08f, 0.06f);
            _portraitBox.anchorMax = new Vector2(0.48f, 0.98f);
            _portraitBox.offsetMin = Vector2.zero;
            _portraitBox.offsetMax = Vector2.zero;
            var pi = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            pi.transform.SetParent(box.transform, false);
            Stretch(pi.GetComponent<RectTransform>());
            _portrait = pi.GetComponent<RawImage>();
            _portrait.raycastTarget = false;
            var pf = pi.GetComponent<AspectRatioFitter>();
            pf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            pf.aspectRatio = 0.668f;
            box.SetActive(false);

            _namePlate = MakeText(canvasTr, "NamePlate", 58, TextAnchor.MiddleLeft);
            var nrt = _namePlate.rectTransform;
            nrt.anchorMin = new Vector2(0.54f, 0.5f);
            nrt.anchorMax = new Vector2(0.54f, 0.5f);
            nrt.pivot = new Vector2(0f, 0.5f);
            nrt.sizeDelta = new Vector2(620f, 220f);
            nrt.anchoredPosition = new Vector2(0f, 60f);
            _namePlate.color = new Color(0.55f, 0.95f, 1f, 0f);
            _namePlate.gameObject.SetActive(false);

            _cardText = MakeText(canvasTr, "CardText", 36, TextAnchor.MiddleCenter);
            var crt = _cardText.rectTransform;
            crt.anchorMin = new Vector2(0.5f, 0.55f);
            crt.anchorMax = new Vector2(0.5f, 0.55f);
            crt.sizeDelta = new Vector2(1100f, 420f);
            _cardText.lineSpacing = 1.35f;
            _cardText.gameObject.SetActive(false);

            int after = stage.GetSiblingIndex() + 1;
            _namePlate.transform.SetSiblingIndex(after);
            _cardText.transform.SetSiblingIndex(after);
        }

        static Text MakeText(Transform parent, string name, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = ArcFx.UiFont();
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

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        Texture2D LoadTex(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (key == "cs_krosh_backdrop")
            {
                var fixedStill = Resources.Load<Texture2D>(key);
                if (fixedStill != null) return fixedStill;
                return introLo != null ? introLo : Resources.Load<Texture2D>("intro_lo");
            }
            if (key == "intro_lo" && introLo != null) return introLo;
            if (key == "confront_lo" && confrontLo != null) return confrontLo;
            if (key == "cs_artifact")
            {
                var v2 = Resources.Load<Texture2D>("cs_near_death_bracelet");
                if (v2 != null) return v2;
            }
            if (key == "cs_second_personality")
            {
                var v2 = Resources.Load<Texture2D>("cs_second_personality");
                return v2 != null ? v2 : (introLo != null ? introLo : Resources.Load<Texture2D>("intro_lo"));
            }
            return Resources.Load<Texture2D>(key);
        }

        Beat[] BuildBeats()
        {
            return new[]
            {
                new Beat
                {
                    tex = "cs_cover",
                    lines = new[]
                    {
                        "Long ago, a war began.",
                        "Mammals against reptiles.",
                        "From the start, it was never equal."
                    },
                    z0 = 0.62f, z1 = 0.5f, c0 = new Vector2(0.2f, 0.78f), c1 = new Vector2(0.8f, 0.74f)
                },
                new Beat
                {
                    tex = "cs_artifact",
                    lines = new[]
                    {
                        "We unleashed our strongest artifacts.",
                        "Against the reptiles, only hedgehogs held the line."
                    },
                    z0 = 1f, z1 = 0.45f, c0 = new Vector2(0.5f, 0.5f), c1 = new Vector2(0.5f, 0.4f)
                },
                new Beat
                {
                    // Shadowed floating Arkavrik behind Ezhidze (no Sonic silhouette).
                    tex = "cs_krosh_arkavrik_shadow",
                    backdrop = "cs_krosh_backdrop",
                    portrait = false,
                    namePlate = "EZHIDZE\ncallsign \"KROSH\"",
                    lines = new[]
                    {
                        "Private Ezhidze. Callsign - KROSH.",
                        "Hedgehog elite: fox scientists rewrote his genes.",
                        "The family bracelet came from his ancestors."
                    },
                    z0 = 0.95f, z1 = 0.72f, c0 = new Vector2(0.42f, 0.48f), c1 = new Vector2(0.55f, 0.5f)
                },
                new Beat
                {
                    tex = "cs_second_personality",
                    lines = new[]
                    {
                        "I am Ezhidze's second self. I will guide you.",
                        "When things get bad - I press the bracelet."
                    },
                    z0 = 0.95f, z1 = 0.55f, c0 = new Vector2(0.5f, 0.5f), c1 = new Vector2(0.55f, 0.4f)
                },
                new Beat
                {
                    tex = "cs_cover",
                    lines = new[]
                    {
                        "We reached the final boss.",
                        "Arkavrik waits in the ruins of an old colosseum."
                    },
                    z0 = 0.95f, z1 = 0.5f, c0 = new Vector2(0.5f, 0.5f), c1 = new Vector2(0.5f, 0.62f)
                },
                new Beat
                {
                    card = true,
                    backdrop = "confront_lo",
                    lines = new[]
                    {
                        "EZHIDZE HAS TWO HEARTS. GUARD THEM.",
                        "WASD - run.  Space - jump.  R - Super / reset fight.",
                        "LMB - bite and claw (melee only!).",
                        "RMB - toggle curl ball (3rd person). Defense only. Move + jump. No attack.",
                        "Hit the legs and tail. Jump the waves. Keep moving."
                    }
                },
                new Beat
                {
                    tex = "confront_lo",
                    lines = new[]
                    {
                        "Arkavrik, I came to negotiate."
                    },
                    z0 = 0.95f, z1 = 0.6f, c0 = new Vector2(0.5f, 0.5f), c1 = new Vector2(0.5f, 0.5f)
                }
            };
        }

        IEnumerator BootFlow()
        {
            if (introLo == null) introLo = Resources.Load<Texture2D>("intro_lo");
            if (confrontLo == null) confrontLo = Resources.Load<Texture2D>("confront_lo");

            if (fadeOverlay != null)
            {
                var c = fadeOverlay.color;
                c.a = 1f;
                fadeOverlay.color = c;
            }
            yield return new WaitForSeconds(0.25f);

            foreach (var beat in BuildBeats())
            {
                if (_skipped) yield break;
                yield return PlayBeat(beat);
            }

            if (!_skipped) SkipToArena();
        }

        IEnumerator PlayBeat(Beat b)
        {
            _skipBeat = false;
            PrepareBeat(b);
            yield return FadeFromBlack();
            if (_skipped) yield break;

            float total = 0.6f;
            foreach (var l in b.lines) total += l.Length / Mathf.Max(8f, typeCharsPerSecond) + lineHoldSeconds;
            var kb = StartCoroutine(AnimateBeat(b, total));

            if (b.card && _cardText != null) _cardText.text = "";
            for (int i = 0; i < b.lines.Length; i++)
            {
                if (_skipped || _skipBeat) break;
                if (b.card) yield return RevealCardLine(b.lines[i], i);
                else yield return TypeLineSkippable(b.lines[i]);
                yield return WaitBeat(lineHoldSeconds);
            }

            StopCoroutine(kb);
            if (statusText != null) statusText.text = "";
            if (_skipped) yield break;
            yield return FadeToBlack();
        }

        void PrepareBeat(Beat b)
        {
            bool useBackdrop = !string.IsNullOrEmpty(b.backdrop);
            Texture2D bd = useBackdrop ? LoadTex(b.backdrop) : null;
            if (_backdrop != null)
            {
                _backdrop.gameObject.SetActive(bd != null);
                if (bd != null)
                {
                    _backdrop.texture = bd;
                    _backdropFit.aspectRatio = bd.height > 0 ? (float)bd.width / bd.height : 16f / 9f;
                    _backdrop.uvRect = new Rect(0f, 0f, 1f, 1f);
                    _backdrop.color = b.card ? new Color(0.3f, 0.3f, 0.38f, 1f) : new Color(0.45f, 0.45f, 0.58f, 1f);
                }
            }

            bool showPoster = !b.card && !b.portrait;
            if (poster != null)
            {
                poster.gameObject.SetActive(showPoster);
                if (showPoster)
                {
                    var tex = LoadTex(b.tex);
                    if (tex != null)
                    {
                        poster.texture = tex;
                        float aspect = tex.height > 0 ? (float)tex.width / tex.height : 16f / 9f;
                        if (_posterFit != null) _posterFit.aspectRatio = aspect;
                    }
                    SetUv(poster, b.z0, b.c0);
                }
            }

            if (_portraitBox != null)
            {
                _portraitBox.gameObject.SetActive(b.portrait);
                if (b.portrait)
                {
                    var tex = LoadTex(b.tex);
                    _portrait.texture = tex;
                    if (tex != null && tex.height > 0)
                        _portrait.GetComponent<AspectRatioFitter>().aspectRatio = (float)tex.width / tex.height;
                    _portrait.color = new Color(1f, 1f, 1f, 0f);
                }
            }

            if (_namePlate != null)
            {
                bool plate = !string.IsNullOrEmpty(b.namePlate);
                _namePlate.gameObject.SetActive(plate);
                if (plate) _namePlate.text = b.namePlate;
                _namePlate.color = new Color(0.55f, 0.95f, 1f, 0f);
            }

            if (_cardText != null)
            {
                _cardText.gameObject.SetActive(b.card);
                _cardText.text = "";
            }

            if (b.card && _backdrop != null) SetUv(_backdrop, 0.95f, new Vector2(0.5f, 0.5f));
        }

        static void SetUv(RawImage img, float zoom, Vector2 center)
        {
            if (img == null) return;
            float w = Mathf.Clamp(zoom, 0.1f, 1f);
            float x = Mathf.Clamp(center.x - w * 0.5f, 0f, 1f - w);
            float y = Mathf.Clamp(center.y - w * 0.5f, 0f, 1f - w);
            img.uvRect = new Rect(x, y, w, w);
        }

        IEnumerator AnimateBeat(Beat b, float duration)
        {
            float t = 0f;
            while (true)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / Mathf.Max(0.5f, duration));
                float s = u * u * (3f - 2f * u);
                float zoom = Mathf.Lerp(b.z0, b.z1, s);
                Vector2 c = Vector2.Lerp(b.c0, b.c1, s);

                if (b.portrait)
                {
                    if (_backdrop != null) SetUv(_backdrop, zoom, c);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.9f));
                    if (_portrait != null) _portrait.color = new Color(1f, 1f, 1f, a);
                    if (_portraitBox != null)
                        _portraitBox.anchoredPosition = new Vector2(Mathf.Lerp(-70f, 0f, a), 0f);
                    if (_namePlate != null)
                    {
                        float na = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.4f) / 0.8f));
                        _namePlate.color = new Color(0.55f, 0.95f, 1f, na);
                    }
                }
                else if (!b.card)
                {
                    SetUv(poster, zoom, c);
                }
                else if (_backdrop != null)
                {
                    SetUv(_backdrop, Mathf.Lerp(0.95f, 0.8f, s), new Vector2(0.5f, 0.5f));
                }
                yield return null;
            }
        }

        IEnumerator TypeLineSkippable(string line)
        {
            if (statusText == null)
            {
                yield return WaitBeat(0.2f);
                yield break;
            }
            statusText.text = "";
            float delay = 1f / Mathf.Max(8f, typeCharsPerSecond);
            for (int i = 1; i <= line.Length; i++)
            {
                if (_skipped || _skipBeat) yield break;
                statusText.text = line.Substring(0, i);
                yield return new WaitForSeconds(delay);
            }
        }

        IEnumerator RevealCardLine(string line, int index)
        {
            if (_cardText == null) yield break;
            string prefix = _cardText.text;
            if (index > 0) prefix += "\n";
            float delay = 1f / Mathf.Max(8f, typeCharsPerSecond * 1.6f);
            for (int i = 1; i <= line.Length; i++)
            {
                if (_skipped || _skipBeat) yield break;
                _cardText.text = prefix + line.Substring(0, i);
                yield return new WaitForSeconds(delay);
            }
            _cardText.text = prefix + line;
        }

        IEnumerator WaitBeat(float seconds)
        {
            float t = 0f;
            while (t < seconds && !_skipped && !_skipBeat)
            {
                t += Time.deltaTime;
                yield return null;
            }
        }

        // Legacy single-slide helpers kept for scenes that still drive them directly.
        IEnumerator ShowSlide(Texture2D tex, string line, float holdSeconds)
        {
            ApplyPoster(tex);
            yield return FadeFromBlack();
            if (_skipped) yield break;

            if (statusText != null)
                yield return TypeLine(line);
            else
                yield return new WaitForSeconds(0.2f);

            if (_skipped) yield break;

            float remain = Mathf.Max(0.75f, holdSeconds - (line.Length / Mathf.Max(1f, typeCharsPerSecond)));
            float t = 0f;
            while (t < remain && !_skipped)
            {
                t += Time.deltaTime;
                yield return null;
            }
        }

        void ApplyPoster(Texture2D tex)
        {
            if (poster == null || tex == null) return;
            poster.texture = tex;
            poster.gameObject.SetActive(true);
            float aspect = tex.height > 0 ? (float)tex.width / tex.height : 16f / 9f;
            if (_posterFit != null) _posterFit.aspectRatio = aspect;
        }

        IEnumerator TypeLine(string line)
        {
            statusText.text = "";
            if (string.IsNullOrEmpty(line)) yield break;
            float delay = 1f / Mathf.Max(8f, typeCharsPerSecond);
            for (int i = 1; i <= line.Length; i++)
            {
                if (_skipped) yield break;
                statusText.text = line.Substring(0, i);
                yield return new WaitForSeconds(delay);
            }
        }

        IEnumerator FadeToBlack()
        {
            if (fadeOverlay == null) yield break;
            fadeOverlay.gameObject.SetActive(true);
            yield return FadeOverlay(0f, 1f);
        }

        IEnumerator FadeFromBlack()
        {
            if (fadeOverlay == null) yield break;
            fadeOverlay.gameObject.SetActive(true);
            yield return FadeOverlay(1f, 0f);
        }

        IEnumerator FadeOverlay(float from, float to)
        {
            float t = 0f;
            var c = fadeOverlay.color;
            while (t < fadeSeconds && !_skipped)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / fadeSeconds);
                c.a = Mathf.Lerp(from, to, u);
                fadeOverlay.color = c;
                yield return null;
            }
            c.a = to;
            fadeOverlay.color = c;
        }

        public void SkipToArena()
        {
            if (_skipped) return;
            _skipped = true;
            StopAllCoroutines();
            if (statusText != null) statusText.text = "";
            SceneManager.LoadScene(arenaSceneName);
        }
    }
}
