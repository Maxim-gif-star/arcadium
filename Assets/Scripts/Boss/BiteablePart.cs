using UnityEngine;

namespace Arcadium
{
    /// <summary>Paw/bite hit target on boss parts or arena snakes. Stamp: combat-snake-reflect-crush-v24</summary>
    public class BiteablePart : MonoBehaviour
    {
        public string partId = "body";
        public float damageMultiplier = 1f;
        BossController _boss;
        ArenaSnake _snake;

        void Awake()
        {
            _snake = GetComponentInParent<ArenaSnake>();
            if (_snake == null) _boss = GetComponentInParent<BossController>();
        }

        public void ReceiveBite(float baseDamage)
        {
            float dmg = baseDamage * damageMultiplier;
            if (_snake == null) _snake = GetComponentInParent<ArenaSnake>();
            if (_snake != null)
            {
                _snake.TakeDamage(dmg);
                return;
            }
            if (_boss == null) _boss = GetComponentInParent<BossController>() ?? FindObjectOfType<BossController>();
            _boss?.ReceiveBite(dmg, partId);
        }
    }
}
