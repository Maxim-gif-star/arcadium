using UnityEngine;
using UnityEngine.UI;

namespace Arcadium
{
    /// <summary>
    /// Two hearts at top of screen plus a numeric HP readout. Empty silhouette behind; filled Image on top via
    /// fillAmount so half/full reads clearly. Both update live from PlayerHealth.HeartsChanged.
    /// </summary>
    public class HeartsHud : MonoBehaviour
    {
        public PlayerHealth health;
        public Image heart1;
        public Image heart2;
        public Image heart1Empty;
        public Image heart2Empty;
        public Text hpText;
        public Color fullColor = new Color(1f, 0.28f, 0.42f, 1f);
        public Color emptyColor = new Color(0.22f, 0.12f, 0.18f, 0.9f);

        void Start()
        {
            if (health == null) health = FindObjectOfType<PlayerHealth>();
            EnsureEmptyLayers();
            EnsureHpText();
            if (health != null)
            {
                health.HeartsChanged += Refresh;
                Refresh(health.Hearts);
            }
            else
            {
                Refresh(PlayerHealth.MaxHearts);
            }
        }

        void OnDestroy()
        {
            if (health != null) health.HeartsChanged -= Refresh;
        }

        void Update()
        {
            // Safety net: if any code path changes hearts without raising the event, the number still follows.
            if (health != null && hpText != null)
                hpText.text = Format(health.Hearts);
        }

        void EnsureEmptyLayers()
        {
            heart1Empty = EnsureEmptyBehind(heart1, heart1Empty, "Heart1Empty");
            heart2Empty = EnsureEmptyBehind(heart2, heart2Empty, "Heart2Empty");
        }

        void EnsureHpText()
        {
            if (hpText != null) return;
            if (heart1 == null) return;

            var go = new GameObject("HpText", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(heart1.transform.parent, false);
            var rt = go.GetComponent<RectTransform>();
            var src = heart1.rectTransform;
            rt.anchorMin = new Vector2(0.105f, 0.93f);
            rt.anchorMax = new Vector2(0.105f, 0.93f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(260f, 40f);
            rt.anchoredPosition = new Vector2(0f, -src.sizeDelta.y * 0.5f - 4f);

            hpText = go.GetComponent<Text>();
            hpText.font = ArcFx.UiFont();
            hpText.fontSize = 30;
            hpText.fontStyle = FontStyle.Bold;
            hpText.alignment = TextAnchor.UpperCenter;
            hpText.color = new Color(1f, 0.85f, 0.9f);
            hpText.horizontalOverflow = HorizontalWrapMode.Overflow;
            hpText.verticalOverflow = VerticalWrapMode.Overflow;
            hpText.raycastTarget = false;
            var ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.9f);
            ol.effectDistance = new Vector2(2f, -2f);
        }

        static string Format(float hearts)
        {
            return "HP " + hearts.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
                   + " / " + PlayerHealth.MaxHearts.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        }

        static Image EnsureEmptyBehind(Image filled, Image existing, string name)
        {
            if (filled == null) return existing;
            if (existing != null) return existing;

            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(filled.transform.parent, false);
            go.transform.SetSiblingIndex(filled.transform.GetSiblingIndex());
            var rt = go.GetComponent<RectTransform>();
            var src = filled.rectTransform;
            rt.anchorMin = src.anchorMin;
            rt.anchorMax = src.anchorMax;
            rt.pivot = src.pivot;
            rt.sizeDelta = src.sizeDelta;
            rt.anchoredPosition = src.anchoredPosition;

            var img = go.GetComponent<Image>();
            img.sprite = filled.sprite;
            img.preserveAspect = true;
            img.type = Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        void Refresh(float hearts)
        {
            SetHeart(heart1, heart1Empty, Mathf.Clamp01(hearts));
            SetHeart(heart2, heart2Empty, Mathf.Clamp01(hearts - 1f));
            if (hpText != null) hpText.text = Format(hearts);
        }

        void SetHeart(Image filled, Image empty, float fill01)
        {
            fill01 = Mathf.Clamp01(Mathf.Round(fill01 * 2f) / 2f); // 0, 0.5, 1

            if (empty != null)
            {
                empty.color = emptyColor;
                empty.enabled = true;
            }

            if (filled == null) return;
            filled.type = Image.Type.Filled;
            filled.fillMethod = Image.FillMethod.Horizontal;
            filled.fillOrigin = (int)Image.OriginHorizontal.Left;
            filled.preserveAspect = true;
            filled.color = fullColor;
            filled.fillAmount = fill01;
            filled.enabled = fill01 > 0.01f;
        }
    }
}
