using UnityEngine;
using UnityEngine.UI;

namespace Arcadium
{
    public class HeartsHud : MonoBehaviour
    {
        public PlayerHealth health;
        public Image heart1;
        public Image heart2;
        public Color fullColor = new Color(0.95f, 0.25f, 0.35f, 1f);
        public Color emptyColor = new Color(0.25f, 0.25f, 0.3f, 0.55f);

        void Start()
        {
            if (health == null) health = FindObjectOfType<PlayerHealth>();
            if (health != null)
            {
                health.HeartsChanged += Refresh;
                Refresh(health.Hearts);
            }
        }

        void OnDestroy()
        {
            if (health != null) health.HeartsChanged -= Refresh;
        }

        void Refresh(float hearts)
        {
            SetHeart(heart1, hearts >= 0.5f, hearts >= 1f);
            SetHeart(heart2, hearts >= 1.5f, hearts >= 2f);
        }

        void SetHeart(Image img, bool partialOrMore, bool full)
        {
            if (img == null) return;
            if (full)
            {
                img.color = fullColor;
                img.fillAmount = 1f;
            }
            else if (partialOrMore)
            {
                img.color = fullColor;
                img.fillAmount = 0.5f;
            }
            else
            {
                img.color = emptyColor;
                img.fillAmount = 1f;
            }
        }
    }
}
