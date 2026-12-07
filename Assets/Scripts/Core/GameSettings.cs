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
                default: return KeyCode.Q;
            }
        }

        public static string ActionLabel(GameAction a)
        {
            switch (a)
            {
                case GameAction.Forward: return "Вперёд";
                case GameAction.Back: return "Назад";
                case GameAction.Left: return "Влево";
                case GameAction.Right: return "Вправо";
                case GameAction.Jump: return "Прыжок (двойной)";
                case GameAction.Bite: return "Атака когтями / укус";
                case GameAction.Curl: return "Свернуться (отражение)";
                default: return "СУПЕР (браслет)";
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
                case KeyCode.Mouse0: return "ЛКМ";
                case KeyCode.Mouse1: return "ПКМ";
                case KeyCode.Mouse2: return "СКМ";
                case KeyCode.Space: return "Пробел";
                case KeyCode.LeftShift: return "Shift (лев.)";
                case KeyCode.RightShift: return "Shift (прав.)";
                case KeyCode.LeftControl: return "Ctrl (лев.)";
                case KeyCode.RightControl: return "Ctrl (прав.)";
                case KeyCode.LeftAlt: return "Alt (лев.)";
                case KeyCode.RightAlt: return "Alt (прав.)";
                case KeyCode.Tab: return "Tab";
                case KeyCode.Return: return "Enter";
                case KeyCode.UpArrow: return "Стрелка вверх";
                case KeyCode.DownArrow: return "Стрелка вниз";
                case KeyCode.LeftArrow: return "Стрелка влево";
                case KeyCode.RightArrow: return "Стрелка вправо";
                case KeyCode.BackQuote: return "`";
                default:
                    string s = k.ToString();
                    if (s.StartsWith("Alpha")) return s.Substring(5);
                    if (s.StartsWith("Mouse")) return "Мышь " + s.Substring(5);
                    return s;
            }
        }
    }
}
