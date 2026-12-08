using UnityEngine;

namespace Arcadium
{
    /// <summary>
    /// Body / shell contact damage. Touching Arkavrik or the flying open shell deals hearts
    /// (default 1.5). PlayerCombat i-frames prevent per-frame spam.
    /// </summary>
    public class ArkavrikContactHurt : MonoBehaviour
    {
        public float damage = 1.5f;

        void OnTriggerStay(Collider other)
        {
            Apply(other);
        }

        void OnTriggerEnter(Collider other)
        {
            Apply(other);
        }

        void Apply(Collider other)
        {
            if (damage <= 0f || other == null) return;
            var combat = other.GetComponentInParent<PlayerCombat>();
            if (combat == null) return;

            var boss = GetComponentInParent<BossController>()
                       ?? (transform.parent != null ? transform.parent.GetComponentInParent<BossController>() : null)
                       ?? FindObjectOfType<BossController>();
            if (boss != null && boss.IsDead) return;

            if (combat.ResolveIncomingAttack(damage, out float reflected) && reflected > 0f)
                boss?.ReceiveReflectedDamage(reflected);
        }
    }
}