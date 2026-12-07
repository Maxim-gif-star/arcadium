using UnityEngine;

namespace Arcadium
{
    public class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }

        [Header("Music")]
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

            TryBindFromResources();
        }

        void TryBindFromResources()
        {
            if (wave1Music == null) wave1Music = Resources.Load<AudioClip>("bgm_wave1");
            if (wave2Music == null) wave2Music = Resources.Load<AudioClip>("bgm_wave2");
            if (wave3Music == null) wave3Music = Resources.Load<AudioClip>("bgm_wave3");
            if (cubeSlam == null) cubeSlam = Resources.Load<AudioClip>("sfx_boss_cube_slam");
            if (tailImpact == null) tailImpact = Resources.Load<AudioClip>("sfx_boss_tail_impact");
            if (laser == null) laser = Resources.Load<AudioClip>("sfx_boss_laser");
            if (clawSwipe == null) clawSwipe = Resources.Load<AudioClip>("sfx_boss_claw_swipe");
            if (bite == null) bite = Resources.Load<AudioClip>("sfx_player_bite");
            if (curlReflect == null) curlReflect = Resources.Load<AudioClip>("sfx_player_curl_reflect");
            if (heartLose == null) heartLose = Resources.Load<AudioClip>("sfx_ui_heart_lose");
            if (heartGain == null) heartGain = Resources.Load<AudioClip>("sfx_ui_heart_gain");
            if (poisonRain == null) poisonRain = Resources.Load<AudioClip>("amb_poison_rain_loop");
            if (deathCue == null) deathCue = Resources.Load<AudioClip>("mus_cue_arkavrik_death_bed");
        }

        public void PlayWaveMusic(int wave)
        {
            AudioClip clip = wave switch
            {
                2 => wave2Music != null ? wave2Music : wave1Music,
                3 => wave3Music != null ? wave3Music : wave2Music,
                _ => wave1Music
            };
            if (clip == null) return;
            if (_music.clip == clip && _music.isPlaying) return;
            _music.clip = clip;
            _music.Play();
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
            if (poisonRain != null)
            {
                _amb.clip = poisonRain;
                _amb.Play();
            }
        }

        public static void EnsureExists()
        {
            if (Instance != null) return;
            var go = new GameObject("AudioDirector");
            go.AddComponent<AudioDirector>();
        }
    }
}
