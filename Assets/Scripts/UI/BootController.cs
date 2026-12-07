using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Arcadium
{
    public class BootController : MonoBehaviour
    {
        public RawImage poster;
        public Text statusText;
        public Button skipButton;
        public Button continueButton;
        public string arenaSceneName = "Arena";
        public float beatSeconds = 4.5f;
        public Texture2D introLo;
        public Texture2D confrontLo;

        void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (skipButton != null) skipButton.onClick.AddListener(SkipToArena);
            if (continueButton != null) continueButton.onClick.AddListener(SkipToArena);
        }

        void Start()
        {
            StartCoroutine(BootFlow());
        }

        IEnumerator BootFlow()
        {
            if (statusText != null) statusText.text = "Arcadium — loading…";
            if (poster != null && introLo != null)
            {
                poster.texture = introLo;
                poster.gameObject.SetActive(true);
            }

            float t = 0f;
            while (t < beatSeconds)
            {
                t += Time.deltaTime;
                if (statusText != null)
                    statusText.text = "Ежидзе… браслет… два сердца";
                yield return null;
            }

            if (poster != null && confrontLo != null)
            {
                poster.texture = confrontLo;
                if (statusText != null)
                    statusText.text = "Аркаврик, я пришел договориться";
                yield return new WaitForSeconds(Mathf.Min(3.5f, beatSeconds));
            }

            SkipToArena();
        }

        public void SkipToArena()
        {
            StopAllCoroutines();
            if (statusText != null) statusText.text = "Entering arena…";
            SceneManager.LoadScene(arenaSceneName);
        }
    }
}
