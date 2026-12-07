using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Arcadium
{
    public class BootController : MonoBehaviour
    {
        public RawImage poster;
        public Text statusText;
        public Button skipButton;
        public Button continueButton;
        public Image fadeOverlay;
        public string arenaSceneName = "Arena";
        public float beatSeconds = 4.8f;
        public float typeCharsPerSecond = 28f;
        public float fadeSeconds = 0.55f;
        public Texture2D introLo;
        public Texture2D confrontLo;

        bool _skipped;
        AspectRatioFitter _posterFit;

        void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EnsureUiChrome();
            if (skipButton != null) skipButton.onClick.AddListener(SkipToArena);
            if (continueButton != null) continueButton.onClick.AddListener(SkipToArena);
        }

        void Start()
        {
            StartCoroutine(BootFlow());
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
        }

        IEnumerator BootFlow()
        {
            if (introLo == null) introLo = Resources.Load<Texture2D>("intro_lo");
            if (confrontLo == null) confrontLo = Resources.Load<Texture2D>("confront_lo");

            yield return ShowSlide(introLo, "Ежидзе… браслет… два сердца", beatSeconds);
            if (_skipped) yield break;

            if (confrontLo != null)
            {
                yield return FadeToBlack();
                if (_skipped) yield break;
                yield return ShowSlide(confrontLo, "Аркаврик, я пришел договориться",
                    Mathf.Min(3.8f, beatSeconds));
                if (_skipped) yield break;
                yield return FadeToBlack();
            }

            if (!_skipped) SkipToArena();
        }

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
