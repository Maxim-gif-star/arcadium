using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Arcadium
{
    /// <summary>
    /// Combat SFX stay in Resources (small). Music / long amb beds live in StreamingAssets
    /// and load asynchronously so MainMenu/Boot cold start is not blocked by ~14 MB of BGM.
    /// </summary>
    public class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }

        [Header("Music (filled async from StreamingAssets when possible)")]
        public AudioClip wave1Music;
        public AudioClip wave2Music;
        public AudioClip wave3Music;
        public AudioClip deathCue;
        public AudioClip poisonRain;

        [Header("SFX")]
        public AudioClip cubeSlam;
        public AudioClip tailImpact;
        public AudioClip laser;
        public AudioClip clawSwipe;
        public AudioClip bite;
        public AudioClip curlReflect;
        public AudioClip heartLose;
        public AudioClip heartGain;

        AudioSource _music;
        AudioSource _sfx;
        AudioSource _amb;
        int _pendingWave = -1;
        bool _loadingMusic;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _music = gameObject.AddComponent<AudioSource>();
            _music.loop = true;
            _music.playOnAwake = false;
            _music.volume = 0.55f;

            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.loop = false;
            _sfx.playOnAwake = false;
            _sfx.volume = 0.9f;

            _amb = gameObject.AddComponent<AudioSource>();
            _amb.loop = true;
            _amb.playOnAwake = false;
            _amb.volume = 0.45f;

            TryBindSfxFromResources();
            ApplyVolumes();
            GameSettings.Changed += ApplyVolumes;
            StartCoroutine(LoadDeferredAudio());
        }

        void OnDestroy()
        {
            GameSettings.Changed -= ApplyVolumes;
        }

        const float MusicBase = 0.55f;
        const float SfxBase = 0.9f;
        const float AmbBase = 0.45f;

        public float MusicSourceVolume { get { return _music != null ? _music.volume : -1f; } }
        public float SfxSourceVolume { get { return _sfx != null ? _sfx.volume : -1f; } }
        public float AmbientSourceVolume { get { return _amb != null ? _amb.volume : -1f; } }
        public bool MusicPlaying { get { return _music != null && _music.isPlaying; } }

        public void StopAmbient()
        {
            if (_amb != null) _amb.Stop();
        }

        /// <summary>
        /// Hub / MainMenu after a fight: kill music, poison-rain amb, and any leftover bed/hiss.
        /// Settings UI clicks still use PlaySfx / PlayUiClick. Stamp: slice-waves-peace-v25
        /// </summary>
        public void SilenceHub()
        {
            _pendingWave = -1;
            if (_music != null)
            {
                _music.Stop();
                _music.clip = null;
            }
            if (_amb != null)
            {
                _amb.Stop();
                _amb.clip = null;
            }
        }

        /// <summary>Short UI click for menu buttons (reuses bite click as the settings click).</summary>
        public void PlayUiClick() => PlaySfx(bite, 0.45f);

        public void ApplyVolumes()
        {
            if (_music != null) _music.volume = MusicBase * GameSettings.MusicVolume;
            if (_sfx != null) _sfx.volume = SfxBase * GameSettings.SfxVolume;
            if (_amb != null) _amb.volume = AmbBase * GameSettings.SfxVolume;
        }

        void TryBindSfxFromResources()
        {
            // Keep only short combat/UI clips in Resources so the first WebGL payload stays lean.
            if (cubeSlam == null) cubeSlam = Resources.Load<AudioClip>("sfx_boss_cube_slam");
            if (tailImpact == null) tailImpact = Resources.Load<AudioClip>("sfx_boss_tail_impact");
            if (laser == null) laser = Resources.Load<AudioClip>("sfx_boss_laser");
            if (clawSwipe == null) clawSwipe = Resources.Load<AudioClip>("sfx_boss_claw_swipe");
            if (bite == null) bite = Resources.Load<AudioClip>("sfx_player_bite");
            if (curlReflect == null) curlReflect = Resources.Load<AudioClip>("sfx_player_curl_reflect");
            if (heartLose == null) heartLose = Resources.Load<AudioClip>("sfx_ui_heart_lose");
            if (heartGain == null) heartGain = Resources.Load<AudioClip>("sfx_ui_heart_gain");

            // Fallback: if StreamingAssets copy is missing, still pick up legacy Resources music.
            if (wave1Music == null) wave1Music = Resources.Load<AudioClip>("bgm_wave1");
            if (wave2Music == null) wave2Music = Resources.Load<AudioClip>("bgm_wave2");
            if (wave3Music == null) wave3Music = Resources.Load<AudioClip>("bgm_wave3");
            if (poisonRain == null) poisonRain = Resources.Load<AudioClip>("amb_poison_rain_loop");
            if (deathCue == null) deathCue = Resources.Load<AudioClip>("mus_cue_arkavrik_death_bed");
        }

        IEnumerator LoadDeferredAudio()
        {
            if (_loadingMusic) yield break;
            _loadingMusic = true;

            yield return LoadClip("audio/bgm_wave1.mp3", AudioType.MPEG, c => wave1Music = c ?? wave1Music);
            if (_pendingWave == 1) PlayWaveMusic(1);

            yield return LoadClip("audio/bgm_wave2.mp3", AudioType.MPEG, c => wave2Music = c ?? wave2Music);
            if (_pendingWave == 2) PlayWaveMusic(2);

            yield return LoadClip("audio/bgm_wave3.ogg", AudioType.OGGVORBIS, c => wave3Music = c ?? wave3Music);
            if (_pendingWave == 3) PlayWaveMusic(3);

            yield return LoadClip("audio/amb_poison_rain_loop.wav", AudioType.WAV, c => poisonRain = c ?? poisonRain);
            yield return LoadClip("audio/mus_cue_arkavrik_death_bed.wav", AudioType.WAV, c => deathCue = c ?? deathCue);

            _loadingMusic = false;
            if (_pendingWave > 0) PlayWaveMusic(_pendingWave);
        }

        IEnumerator LoadClip(string relativePath, AudioType type, System.Action<AudioClip> assign)
        {
            string path = Path.Combine(Application.streamingAssetsPath, relativePath);
#if UNITY_EDITOR || UNITY_STANDALONE
            if (!File.Exists(path)) yield break;
#endif
            // Uri.AbsoluteUri encodes non-ASCII path segments (project folder may be non-English).
            string url = path.Contains("://") ? path : new System.Uri(path).AbsoluteUri;
            using (var req = UnityWebRequestMultimedia.GetAudioClip(url, type))
            {
                // streamAudio=false: MPEG/OGG stream mode often fails silently on Windows / WebGL.
                ((DownloadHandlerAudioClip)req.downloadHandler).streamAudio = false;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[AudioDirector] Deferred load failed: " + relativePath + " - " + req.error);
                    yield break;
                }
                var clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip != null)
                {
                    clip.name = Path.GetFileNameWithoutExtension(relativePath);
                    assign(clip);
                }
            }
        }

        /// <summary>
        /// Fight BGM from StreamingAssets (project pack: menacing-otherworld / 9th-circle / heavy-boss).
        /// Forces load + play so the arena never stays silent after cold start.
        /// </summary>
        public void EnsureFightMusic(int wave)
        {
            _pendingWave = wave;
            if (!_loadingMusic && wave1Music == null && wave2Music == null && wave3Music == null)
                StartCoroutine(LoadDeferredAudio());
            PlayWaveMusic(wave);
        }

        public void PlayWaveMusic(int wave)
        {
            _pendingWave = wave;
            AudioClip clip = wave switch
            {
                2 => wave2Music != null ? wave2Music : wave1Music,
                3 => wave3Music != null ? wave3Music : (wave2Music != null ? wave2Music : wave1Music),
                _ => wave1Music
            };
            if (clip == null)
            {
                Debug.Log("[AudioDirector] Wave " + wave + " music not ready yet - will play when loaded.");
                return;
            }
            if (_music.clip == clip && _music.isPlaying) return;
            _music.clip = clip;
            _music.loop = true;
            _music.volume = MusicBase * GameSettings.MusicVolume;
            _music.Play();
            Debug.Log("[AudioDirector] Playing fight BGM wave " + wave + " (" + clip.name + ")");
        }

        public void StopMusic()
        {
            _music.Stop();
        }

        public void PlaySfx(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null) return;
            _sfx.PlayOneShot(clip, volumeScale);
        }

        public void PlayCubeSlam() => PlaySfx(cubeSlam);
        public void PlayTail() => PlaySfx(tailImpact);
        public void PlayLaser() => PlaySfx(laser);
        public void PlayClaw() => PlaySfx(clawSwipe);
        public void PlayBite() => PlaySfx(bite);
        public void PlayCurl() => PlaySfx(curlReflect);
        public void PlayHeartLose() => PlaySfx(heartLose);
        public void PlayHeartGain() => PlaySfx(heartGain);

        public void StartFinaleAudio()
        {
            StopMusic();
            if (deathCue != null) PlaySfx(deathCue, 0.85f);
            // Do not start poison-rain amb bed — it leaked into MainMenu as white noise / hiss.
            StopAmbient();
        }

        public static void EnsureExists()
        {
            if (Instance != null) return;
            var go = new GameObject("AudioDirector");
            go.AddComponent<AudioDirector>();
        }
    }
}
