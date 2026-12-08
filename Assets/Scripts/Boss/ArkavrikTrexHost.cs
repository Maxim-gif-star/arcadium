using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Arcadium
{
    /// <summary>
    /// Quaternius CC0 T-Rex (same model Character Forge / SUYASH embeds): purple + cyan Arkavrik look,
    /// skeletal Idle/Attack/Death, bone hooks for laser/tail/claws.
    /// Loads assigned prefab, Resources/QuaterniusTrex, or StreamingAssets/models/Trex.glb via glTFast (reflection
    /// so the project still compiles if the package has not resolved yet).
    /// </summary>
    public class ArkavrikTrexHost : MonoBehaviour
    {
        public const string StreamingRelative = "models/Trex.glb";
        public const string ResourcesPrefab = "QuaterniusTrex";

        static readonly Color SkinPurple = new Color(0.42f, 0.2f, 0.62f);
        static readonly Color BellyLilac = new Color(0.66f, 0.5f, 0.74f);
        static readonly Color Cyan = new Color(0.2f, 0.95f, 1f);
        static readonly Color Magenta = new Color(1f, 0.25f, 0.85f);

        public GameObject trexPrefab;
        public float modelScale = 1.85f;
        public Vector3 modelLocalPosition = Vector3.zero;
        public Vector3 modelLocalEuler = Vector3.zero;

        public Transform MouthPoint { get; private set; }
        public Transform HeadBone { get; private set; }
        public Transform NeckBone { get; private set; }
        public Transform TailTip { get; private set; }
        public Transform ClawTipL { get; private set; }
        public Transform ClawTipR { get; private set; }
        public bool Ready { get; private set; }
        public bool Failed { get; private set; }

        Animator _animator;
        Animation _legacy;
        GameObject _instance;
        GameObject _mouthGlow;
        Material _skinMat;
        readonly Dictionary<string, AnimationClip> _clips = new Dictionary<string, AnimationClip>();

        public IEnumerator EnsureLoaded()
        {
            if (Ready || Failed) yield break;
            if (_instance != null)
            {
                FinishSetup(_instance);
                yield break;
            }

            if (trexPrefab != null)
            {
                Spawn(trexPrefab);
                yield break;
            }

            var res = Resources.Load<GameObject>(ResourcesPrefab);
            if (res != null)
            {
                Spawn(res);
                yield break;
            }

            string path = Path.Combine(Application.streamingAssetsPath, StreamingRelative);
            if (!File.Exists(path))
            {
                Debug.LogWarning("[ArkavrikTrex] Missing " + path + " - procedural rig stays.");
                Failed = true;
                yield break;
            }

            yield return LoadViaGltFast(path);
        }

        IEnumerator LoadViaGltFast(string path)
        {
            // Reflection keeps Assembly-CSharp compiling before com.unity.cloud.gltfast resolves.
            Type importType = FindType("GLTFast.GltfImport");
            if (importType == null)
            {
                Debug.LogWarning("[ArkavrikTrex] glTFast package not loaded yet. Open Unity / wait for Packages resolve.");
                Failed = true;
                yield break;
            }

            object import = Activator.CreateInstance(importType);
            string url = new Uri(path).AbsoluteUri;
            MethodInfo load = importType.GetMethod("Load", new[] { typeof(string) })
                              ?? importType.GetMethod("Load", new[] { typeof(Uri) });
            if (load == null)
            {
                Failed = true;
                yield break;
            }

            object loadRet = load.GetParameters()[0].ParameterType == typeof(Uri)
                ? load.Invoke(import, new object[] { new Uri(path) })
                : load.Invoke(import, new object[] { url });

            yield return WaitTask(loadRet);
            if (!TaskSucceeded(loadRet))
            {
                Debug.LogWarning("[ArkavrikTrex] glTFast Load failed");
                Failed = true;
                yield break;
            }

            var root = new GameObject("QuaterniusTrex");
            root.transform.SetParent(transform, false);

            MethodInfo inst = importType.GetMethod("InstantiateMainSceneAsync", new[] { typeof(Transform) });
            if (inst == null)
            {
                ArcFx.Kill(root);
                Failed = true;
                yield break;
            }

            object instRet = inst.Invoke(import, new object[] { root.transform });
            yield return WaitTask(instRet);
            if (!TaskSucceeded(instRet))
            {
                Debug.LogWarning("[ArkavrikTrex] glTFast Instantiate failed");
                ArcFx.Kill(root);
                Failed = true;
                yield break;
            }

            _instance = root;
            FinishSetup(root);
        }

        static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var t = asm.GetType(fullName, false);
                    if (t != null) return t;
                }
                catch { /* skip dynamic */ }
            }
            return null;
        }

        static IEnumerator WaitTask(object taskObj)
        {
            if (taskObj == null) yield break;
            var task = taskObj as System.Threading.Tasks.Task;
            if (task == null) yield break;
            while (!task.IsCompleted) yield return null;
        }

        static bool TaskSucceeded(object taskObj)
        {
            if (taskObj == null) return false;
            var task = taskObj as System.Threading.Tasks.Task;
            if (task == null || task.IsFaulted || task.IsCanceled) return false;
            var type = task.GetType();
            if (type.IsGenericType)
            {
                var prop = type.GetProperty("Result");
                if (prop != null && prop.PropertyType == typeof(bool))
                    return (bool)prop.GetValue(task);
            }
            return task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion;
        }

        void Spawn(GameObject prefab)
        {
            _instance = Instantiate(prefab, transform);
            _instance.name = "QuaterniusTrex";
            FinishSetup(_instance);
        }

        void FinishSetup(GameObject root)
        {
            root.transform.localPosition = modelLocalPosition;
            root.transform.localRotation = Quaternion.Euler(modelLocalEuler);
            root.transform.localScale = Vector3.one * modelScale;

            CacheBones(root.transform);
            ApplyArkavrikMaterials(root);
            CacheClips(root);
            EnsureMouthGlow();
            AddBiteVolumes();
            Ready = true;
            Failed = false;
            PlayIdle();
        }

        void CacheBones(Transform root)
        {
            NeckBone = FindBone(root, "Neck");
            HeadBone = FindBone(root, "Head");
            TailTip = FindBone(root, "Tail5") ?? FindBone(root, "Tail4") ?? FindBone(root, "Tail1");
            ClawTipL = FindBone(root, "FrontFoot.L") ?? FindBone(root, "FrontLowLeg.L");
            ClawTipR = FindBone(root, "FrontFoot.R") ?? FindBone(root, "FrontLowLeg.R");

            if (HeadBone != null)
            {
                var mp = HeadBone.Find("MouthPoint");
                if (mp == null)
                {
                    var go = new GameObject("MouthPoint");
                    go.transform.SetParent(HeadBone, false);
                    go.transform.localPosition = new Vector3(0f, 0.05f, 0.55f);
                    MouthPoint = go.transform;
                }
                else MouthPoint = mp;
            }
            else MouthPoint = root;
        }

        static Transform FindBone(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        void ApplyArkavrikMaterials(GameObject root)
        {
            _skinMat = ArcFx.Lit(SkinPurple, 0.35f, 0.05f);
            var belly = ArcFx.Lit(BellyLilac, 0.25f, 0f);
            var cyan = ArcFx.Glow(Cyan);
            var mag = ArcFx.Glow(Magenta);

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name.ToLowerInvariant();
                Material m = _skinMat;
                if (n.Contains("black") || n.Contains("red")) m = mag;
                else if (n.Contains("green") || n.Contains("yellow")) m = cyan;
                else if (n.Contains("light")) m = belly;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
            }

            if (NeckBone != null)
                ArcFx.Prim(PrimitiveType.Cube, "NeonCrest", NeckBone, new Vector3(0f, 0.25f, 0f),
                    new Vector3(0f, 0f, 45f), new Vector3(0.12f, 0.35f, 0.12f), cyan);
            var t1 = FindBone(root.transform, "Tail1");
            if (t1 != null)
                ArcFx.Prim(PrimitiveType.Cube, "NeonTail", t1, new Vector3(0f, 0.2f, 0.2f),
                    new Vector3(0f, 0f, 45f), new Vector3(0.1f, 0.28f, 0.1f), cyan);
        }

        void CacheClips(GameObject root)
        {
            _clips.Clear();
            _animator = root.GetComponentInChildren<Animator>();
            _legacy = root.GetComponentInChildren<Animation>();
            if (_legacy != null)
            {
                foreach (AnimationState st in _legacy)
                {
                    if (st != null && st.clip != null)
                        _clips[st.clip.name] = st.clip;
                }
            }
        }

        void EnsureMouthGlow()
        {
            if (MouthPoint == null) return;
            _mouthGlow = ArcFx.Prim(PrimitiveType.Sphere, "MouthGlow", MouthPoint,
                Vector3.zero, Vector3.zero, new Vector3(0.35f, 0.25f, 0.35f), ArcFx.Glow(Magenta));
            _mouthGlow.SetActive(false);
        }

        void AddBiteVolumes()
        {
            void Bite(Transform bone, string id, Vector3 center, Vector3 size, float mult)
            {
                if (bone == null) return;
                var go = new GameObject("Bite_" + id);
                go.transform.SetParent(bone, false);
                go.transform.localPosition = center;
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = size;
                ArcFx.SafeTag(go, "Biteable");
                ArcFx.SafeLayer(go, "Biteable");
                var part = go.AddComponent<BiteablePart>();
                part.partId = id;
                part.damageMultiplier = mult;
            }

            Bite(HeadBone, "head", new Vector3(0f, 0f, 0.2f), new Vector3(1.2f, 1.2f, 1.6f), 1.5f);
            Bite(FindBone(transform, "Tail1"), "tail", new Vector3(0f, 0f, 0.3f), new Vector3(0.9f, 0.9f, 1.4f), 0.9f);
            Bite(FindBone(transform, "Tail3"), "tail", new Vector3(0f, 0f, 0.2f), new Vector3(0.7f, 0.7f, 1.1f), 1f);
            Bite(FindBone(transform, "BackUpLeg.L"), "leg", Vector3.zero, new Vector3(0.9f, 1.2f, 0.9f), 1f);
            Bite(FindBone(transform, "BackUpLeg.R"), "leg", Vector3.zero, new Vector3(0.9f, 1.2f, 0.9f), 1f);
            Bite(FindBone(transform, "Torso") ?? FindBone(transform, "Hips") ?? FindBone(transform, "Body"),
                "torso", Vector3.zero, new Vector3(1.6f, 1.8f, 2.2f), 1.2f);
        }

        public void SetMouthGlow(bool on)
        {
            if (_mouthGlow != null) _mouthGlow.SetActive(on);
        }

        public void HitFlash()
        {
            if (_skinMat == null) return;
            StopCoroutine(nameof(FlashRoutine));
            StartCoroutine(FlashRoutine());
        }

        IEnumerator FlashRoutine()
        {
            float t = 0f;
            while (t < 0.16f)
            {
                t += Time.deltaTime;
                _skinMat.color = Color.Lerp(new Color(1f, 0.55f, 0.6f), SkinPurple, t / 0.16f);
                yield return null;
            }
            _skinMat.color = SkinPurple;
        }

        public void PlayIdle() => PlayClip("Idle", true);
        public void PlayAttack() => PlayClip("Attack", false);
        public void PlayDeath() => PlayClip("Death", false);
        public void PlayWalk() => PlayClip("Walk", true);

        void PlayClip(string kind, bool loop)
        {
            AnimationClip clip = FindClip(kind);
            if (clip == null) return;

            if (_legacy != null)
            {
                string key = clip.name;
                if (_legacy.GetClip(key) == null) _legacy.AddClip(clip, key);
                var st = _legacy[key];
                if (st != null)
                {
                    st.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
                    st.speed = 1f;
                }
                _legacy.Play(key);
                return;
            }

            if (_animator != null)
            {
                _animator.enabled = true;
                try { _animator.Play(clip.name, 0, 0f); }
                catch { /* no controller state */ }
            }
        }

        AnimationClip FindClip(string kind)
        {
            foreach (var kv in _clips)
            {
                if (kv.Key.IndexOf(kind, StringComparison.OrdinalIgnoreCase) >= 0)
                    return kv.Value;
            }
            return null;
        }
    }
}
