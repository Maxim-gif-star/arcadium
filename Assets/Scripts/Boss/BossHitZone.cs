using UnityEngine;

namespace Arcadium
{
    public enum BossAttackKind
    {
        CubeSlam,
        Tail,
        Laser,
        Claw
    }

    public class BossHitZone : MonoBehaviour
    {
        public BossAttackKind kind;
        public float damage = 0.5f;
        public bool active;

        Collider _col;

        void Awake()
        {
            _col = GetComponent<Collider>();
            if (_col != null)
            {
                _col.isTrigger = true;
                _col.enabled = false;
            }
            active = false;
        }

        public void SetActiveWindow(bool on)
        {
            active = on;
            if (_col != null) _col.enabled = on;
        }

        void OnTriggerEnter(Collider other)
        {
            if (!active) return;
            var combat = other.GetComponentInParent<PlayerCombat>();
            if (combat == null) return;

            if (combat.ResolveIncomingAttack(damage, out float reflected) && reflected > 0f)
            {
                var boss = FindObjectOfType<BossController>();
                boss?.ReceiveReflectedDamage(reflected);
            }

            // One-shot window after contact for slam/tail readability.
            if (kind == BossAttackKind.CubeSlam || kind == BossAttackKind.Tail || kind == BossAttackKind.Claw)
                SetActiveWindow(false);
        }
    }
}
