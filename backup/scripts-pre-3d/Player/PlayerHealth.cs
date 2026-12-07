using System;
using UnityEngine;

namespace Arcadium
{
    public class PlayerHealth : MonoBehaviour
    {
        public const float MaxHearts = 2f;

        [SerializeField] float hearts = MaxHearts;
        public float Hearts => hearts;
        public bool IsDead => hearts <= 0f;

        public event Action<float> HeartsChanged;
        public event Action Died;

        bool _deathRaised;

        public void ResetHearts()
        {
            hearts = MaxHearts;
            _deathRaised = false;
            HeartsChanged?.Invoke(hearts);
        }

        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f) return;
            // Snap to half-heart steps for readable HUD.
            float stepped = Mathf.Ceil(amount * 2f) / 2f;
            hearts = Mathf.Max(0f, hearts - stepped);
            // Quantize remaining to 0.5 grid.
            hearts = Mathf.Round(hearts * 2f) / 2f;
            HeartsChanged?.Invoke(hearts);
            AudioDirector.Instance?.PlayHeartLose();
            if (hearts <= 0f) RaiseDeath();
        }

        /// <summary>Instant kill (fall out of world, etc.).</summary>
        public void Kill(string reason = null)
        {
            if (IsDead && _deathRaised) return;
            hearts = 0f;
            HeartsChanged?.Invoke(hearts);
            AudioDirector.Instance?.PlayHeartLose();
            RaiseDeath();
        }

        void RaiseDeath()
        {
            if (_deathRaised) return;
            _deathRaised = true;
            Died?.Invoke();
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            float before = hearts;
            float stepped = Mathf.Ceil(amount * 2f) / 2f;
            hearts = Mathf.Min(MaxHearts, hearts + stepped);
            hearts = Mathf.Round(hearts * 2f) / 2f;
            if (hearts > before)
            {
                HeartsChanged?.Invoke(hearts);
                AudioDirector.Instance?.PlayHeartGain();
            }
        }
    }
}
