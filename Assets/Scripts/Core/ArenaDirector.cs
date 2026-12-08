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

        [Header("Super (bracelet) - optional mid-fight reset (R)")]
        public float superCooldown = 12f;
        public float superPulseSeconds = 0.85f;
        [Tooltip("Unused: natural death auto-returns without a keypress.")]
        public float autoRespawnSeconds = 0.5f;

        float _superReadyAt;
        float _fallTimer;
        bool _handlingDeath;
        bool _awaitingSuper;
        public float SuperCooldownRemaining { get { return Mathf.Max(0f, _superReadyAt - Time.time); } }
        public bool AwaitingSuper { get { return _awaitingSuper; } }
        CharacterController _playerCc;
        Transform _playerTx;

        void Start()
        {
            AudioDirector.EnsureExists();
            ResolveRefs();
            ColosseumBuilder.UpgradeIfNeeded(transform);
            ColosseumBuilder.EnsureThickFloor(transform);
            var colo = transform.Find("Colosseum");
            if (colo != null) ColosseumBuilder.EnsureColumnColliders(colo);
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
            // Fight-reset / Super (default R). Blocked after boss finale / menu return.
            if (!PauseMenu.IsPaused && GameSettings.Down(GameAction.Super))
            {
                if (boss == null) boss = FindObjectOfType<BossController>();
                if (boss == null || !boss.IsDead)
                    RequestSuper();
            }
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
            if (GameProgress.PendingMode == GameProgress.Mode.Waves)
            {
                var waves = WavesController.Ensure(boss);
                waves.player = FindObjectOfType<PlayerCombat>();
                waves.Begin();
                // Consume so a later Super/reset does not re-enter waves by accident mid-story.
                GameProgress.PendingMode = GameProgress.Mode.Story;
                return;
            }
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
            _awaitingSuper = false;
            if (playerMotor != null) playerMotor.SetControl(false);

            // Brief death beat (hands / bracelet FX), then auto-return - no keypress required.
            var hands = FindObjectOfType<FpsHands>();
            if (hands != null && hands.isActiveAndEnabled && hands.deathActivationSeconds > 0f)
                yield return new WaitForSeconds(hands.deathActivationSeconds);
            else
                yield return new WaitForSeconds(0.55f);

            if (deathOverlay != null) deathOverlay.SetActive(true);
            if (deathBanner != null)
            {
                deathBanner.text = "YOU FELL\nReturning to the fight...";
                deathBanner.fontSize = 38;
                deathBanner.horizontalOverflow = HorizontalWrapMode.Overflow;
                deathBanner.verticalOverflow = VerticalWrapMode.Overflow;
                deathBanner.gameObject.SetActive(true);
            }

            yield return new WaitForSeconds(0.45f);

            RespawnPlayer();
            if (playerHealth != null) playerHealth.ResetHearts();
            // Natural death always restarts the encounter (R is only for optional mid-fight reset).
            ResetBossFight();

            if (deathBanner != null) deathBanner.gameObject.SetActive(false);
            if (deathOverlay != null) deathOverlay.SetActive(false);

            if (playerMotor != null) playerMotor.SetControl(true);

            _fallTimer = 0f;
            _handlingDeath = false;
        }

        /// <summary>
        /// Mid-fight optional reset (default R). After natural death, respawn is automatic - no key needed.
        /// Blocked once the boss finale has started.
        /// </summary>
        public void RequestSuper()
        {
            if (boss == null) boss = FindObjectOfType<BossController>();
            if (boss != null && boss.IsDead) return;
            // Death path auto-restarts; ignore Super while the death routine is running.
            if (playerHealth != null && playerHealth.IsDead) return;
            if (!_handlingDeath) TrySuper();
        }

        void TrySuper()
        {
            if (boss != null && boss.IsDead) return;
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
