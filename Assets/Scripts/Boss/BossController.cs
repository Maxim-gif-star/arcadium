using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Arcadium
{
    public class BossController : MonoBehaviour
    {
        public float maxHp = 40f;
        public float hp = 40f;
        public int wave = 1;
        public Transform platform;
        public Transform bodyBillboard;
        public PlayerCombat player;
        public GameObject slamVfx;
        public GameObject laserVfx;
        public GameObject clawVfx;
        public Text finaleLine;
        public GameObject poisonRainFx;
        public GameObject finalePoster;

        public BossHitZone cubeZone;
        public BossHitZone tailZone;
        public BossHitZone laserZone;
        public BossHitZone clawZone;

        bool _fighting;
        bool _dead;
        Coroutine _ai;

        public bool IsDead => _dead;

        void Start()
        {
            if (player == null) player = FindObjectOfType<PlayerCombat>();
            if (slamVfx != null) slamVfx.SetActive(false);
            if (laserVfx != null) laserVfx.SetActive(false);
            if (clawVfx != null) clawVfx.SetActive(false);
            if (poisonRainFx != null) poisonRainFx.SetActive(false);
            if (finalePoster != null) finalePoster.SetActive(false);
            if (finaleLine != null) finaleLine.gameObject.SetActive(false);
            hp = maxHp;
        }

        public void BeginFight()
        {
            if (_fighting || _dead) return;
            _fighting = true;
            wave = 1;
            AudioDirector.Instance?.PlayWaveMusic(1);
            _ai = StartCoroutine(FightLoop());
        }

        public void ReceiveBite(float damage, string partId)
        {
            if (_dead || !_fighting) return;
            hp -= Mathf.Max(0.1f, damage);
            EvaluateWave();
            if (hp <= 0f) Die();
        }

        public void ReceiveReflectedDamage(float damage)
        {
            if (_dead || !_fighting) return;
            hp -= Mathf.Max(0.1f, damage);
            EvaluateWave();
            if (hp <= 0f) Die();
        }

        void EvaluateWave()
        {
            float ratio = hp / maxHp;
            int next = ratio > 0.66f ? 1 : ratio > 0.33f ? 2 : 3;
            if (next != wave)
            {
                wave = next;
                AudioDirector.Instance?.PlayWaveMusic(wave);
            }
        }

        IEnumerator FightLoop()
        {
            while (!_dead && _fighting)
            {
                yield return CubeSlamAttack();
                if (_dead) yield break;
                yield return new WaitForSeconds(1.1f);

                yield return TailAttack();
                if (_dead) yield break;
                yield return new WaitForSeconds(1.0f);

                if (wave >= 2)
                {
                    yield return LaserAttack();
                    if (_dead) yield break;
                    yield return new WaitForSeconds(1.2f);
                }

                if (wave >= 3)
                {
                    yield return ClawAttack();
                    if (_dead) yield break;
                    yield return new WaitForSeconds(0.9f);
                }
            }
        }

        IEnumerator CubeSlamAttack()
        {
            // Telegraph: dip platform.
            if (platform != null)
            {
                Vector3 basePos = platform.localPosition;
                float t = 0f;
                while (t < 0.45f)
                {
                    t += Time.deltaTime;
                    platform.localPosition = basePos + Vector3.down * (0.35f * (t / 0.45f));
                    yield return null;
                }
                platform.localPosition = basePos;
            }

            AudioDirector.Instance?.PlayCubeSlam();
            if (slamVfx != null)
            {
                slamVfx.SetActive(true);
                slamVfx.transform.position = new Vector3(0f, 0.05f, 0f);
            }
            if (cubeZone != null)
            {
                cubeZone.damage = 0.5f;
                cubeZone.SetActiveWindow(true);
            }
            // Also apply radial damage if player is near center (Minos slam feel).
            TryRadialHit(0.5f, 6.5f);
            yield return new WaitForSeconds(0.35f);
            cubeZone?.SetActiveWindow(false);
            if (slamVfx != null) slamVfx.SetActive(false);
        }

        IEnumerator TailAttack()
        {
            AudioDirector.Instance?.PlayTail();
            if (tailZone != null)
            {
                tailZone.damage = 1f;
                tailZone.SetActiveWindow(true);
            }
            TryDirectionalHit(1f, 10f);
            yield return new WaitForSeconds(0.4f);
            tailZone?.SetActiveWindow(false);
        }

        IEnumerator LaserAttack()
        {
            AudioDirector.Instance?.PlayLaser();
            if (laserVfx != null)
            {
                laserVfx.SetActive(true);
                AimLaserAtPlayer();
            }
            if (laserZone != null)
            {
                laserZone.damage = 1.5f;
                laserZone.SetActiveWindow(true);
            }
            float t = 0f;
            while (t < 0.85f)
            {
                t += Time.deltaTime;
                AimLaserAtPlayer();
                yield return null;
            }
            laserZone?.SetActiveWindow(false);
            if (laserVfx != null) laserVfx.SetActive(false);
        }

        IEnumerator ClawAttack()
        {
            AudioDirector.Instance?.PlayClaw();
            if (clawVfx != null) clawVfx.SetActive(true);
            if (clawZone != null)
            {
                clawZone.damage = 1f;
                clawZone.SetActiveWindow(true);
            }
            TryDirectionalHit(1f, 8f);
            yield return new WaitForSeconds(0.35f);
            clawZone?.SetActiveWindow(false);
            if (clawVfx != null) clawVfx.SetActive(false);
        }

        void AimLaserAtPlayer()
        {
            if (laserVfx == null || player == null) return;
            Vector3 from = laserVfx.transform.position;
            Vector3 to = player.transform.position + Vector3.up * 1.0f;
            Vector3 dir = (to - from);
            laserVfx.transform.rotation = Quaternion.LookRotation(dir.normalized);
            float len = Mathf.Clamp(dir.magnitude, 2f, 18f);
            laserVfx.transform.localScale = new Vector3(0.35f, 0.35f, len);
        }

        void TryRadialHit(float damage, float radius)
        {
            if (player == null) return;
            float dist = Vector3.Distance(
                new Vector3(player.transform.position.x, 0f, player.transform.position.z),
                Vector3.zero);
            if (dist <= radius)
            {
                if (player.ResolveIncomingAttack(damage, out float reflected) && reflected > 0f)
                    ReceiveReflectedDamage(reflected);
            }
        }

        void TryDirectionalHit(float damage, float maxDist)
        {
            if (player == null) return;
            Vector3 toPlayer = player.transform.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.magnitude > maxDist) return;
            // Wide cone toward player — telegraphed melee.
            if (player.ResolveIncomingAttack(damage, out float reflected) && reflected > 0f)
                ReceiveReflectedDamage(reflected);
        }

        void Die()
        {
            if (_dead) return;
            _dead = true;
            _fighting = false;
            if (_ai != null) StopCoroutine(_ai);
            cubeZone?.SetActiveWindow(false);
            tailZone?.SetActiveWindow(false);
            laserZone?.SetActiveWindow(false);
            clawZone?.SetActiveWindow(false);
            StartCoroutine(FinaleRoutine());
        }

        IEnumerator FinaleRoutine()
        {
            AudioDirector.Instance?.StartFinaleAudio();
            if (bodyBillboard != null)
            {
                float t = 0f;
                Quaternion start = bodyBillboard.rotation;
                Quaternion end = start * Quaternion.Euler(75f, 0f, 20f);
                Vector3 startPos = bodyBillboard.position;
                Vector3 endPos = startPos + Vector3.down * 2.5f + Vector3.forward * 1.5f;
                while (t < 1.6f)
                {
                    t += Time.deltaTime;
                    float u = Mathf.SmoothStep(0f, 1f, t / 1.6f);
                    bodyBillboard.rotation = Quaternion.Slerp(start, end, u);
                    bodyBillboard.position = Vector3.Lerp(startPos, endPos, u);
                    yield return null;
                }
            }

            if (finaleLine != null)
            {
                finaleLine.text = "Прости, нас заставили";
                finaleLine.gameObject.SetActive(true);
            }
            if (poisonRainFx != null) poisonRainFx.SetActive(true);
            if (finalePoster != null) finalePoster.SetActive(true);

            var motor = player != null ? player.GetComponent<PlayerMotor>() : null;
            motor?.SetControl(true);
            yield return new WaitForSeconds(6f);
            if (finaleLine != null) finaleLine.gameObject.SetActive(false);
        }
    }
}
