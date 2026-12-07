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

        public void ResetHearts()
        {
            hearts = MaxHearts;
            HeartsChanged?.Invoke(hearts);
        }

        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f) return;
            hearts = Mathf.Max(0f, hearts - amount);
            HeartsChanged?.Invoke(hearts);
            AudioDirector.Instance?.PlayHeartLose();
            if (IsDead) Died?.Invoke();
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            float before = hearts;
            hearts = Mathf.Min(MaxHearts, hearts + amount);
            if (hearts > before)
            {
                HeartsChanged?.Invoke(hearts);
                AudioDirector.Instance?.PlayHeartGain();
            }
        }
    }
}
