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
        [Tooltip("Player feet Y below which the player dies. Arena floor top is y = 0, so this is a hair under it.")]
        public float fallKillY = -0.15f;
        public float fallGraceSeconds = 0f;
        public float respawnDelay = 1.6f;
        [Tooltip("Safety: horizontal distance from the arena centre beyond which the player is respawned.")]
        public float escapeRadius = 13.2f;
        public float escapeHeight = 40f;

        public Text deathBanner;
        public GameObject deathOverlay;

        [Header("Super (bracelet) - respawn / restart ability")]
        public float superCooldown = 12f;
        public float superPulseSeconds = 0.85f;
        [Tooltip("After a death the player is brought back automatically only if Super is not pressed within this time.")]
        public float autoRespawnSeconds = 8f;

        float _superReadyAt;
        float _fallTimer;
        bool _handlingDeath;
        bool _awaitingSuper;
        bool _superRequested;
        public float SuperCooldownRemaining { get { return Mathf.Max(0f, _superReadyAt - Time.time); } }
        public bool AwaitingSuper { get { return _awaitingSuper; } }
        CharacterController _playerCc;
        Transform _playerTx;

        void Start()
        {
            AudioDirector.EnsureExists();
            ResolveRefs();
            ColosseumBuilder.UpgradeIfNeeded(transform);
            // Older serialized scenes had a deep void kill plane; always keep it tight under the floor.
            if (fallKillY < -0.3f) fallKillY = -0.15f;
            if (fallGraceSeconds > 0.1f) fallGraceSeconds = 0f;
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
            if (!PauseMenu.IsPaused && GameSettings.Down(GameAction.Super)) RequestSuper();
            if (_handlingDeath || playerHealth == null || playerHealth.IsDead) return;
            if (_playerTx == null) return;

            Vector3 pos = _playerTx.position;
            bool escaped = new Vector2(pos.x, pos.z).magnitude > escapeRadius || pos.y > escapeHeight;
            if (pos.y < fallKillY || escaped)
            {
                _fallTimer += Time.deltaTime;
                if (_fallTimer >= fallGraceSeconds)
                    playerHealth.Kill(escaped ? "escape" : "fall");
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

            float shown = 0f;
            var hands = FindObjectOfType<FpsHands>();
            if (hands != null && hands.isActiveAndEnabled)
            {
                shown = hands.deathActivationSeconds;
                yield return new WaitForSeconds(shown);
            }

            if (deathOverlay != null) deathOverlay.SetActive(true);
            if (deathBanner != null)
            {
                deathBanner.text = "YOU FELL\nPress [" + GameSettings.KeyLabel(GameSettings.Get(GameAction.Super)) + "] — SUPER: the bracelet returns you to the fight";
                deathBanner.fontSize = 38;
                deathBanner.horizontalOverflow = HorizontalWrapMode.Overflow;
                deathBanner.verticalOverflow = VerticalWrapMode.Overflow;
                deathBanner.gameObject.SetActive(true);
            }

            _awaitingSuper = true;
            _superRequested = false;
            float waited = 0f;
            while (waited < autoRespawnSeconds)
            {
                if (waited > 0.35f && _superRequested) break;
                waited += Time.deltaTime;
                yield return null;
            }
            _awaitingSuper = false;
            bool byQ = _superRequested;

            RespawnPlayer();
            if (byQ) ResetBossFight();

            if (deathBanner != null) deathBanner.gameObject.SetActive(false);
            if (deathOverlay != null) deathOverlay.SetActive(false);

            if (playerHealth != null) playerHealth.ResetHearts();
            if (playerMotor != null) playerMotor.SetControl(true);

            _fallTimer = 0f;
            _handlingDeath = false;
        }

        /// <summary>Super pressed: while dead it returns the player to the fight, while alive it pulses the bracelet and restarts at the spawn.</summary>
        public void RequestSuper()
        {
            if (playerHealth != null && playerHealth.IsDead)
            {
                if (_awaitingSuper) _superRequested = true;
                return;
            }
            if (!_handlingDeath) TrySuper();
        }

        void TrySuper()
        {
            if (playerHealth == null || playerHealth.IsDead) return;
            if (Time.time < _superReadyAt) return;
            _superReadyAt = Time.time + superCooldown;
            StartCoroutine(SuperRoutine());
        }

        IEnumerator SuperRoutine()
        {
            _handlingDeath = true;
            bool look = playerMotor != null && playerMotor.lookEnabled;
            bool move = playerMotor != null && playerMotor.moveEnabled;
            if (playerMotor != null)
            {
                playerMotor.lookEnabled = false;
                playerMotor.moveEnabled = false;
            }
            var hands = FindObjectOfType<FpsHands>();
            if (hands != null && hands.isActiveAndEnabled) hands.PlayBraceletActivation(false, superPulseSeconds);
            AudioDirector.Instance?.PlayHeartGain();
            yield return new WaitForSeconds(superPulseSeconds * 0.7f);

            RespawnPlayer();
            if (playerHealth != null) playerHealth.ResetHearts();
            ResetBossFight();
            yield return new WaitForSeconds(superPulseSeconds * 0.3f);

            if (playerMotor != null)
            {
                playerMotor.lookEnabled = look;
                playerMotor.moveEnabled = move;
            }
            _fallTimer = 0f;
            _handlingDeath = false;
        }

        void ResetBossFight()
        {
            if (boss == null) boss = FindObjectOfType<BossController>();
            if (boss != null) boss.ResetFight();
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
