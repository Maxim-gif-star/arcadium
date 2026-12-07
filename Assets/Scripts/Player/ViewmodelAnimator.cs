using System.Collections;
using UnityEngine;

namespace Arcadium
{
    /// <summary>
    /// Ezhidze stays a 2D sprite/billboard viewmodel; this adds a bite lunge and a claw swipe to it.
    /// </summary>
    public class ViewmodelAnimator : MonoBehaviour
    {
        public GameObject slashFx;
        public float biteSeconds = 0.34f;
        public float clawSeconds = 0.34f;

        Vector3 _p0;
        Quaternion _r0;
        Vector3 _s0;
        bool _cached;
        bool _playing;
        Coroutine _co;

        void Awake()
        {
            Cache();
        }

        void Cache()
        {
            if (_cached) return;
            _p0 = transform.localPosition;
            _r0 = transform.localRotation;
            _s0 = transform.localScale;
            _cached = true;
        }

        void OnDisable()
        {
            if (!_cached) return;
            _playing = false;
            _co = null;
            transform.localPosition = _p0;
            transform.localRotation = _r0;
            transform.localScale = _s0;
            if (slashFx != null) slashFx.SetActive(false);
        }

        void LateUpdate()
        {
            if (_playing || !_cached) return;
            float t = Time.time;
            transform.localPosition = _p0 + new Vector3(Mathf.Sin(t * 1.3f) * 0.004f, Mathf.Sin(t * 1.9f) * 0.006f, 0f);
        }

        public void PlayBite()
        {
            Begin(BiteRoutine());
        }

        public void PlayClaw()
        {
            Begin(ClawRoutine());
        }

        void Begin(IEnumerator routine)
        {
            if (!isActiveAndEnabled) return;
            Cache();
            if (_co != null) StopCoroutine(_co);
            _co = StartCoroutine(routine);
        }

        IEnumerator BiteRoutine()
        {
            _playing = true;
            float t = 0f;
            while (t < biteSeconds)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / biteSeconds);
                float k = u < 0.28f
                    ? Mathf.SmoothStep(0f, 1f, u / 0.28f)
                    : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.28f) / 0.72f);
                transform.localPosition = _p0 + new Vector3(-0.04f * k, 0.07f * k, 0.4f * k);
                transform.localRotation = _r0 * Quaternion.Euler(-12f * k, 0f, 7f * k);
                transform.localScale = _s0 * (1f + 0.25f * k);
                yield return null;
            }
            Restore();
        }

        IEnumerator ClawRoutine()
        {
            _playing = true;
            float t = 0f;
            if (slashFx != null) slashFx.SetActive(false);
            while (t < clawSeconds)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / clawSeconds);
                float sweep = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.45f));
                float back = u > 0.45f ? Mathf.SmoothStep(0f, 1f, (u - 0.45f) / 0.55f) : 0f;
                float k = sweep * (1f - back);

                float roll = Mathf.Lerp(-40f, 45f, sweep) * (1f - back);
                float x = Mathf.Lerp(-0.2f, 0.24f, sweep) * (1f - back);
                float y = Mathf.Lerp(0.14f, -0.1f, sweep) * (1f - back);
                float z = 0.25f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u / 0.45f)) * (1f - back);

                transform.localPosition = _p0 + new Vector3(x, y, z);
                transform.localRotation = _r0 * Quaternion.Euler(0f, 0f, roll);
                transform.localScale = _s0 * (1f + 0.12f * k);

                if (slashFx != null)
                {
                    bool on = u > 0.1f && u < 0.62f;
                    if (slashFx.activeSelf != on) slashFx.SetActive(on);
                    if (on)
                    {
                        float su = Mathf.InverseLerp(0.1f, 0.62f, u);
                        slashFx.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-35f, 35f, su));
                        slashFx.transform.localScale = new Vector3(1.4f, 1.1f, 1f) * Mathf.Lerp(0.8f, 1.2f, su);
                    }
                }
                yield return null;
            }
            if (slashFx != null) slashFx.SetActive(false);
            Restore();
        }

        void Restore()
        {
            transform.localPosition = _p0;
            transform.localRotation = _r0;
            transform.localScale = _s0;
            _playing = false;
        }
    }
}
