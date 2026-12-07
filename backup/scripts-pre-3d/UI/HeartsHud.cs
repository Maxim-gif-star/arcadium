using UnityEngine;
using UnityEngine.UI;

namespace Arcadium
{
    /// <summary>
    /// Two hearts at top of screen. Empty silhouette behind; filled Image on top via fillAmount
    /// so half/full reads clearly.
    /// </summary>
    public class HeartsHud : MonoBehaviour
    {
        public PlayerHealth health;
        public Image heart1;
        public Image heart2;
        public Image heart1Empty;
        public Image heart2Empty;
        public Color fullColor = new Color(1f, 0.28f, 0.42f, 1f);
        public Color emptyColor = new Color(0.22f, 0.12f, 0.18f, 0.9f);

        void Start()
        {
            if (health == null) health = FindObjectOfType<PlayerHealth>();
            EnsureEmptyLayers();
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

        void EnsureEmptyLayers()
        {
            heart1Empty = EnsureEmptyBehind(heart1, heart1Empty, "Heart1Empty");
            heart2Empty = EnsureEmptyBehind(heart2, heart2Empty, "Heart2Empty");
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
