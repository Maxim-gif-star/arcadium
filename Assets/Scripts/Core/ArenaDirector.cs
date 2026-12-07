using UnityEngine;

namespace Arcadium
{
    public class ArenaDirector : MonoBehaviour
    {
        public BossController boss;
        public PlayerHealth playerHealth;
        public PlayerMotor playerMotor;
        public float autoStartDelay = 1.25f;

        void Start()
        {
            AudioDirector.EnsureExists();
            if (playerHealth != null) playerHealth.ResetHearts();
            if (playerMotor != null) playerMotor.SetControl(true);
            Invoke(nameof(StartFight), autoStartDelay);
        }

        void StartFight()
        {
            if (boss == null) boss = FindObjectOfType<BossController>();
            boss?.BeginFight();
        }
    }
}
