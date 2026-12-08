using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Arcadium
{
    /// <summary>
    /// Quaternius CC0 T-Rex: purple + cyan Arkavrik look.
    /// Loads assigned prefab, Resources/QuaterniusTrex, or StreamingAssets/models/Trex.glb via glTFast
    /// (reflection so Assembly-CSharp compiles before the package resolves). Empty instantiate = fail.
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
        // Base scale before SeatInShell auto-fits feet on floor / torso above rim.
        public float modelScale = 1.35f;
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
        public bool HasVisibleMesh { get; private set; }

        Animator _animator;
        Animation _legacy;
        GameObject _instance;
        GameObject _mouthGlow;
        Material _skinMat;
        readonly Dictionary<string, AnimationClip> _clips = new Dictionary<string, AnimationClip>();

        public IEnumerator EnsureLoaded()
        {
            if (Ready && HasVisibleMesh) yield break;
            if (Failed) yield break;
            Ready = false;
            HasVisibleMesh = false;

            if (trexPrefab != null)
            {
                Spawn(trexPrefab);
                if (Ready && HasVisibleMesh) yield break;
            }

            var res = Resources.Load<GameObject>(ResourcesPrefab);
            if (res != null)
            {
                Spawn(res);
                if (Ready && HasVisibleMesh) yield break;
            }

            string path = Path.Combine(Application.streamingAssetsPath, StreamingRelative);
            if (!File.Exists(path))
            {
                // Also try Art path next to project (Editor / unusual layouts).
                string art = Path.Combine(Application.dataPath, "Arcadium", "Art", "Quaternius", "Trex.glb");
                if (File.Exists(art)) path = art;
            }

            if (!File.Exists(path))
            {
                Debug.LogWarning("[ArkavrikTrex] Missing Trex.glb at StreamingAssets/" + StreamingRelative);
                Failed = true;
                yield break;
            }

            Debug.Log("[ArkavrikTrex] Loading " + path + " (" + new FileInfo(path).Length + " bytes)");
            yield return LoadViaGltFast(path);
        }

        IEnumerator LoadViaGltFast(string path)
        {
            Type importType = FindType("GLTFast.GltfImport");
            if (importType == null)
            {
                Debug.LogWarning("[ArkavrikTrex] glTFast (GLTFast.GltfImport) not in AppDomain yet.");
                Failed = true;
                yield break;
            }

            object import = Activator.CreateInstance(importType);

            // Prefer Load(byte[]) - avoids file:// URI issues with Cyrillic paths on Windows.
            byte[] data = null;
            try { data = File.ReadAllBytes(path); }
            catch (Exception e)
            {
                Debug.LogWarning("[ArkavrikTrex] ReadAllBytes failed: " + e.Message);
                Failed = true;
                yield break;
            }

            object loadRet = InvokeLoadBytes(import, importType, data, path);
            if (loadRet == null)
            {
                // Fallback: LoadFile(localPath) then Load(string url).
                loadRet = InvokeNamed(import, importType, "LoadFile", path);
                if (loadRet == null)
                {
                    string url = "file:///" + path.Replace("\\", "/");
                    loadRet = InvokeNamed(import, importType, "Load", url);
                }
            }

            if (loadRet == null)
            {
                Debug.LogWarning("[ArkavrikTrex] No usable GltfImport.Load* method.");
                Failed = true;
                yield break;
            }

            yield return WaitTask(loadRet);
            if (!TaskSucceeded(loadRet))
            {
                Debug.LogWarning("[ArkavrikTrex] glTFast Load failed for " + path);
                Failed = true;
                yield break;
            }

            var root = new GameObject("QuaterniusTrex");
            root.transform.SetParent(transform, false);

            // Main scene can be unset (scene < 0) and still "succeed" with ZERO children - force scene 0.
            bool instOk = false;
            yield return InstantiateScenes(import, importType, root.transform, ok => instOk = ok);
            if (!instOk || CountRenderers(root) == 0)
            {
                Debug.LogWarning("[ArkavrikTrex] Instantiate produced no renderers.");
                ArcFx.Kill(root);
                Failed = true;
                yield break;
            }

            _instance = root;
            FinishSetup(root);
        }

        IEnumerator InstantiateScenes(object import, Type importType, Transform parent, Action<bool> done)
        {
            // Try InstantiateMainSceneAsync first.
            var main = FindMethod(importType, "InstantiateMainSceneAsync", typeof(Transform));
            if (main != null)
            {
                object ret = main.Invoke(import, new object[] { parent });
                yield return WaitTask(ret);
                if (TaskSucceeded(ret) && CountRenderers(parent.gameObject) > 0)
                {
                    done(true);
                    yield break;
                }
            }

            // Force scene index 0 (Quaternius often has no default scene).
            var byIndex = FindMethod(importType, "InstantiateSceneAsync", typeof(Transform), typeof(int));
            if (byIndex != null)
            {
                object ret = byIndex.Invoke(import, new object[] { parent, 0 });
                yield return WaitTask(ret);
                if (TaskSucceeded(ret) && CountRenderers(parent.gameObject) > 0)
                {
                    done(true);
                    yield break;
                }
            }

            // SceneCount loop if available.
            var countProp = importType.GetProperty("SceneCount");
            int scenes = countProp != null ? Convert.ToInt32(countProp.GetValue(import)) : 0;
            if (byIndex != null)
            {
                for (int i = 0; i < Mathf.Max(scenes, 1); i++)
                {
                    object ret = byIndex.Invoke(import, new object[] { parent, i });
                    yield return WaitTask(ret);
                    if (TaskSucceeded(ret) && CountRenderers(parent.gameObject) > 0)
                    {
                        done(true);
                        yield break;
                    }
                }
            }

            done(false);
        }

        static object InvokeLoadBytes(object import, Type importType, byte[] data, string path)
        {
            foreach (var m in importType.GetMethods(BindingFlags.Instance | BindingFlags.Public))
            {
                if (m.Name != "Load") continue;
                var ps = m.GetParameters();
                if (ps.Length < 1 || ps[0].ParameterType != typeof(byte[])) continue;
                try
                {
                    var args = new object[ps.Length];
                    args[0] = data;
                    for (int i = 1; i < ps.Length; i++)
                    {
                        if (ps[i].ParameterType == typeof(Uri))
                            args[i] = new Uri(path);
                        else if (ps[i].HasDefaultValue)
                            args[i] = ps[i].DefaultValue;
                        else
                            args[i] = ps[i].ParameterType.IsValueType
                                ? Activator.CreateInstance(ps[i].ParameterType)
                                : null;
                    }
                    return m.Invoke(import, args);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[ArkavrikTrex] Load(byte[]) invoke: " + e.Message);
                }
            }
            return null;
        }

        static object InvokeNamed(object import, Type importType, string name, string pathOrUrl)
        {
            foreach (var m in importType.GetMethods(BindingFlags.Instance | BindingFlags.Public))
            {
                if (m.Name != name) continue;
                var ps = m.GetParameters();
                if (ps.Length < 1) continue;
                try
                {
                    var args = new object[ps.Length];
                    if (ps[0].ParameterType == typeof(string))
                        args[0] = pathOrUrl;
                    else if (ps[0].ParameterType == typeof(Uri))
                        args[0] = new Uri(pathOrUrl, UriKind.RelativeOrAbsolute);
                    else
                        continue;
                    for (int i = 1; i < ps.Length; i++)
                    {
                        if (ps[i].HasDefaultValue) args[i] = ps[i].DefaultValue;
                        else if (ps[i].ParameterType == typeof(Uri)) args[i] = new Uri(pathOrUrl);
                        else
                            args[i] = ps[i].ParameterType.IsValueType
                                ? Activator.CreateInstance(ps[i].ParameterType)
                                : null;
                    }
                    return m.Invoke(import, args);
                }
                catch { /* try next overload */ }
            }
            return null;
        }

        static MethodInfo FindMethod(Type t, string name, params Type[] firstParams)
        {
            foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Public))
            {
                if (m.Name != name) continue;
                var ps = m.GetParameters();
                if (ps.Length < firstParams.Length) continue;
                bool ok = true;
                for (int i = 0; i < firstParams.Length; i++)
                    if (ps[i].ParameterType != firstParams[i]) { ok = false; break; }
                if (ok) return m;
            }
            return null;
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
                catch { /* skip */ }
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

        static int CountRenderers(GameObject go)
        {
            if (go == null) return 0;
            return go.GetComponentsInChildren<Renderer>(true).Length;
        }

        void Spawn(GameObject prefab)
        {
            if (_instance != null) ArcFx.Kill(_instance);
            _instance = Instantiate(prefab, transform);
            _instance.name = "QuaterniusTrex";
            FinishSetup(_instance);
        }

        void FinishSetup(GameObject root)
        {
            root.transform.localPosition = modelLocalPosition;
            root.transform.localRotation = Quaternion.Euler(modelLocalEuler);
            root.transform.localScale = Vector3.one * modelScale;

            HasVisibleMesh = CountRenderers(root) > 0;
            if (!HasVisibleMesh)
            {
                Debug.LogWarning("[ArkavrikTrex] FinishSetup: no Renderer under " + root.name);
                Failed = true;
                Ready = false;
                return;
            }

            CacheBones(root.transform);
            ApplyArkavrikMaterials(root);
            AttachFangs(root.transform);
            CacheClips(root);
            EnsureMouthGlow();
            AddBiteVolumes();
            Ready = true;
            Failed = false;
            PlayIdle();
            Debug.Log("[ArkavrikTrex] Ready with " + CountRenderers(root) + " renderers.");
        }

        void AttachFangs(Transform root)
        {
            // Sharper bone fangs on the jaw/head so GLB teeth are not grey cubes.
            var fangMat = ArcFx.Lit(new Color(0.98f, 0.93f, 0.78f), 0.12f, 0.55f);
            Transform head = HeadBone ?? FindBone(root, "Head");
            Transform jaw = FindBone(root, "Jaw") ?? FindBone(root, "LowerJaw") ?? head;
            if (head == null) return;
            for (int k = -1; k <= 1; k += 2)
            {
                for (int z = 0; z < 4; z++)
                {
                    float len = z == 0 ? 0.14f : 0.1f - z * 0.012f;
                    // Upper palate fangs - short, tucked in so they do not pierce a closed chin.
                    ArkavrikRig.Fang(head, "FangU", new Vector3(k * (0.1f + z * 0.01f), -0.02f, 0.16f + z * 0.08f),
                        new Vector3(12f + z * 2f, k * 6f, 0f), len, 0.032f, fangMat);
                    if (jaw != null && jaw != head)
                        ArkavrikRig.Fang(jaw, "FangL", new Vector3(k * (0.09f + z * 0.01f), 0.015f, 0.12f + z * 0.07f),
                            new Vector3(-100f - z * 2f, k * -5f, 0f), len * 0.75f, 0.03f, fangMat);
                }
            }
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
                if (n.Contains("tooth") || n.Contains("teeth") || n.Contains("fang") || n.Contains("ivory"))
                    m = ArcFx.Lit(new Color(0.98f, 0.93f, 0.78f), 0.12f, 0.55f);
                else if (n.Contains("black") || n.Contains("red")) m = mag;
                else if (n.Contains("green") || n.Contains("yellow")) m = cyan;
                else if (n.Contains("light") || n.Contains("belly") || n.Contains("under")) m = belly;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
                r.enabled = true;
                r.gameObject.SetActive(true);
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
