using UnityEngine;

namespace Arcadium
{
    public class BiteablePart : MonoBehaviour
    {
        public string partId = "body";
        public float damageMultiplier = 1f;
        BossController _boss;

        void Awake()
        {
            _boss = GetComponentInParent<BossController>();
        }

        public void ReceiveBite(float baseDamage)
        {
            if (_boss == null) _boss = FindObjectOfType<BossController>();
            _boss?.ReceiveBite(baseDamage * damageMultiplier, partId);
        }
    }
}
