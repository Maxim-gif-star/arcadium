using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Arcadium
{
    /// <summary>
    /// Survival Waves: wave N has N Arkavriks, 90s each, 10 waves total.
    /// Unlock after first story clear. Stamp: compile-fix-v26
    /// </summary>
    public class WavesController : MonoBehaviour
    {
        public const int MaxWaves = 10;
        public const float WaveSeconds = 90f;

        public BossController templateBoss;
        public PlayerCombat player;
        public Transform hudParent;

        readonly List<BossController> _alive = new List<BossController>();
        Text _waveLabel;
        Text _timerLabel;
        int _wave = 0;
        bool _running;
        bool _done;

        public static WavesController Ensure(BossController template)
        {
            var existing = FindObjectOfType<WavesController>();
            if (existing != null)
            {
                if (existing.templateBoss == null) existing.templateBoss = template;
                return existing;
            }
            var go = new GameObject("WavesController");
            var w = go.AddComponent<WavesController>();
            w.templateBoss = template;
            return w;
        }

        public void Begin()
        {
            if (_running) return;
            if (templateBoss == null) templateBoss = FindObjectOfType<BossController>();
            if (player == null) player = FindObjectOfType<PlayerCombat>();
            if (templateBoss == null) return;

            // Story boss becomes first wave unit; strip story finale / peace.
            templateBoss.ConfigureWaveMode(true);
            BuildHud();
            _running = true;
            StartCoroutine(RunWaves());
        }

        void BuildHud()
        {
            if (_waveLabel != null) return;
            var canvas = FindObjectOfType<Canvas>();
            Transform parent = hudParent != null ? hudParent : (canvas != null ? canvas.transform : transform);

            _waveLabel = MakeHudText(parent, "WavesLabel", new Vector2(0.5f, 1f), new Vector2(0f, -18f), 28);
            _timerLabel = MakeHudText(parent, "WavesTimer", new Vector2(0.5f, 1f), new Vector2(0f, -48f), 22);
            _waveLabel.color = new Color(0.55f, 0.95f, 1f);
            _timerLabel.color = new Color(0.92f, 0.94f, 1f, 0.9f);
        }

        static Text MakeHudText(Transform parent, string name, Vector2 anchor, Vector2 pos, int size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(640f, 36f);
            rt.anchoredPosition = pos;
            var t = go.GetComponent<Text>();
            t.font = ArcFx.UiFont();
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.UpperCenter;
            t.raycastTarget = false;
            var ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.9f);
            ol.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        IEnumerator RunWaves()
        {
            _alive.Clear();
            // Wave 1 uses the scene template at center.
            PlaceBoss(templateBoss, 0, 1);
            templateBoss.BeginFightShuffled();
            _alive.Add(templateBoss);

            for (_wave = 1; _wave <= MaxWaves; _wave++)
            {
                EnsureCount(_wave);
                float left = WaveSeconds;
                while (left > 0f && !_done)
                {
                    if (_waveLabel != null)
                        _waveLabel.text = "Waves  " + _wave + " / " + MaxWaves + "   ·   Survival";
                    if (_timerLabel != null)
                        _timerLabel.text = "Next wave in  " + Mathf.CeilToInt(left) + "s   ·   Arkavriks: " + CountAlive();
                    PruneDead();
                    // Keep roster filled for this wave if some died early.
                    EnsureCount(_wave);
                    left -= Time.deltaTime;
                    yield return null;
                }
            }

            _done = true;
            if (_waveLabel != null) _waveLabel.text = "Waves complete";
            if (_timerLabel != null) _timerLabel.text = "Returning to menu…";
            yield return new WaitForSeconds(3.2f);
            AudioDirector.Instance?.SilenceHub();
            SceneManager.LoadScene("MainMenu");
        }

        void EnsureCount(int want)
        {
            PruneDead();
            while (_alive.Count < want)
            {
                int idx = _alive.Count;
                var clone = Instantiate(templateBoss.gameObject);
                clone.name = "Arkavrik_Wave_" + (idx + 1);
                var boss = clone.GetComponent<BossController>();
                boss.PrepareWaveClone();
                if (player != null) boss.player = player;
                // Strip shared UI / FX that would duplicate on clones.
                boss.finalePoster = null;
                boss.finaleLine = null;
                boss.poisonRainFx = null;
                PlaceBoss(boss, idx, want);
                boss.BeginFightShuffled();
                _alive.Add(boss);
            }
        }

        void PlaceBoss(BossController boss, int index, int total)
        {
            if (boss == null) return;
            Transform t = boss.platform != null ? boss.platform : boss.transform;
            if (total <= 1)
            {
                t.position = new Vector3(0f, t.position.y, 0f);
                return;
            }
            float ring = Mathf.Min(ColosseumBuilder.PlayRadius - 3.2f, 2.2f + total * 0.55f);
            float a = (index / (float)total) * Mathf.PI * 2f;
            Vector3 p = new Vector3(Mathf.Sin(a) * ring, t.position.y, Mathf.Cos(a) * ring);
            if (boss.platform != null)
            {
                var world = boss.platform.position;
                boss.platform.position = new Vector3(p.x, world.y, p.z);
            }
            else
            {
                boss.transform.position = p;
            }
        }

        void PruneDead()
        {
            for (int i = _alive.Count - 1; i >= 0; i--)
            {
                if (_alive[i] == null || _alive[i].IsDead)
                    _alive.RemoveAt(i);
            }
        }

        int CountAlive()
        {
            PruneDead();
            return _alive.Count;
        }
    }
}
