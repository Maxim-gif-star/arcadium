using System;
using UnityEngine;

namespace Arcadium
{
    public enum GameAction
    {
        Forward,
        Back,
        Left,
        Right,
        Jump,
        Bite,
        Curl,
        Super
    }

    /// <summary>Persistent player settings: independent music / SFX volume and rebindable controls.</summary>
    public static class GameSettings
    {
        const string MusicKey = "arc_music_volume";
        const string SfxKey = "arc_sfx_volume";
        const string KeyPrefix = "arc_key_";

        public static event Action Changed;

        static bool _loaded;
        static float _music = 1f;
        static float _sfx = 1f;
        static readonly KeyCode[] Keys = new KeyCode[8];

        public static readonly GameAction[] AllActions =
        {
            GameAction.Forward, GameAction.Back, GameAction.Left, GameAction.Right,
            GameAction.Jump, GameAction.Bite, GameAction.Curl, GameAction.Super
        };

        public static KeyCode DefaultKey(GameAction a)
        {
            switch (a)
            {
                case GameAction.Forward: return KeyCode.W;
                case GameAction.Back: return KeyCode.S;
                case GameAction.Left: return KeyCode.A;
                case GameAction.Right: return KeyCode.D;
                case GameAction.Jump: return KeyCode.Space;
                case GameAction.Bite: return KeyCode.Mouse0;
                case GameAction.Curl: return KeyCode.Mouse1;
                case GameAction.Super: return KeyCode.R;
                default: return KeyCode.R;
            }
        }

        public static string ActionLabel(GameAction a)
        {
            switch (a)
            {
                case GameAction.Forward: return "Forward";
                case GameAction.Back: return "Back";
                case GameAction.Left: return "Left";
                case GameAction.Right: return "Right";
                case GameAction.Jump: return "Jump";
                case GameAction.Bite: return "LMB Attack";
                case GameAction.Curl: return "RMB Curl Toggle";
                case GameAction.Super: return "R reset fight (optional)";
                default: return "R reset fight (optional)";
            }
        }

        static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
            _sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 1f));
            foreach (var a in AllActions)
            {
                int stored = PlayerPrefs.GetInt(KeyPrefix + a, (int)DefaultKey(a));
                Keys[(int)a] = Enum.IsDefined(typeof(KeyCode), stored) ? (KeyCode)stored : DefaultKey(a);
            }
            // One-time migrate old default Super Q -> R (fight-reset key).
            const string migrate = "arc_super_default_r_v1";
            if (PlayerPrefs.GetInt(migrate, 0) == 0)
            {
                if (Keys[(int)GameAction.Super] == KeyCode.Q)
                {
                    Keys[(int)GameAction.Super] = KeyCode.R;
                    PlayerPrefs.SetInt(KeyPrefix + GameAction.Super, (int)KeyCode.R);
                }
                PlayerPrefs.SetInt(migrate, 1);
                PlayerPrefs.Save();
            }
        }

        public static float MusicVolume
        {
            get { EnsureLoaded(); return _music; }
            set
            {
                EnsureLoaded();
                _music = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MusicKey, _music);
                Changed?.Invoke();
            }
        }

        public static float SfxVolume
        {
            get { EnsureLoaded(); return _sfx; }
            set
            {
                EnsureLoaded();
                _sfx = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(SfxKey, _sfx);
                Changed?.Invoke();
            }
        }

        public static KeyCode Get(GameAction a)
        {
            EnsureLoaded();
            return Keys[(int)a];
        }

        /// <summary>Assigns a key; if another action already uses it, the two actions swap keys.</summary>
        public static void Set(GameAction a, KeyCode key)
        {
            EnsureLoaded();
            var old = Keys[(int)a];
            foreach (var other in AllActions)
            {
                if (other != a && Keys[(int)other] == key)
                {
                    Keys[(int)other] = old;
                    PlayerPrefs.SetInt(KeyPrefix + other, (int)old);
                }
            }
            Keys[(int)a] = key;
            PlayerPrefs.SetInt(KeyPrefix + a, (int)key);
            Changed?.Invoke();
        }

        public static void ResetKeys()
        {
            EnsureLoaded();
            foreach (var a in AllActions)
            {
                Keys[(int)a] = DefaultKey(a);
                PlayerPrefs.SetInt(KeyPrefix + a, (int)DefaultKey(a));
            }
            Changed?.Invoke();
        }

        public static bool Down(GameAction a) { return Input.GetKeyDown(Get(a)); }
        public static bool Held(GameAction a) { return Input.GetKey(Get(a)); }

        /// <summary>-1 / 0 / +1 from two bound actions; arrow keys stay as a fixed alternate for movement.</summary>
        public static float Axis(GameAction negative, GameAction positive)
        {
            float v = 0f;
            if (Held(negative) || ArrowAlt(negative)) v -= 1f;
            if (Held(positive) || ArrowAlt(positive)) v += 1f;
            return v;
        }

        static bool ArrowAlt(GameAction a)
        {
            switch (a)
            {
                case GameAction.Forward: return Input.GetKey(KeyCode.UpArrow);
                case GameAction.Back: return Input.GetKey(KeyCode.DownArrow);
                case GameAction.Left: return Input.GetKey(KeyCode.LeftArrow);
                case GameAction.Right: return Input.GetKey(KeyCode.RightArrow);
                default: return false;
            }
        }

        public static string KeyLabel(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.Mouse0: return "LMB";
                case KeyCode.Mouse1: return "RMB";
                case KeyCode.Mouse2: return "MMB";
                case KeyCode.Space: return "Space";
                case KeyCode.LeftShift: return "L-Shift";
                case KeyCode.RightShift: return "R-Shift";
                case KeyCode.LeftControl: return "L-Ctrl";
                case KeyCode.RightControl: return "R-Ctrl";
                case KeyCode.LeftAlt: return "L-Alt";
                case KeyCode.RightAlt: return "R-Alt";
                case KeyCode.Tab: return "Tab";
                case KeyCode.Return: return "Enter";
                case KeyCode.UpArrow: return "Up";
                case KeyCode.DownArrow: return "Down";
                case KeyCode.LeftArrow: return "Left";
                case KeyCode.RightArrow: return "Right";
                case KeyCode.BackQuote: return "`";
                default:
                    string s = k.ToString();
                    if (s.StartsWith("Alpha")) return s.Substring(5);
                    if (s.StartsWith("Mouse")) return "Mouse " + s.Substring(5);
                    return s;
            }
        }
    }
}
