using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Arcadium
{
    public class ArenaDirector : MonoBehaviour
    {
        public BossController boss;
        public PlayerHealth playerHealth;
        public PlayerMotor playerMotor;
        public Transform playerSpawn;
        public float autoStartDelay = 1.25f;
        public float fallKillY = -6f;
        public float fallGraceSeconds = 0.35f;
        public float respawnDelay = 1.6f;

        public Text deathBanner;
        public GameObject deathOverlay;

        float _fallTimer;
        bool _handlingDeath;
        CharacterController _playerCc;
        Transform _playerTx;

        void Start()
        {
            AudioDirector.EnsureExists();
            ResolveRefs();
            if (playerHealth != null)
            {
                playerHealth.ResetHearts();
                playerHealth.Died += OnPlayerDied;
            }
            if (playerMotor != null) playerMotor.SetControl(true);
            if (deathBanner != null) deathBanner.gameObject.SetActive(false);
            if (deathOverlay != null) deathOverlay.SetActive(false);
            Invoke(nameof(StartFight), autoStartDelay);
        }

        void OnDestroy()
        {
            if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
        }

        void ResolveRefs()
        {
            if (boss == null) boss = FindObjectOfType<BossController>();
            if (playerHealth == null) playerHealth = FindObjectOfType<PlayerHealth>();
            if (playerMotor == null) playerMotor = FindObjectOfType<PlayerMotor>();
            if (playerSpawn == null)
            {
                var spawnGo = GameObject.Find("PlayerSpawn");
                if (spawnGo != null) playerSpawn = spawnGo.transform;
            }
            if (playerHealth != null)
            {
                _playerTx = playerHealth.transform;
                _playerCc = playerHealth.GetComponent<CharacterController>();
            }
        }

        void Update()
        {
            if (_handlingDeath || playerHealth == null || playerHealth.IsDead) return;
            if (_playerTx == null) return;

            if (_playerTx.position.y < fallKillY)
            {
                _fallTimer += Time.deltaTime;
                if (_fallTimer >= fallGraceSeconds)
                    playerHealth.Kill("fall");
            }
            else
            {
                _fallTimer = 0f;
            }
        }

        void StartFight()
        {
            if (boss == null) boss = FindObjectOfType<BossController>();
            boss?.BeginFight();
        }

        void OnPlayerDied()
        {
            if (_handlingDeath) return;
            StartCoroutine(DeathRespawnRoutine());
        }

        IEnumerator DeathRespawnRoutine()
        {
            _handlingDeath = true;
            if (playerMotor != null) playerMotor.SetControl(false);

            if (deathOverlay != null) deathOverlay.SetActive(true);
            if (deathBanner != null)
            {
                deathBanner.text = "You died";
                deathBanner.gameObject.SetActive(true);
            }

            yield return new WaitForSeconds(respawnDelay);

            RespawnPlayer();

            if (deathBanner != null) deathBanner.gameObject.SetActive(false);
            if (deathOverlay != null) deathOverlay.SetActive(false);

            if (playerHealth != null) playerHealth.ResetHearts();
            if (playerMotor != null) playerMotor.SetControl(true);

            _fallTimer = 0f;
            _handlingDeath = false;
        }

        void RespawnPlayer()
        {
            Vector3 pos = playerSpawn != null
                ? playerSpawn.position
                : new Vector3(0f, 1.15f, -8f);

            if (_playerCc != null) _playerCc.enabled = false;
            if (_playerTx != null)
            {
                _playerTx.position = pos;
                _playerTx.rotation = Quaternion.identity;
            }
            if (_playerCc != null) _playerCc.enabled = true;
            playerMotor?.ResetLook();
        }
    }
}
