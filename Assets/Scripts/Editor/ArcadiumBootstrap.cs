#if UNITY_EDITOR
using System.IO;
using System.Linq;
using Arcadium;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Arcadium.Editor
{
    public static class ArcadiumBootstrap
    {
        const string MenuPath = "Assets/Scenes/MainMenu.unity";
        const string BootPath = "Assets/Scenes/Boot.unity";
        const string ArenaPath = "Assets/Scenes/Arena.unity";
        const string ArtRoot = "Assets/Arcadium/Art";
        const string AudioRoot = "Assets/Arcadium/Audio";
        const string UiRoot = "Assets/Arcadium/UI";
        const string HeartSpritePath = "Assets/Arcadium/UI/heart_icon.png";
        const string StoreArtRoot =
            @"C:\Users\kravt\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-f5e612c6-d531-487c-879b-a921e4172131\files\media\art";

        [MenuItem("Arcadium/Build Boot + Arena Scenes")]
        public static void BuildAllMenu()
        {
            BuildAll();
        }

        /// <summary>Batchmode: Unity.exe -batchmode -projectPath ... -executeMethod Arcadium.Editor.ArcadiumBootstrap.BuildAll -quit</summary>
        public static void BuildAll()
        {
            EnsureFolders();
            EnsureLayersAndTags();
            ConfigurePlayerSettings();
            PullStoreArtIfPresent();
            EnsureAllSpriteImports();
            EnsureHeartIcon();
            BindAudioResources();
            EnsureCutsceneImports();
            CreateMainMenuScene();
            CreateBootScene();
            CreateArenaScene3D();
            SetBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[Arcadium] Boot + Arena rebuilt: 7 lore cutscenes, real 3D colosseum with solid walls, 3D Arkavrik rig, melee-range bite, boss/player HP bars with numbers. Open Boot and press Play.");
        }

        static void EnsureCutsceneImports()
        {
            string[] files =
            {
                "Assets/Resources/intro_lo.jpg", "Assets/Resources/confront_lo.jpg", "Assets/Resources/finale_lo.jpg",
                "Assets/Resources/cs_cover.jpg", "Assets/Resources/cs_artifact.jpg", "Assets/Resources/cs_krosh.png",
                "Assets/Resources/cs_near_death_bracelet.jpg", "Assets/Resources/cs_second_personality.jpg",
                "Assets/Resources/cs_krosh_backdrop.jpg"
            };
            foreach (var path in files)
            {
                if (!File.Exists(path)) continue;
                AssetDatabase.ImportAsset(path);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                bool dirty = false;
                if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; dirty = true; }
                if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }
                // Boot critical path: keep posters ≤1280 so first WebGL payload stays lean.
                if (importer.maxTextureSize > 1280) { importer.maxTextureSize = 1280; dirty = true; }
                if (importer.maxTextureSize < 1280) { importer.maxTextureSize = 1280; dirty = true; }
                if (path.EndsWith(".png") && !importer.alphaIsTransparency) { importer.alphaIsTransparency = true; dirty = true; }
                if (dirty) importer.SaveAndReimport();
            }
        }

        static void PullStoreArtIfPresent()
        {
            // Prefer v2 when Art drops it; otherwise keep current sprites folder.
            // v2 art may replace files; v1 store sprites still carry baked checkerboards, so they only fill gaps
            // and never overwrite the cleaned PNGs already in the project.
            TryCopyStoreTree(Path.Combine(StoreArtRoot, "v2", "sprites"), ArtRoot + "/Sprites", true);
            // Curl ball + FPS hands from Art character drops.
            TryCopyStoreTree(Path.Combine(StoreArtRoot, "v2", "characters"), ArtRoot + "/Sprites", true);
            SyncCurlCharactersToStreamingAssets();
            TryCopyStoreTree(Path.Combine(StoreArtRoot, "v2", "ui"), UiRoot, true);
            TryCopyStoreTree(Path.Combine(StoreArtRoot, "sprites"), ArtRoot + "/Sprites", false);
            TryCopyStoreTree(Path.Combine(StoreArtRoot, "cutscenes", "webgl"), ArtRoot + "/Cutscenes/WebGL", false);
            TryCopyStoreTree(Path.Combine(StoreArtRoot, "v2", "cutscenes"), ArtRoot + "/v2/Cutscenes", true);
            CopyV2Cutscene("cutscene-near-death-bracelet.jpg", "Assets/Resources/cs_near_death_bracelet.jpg");
            CopyV2Cutscene("cutscene-second-personality.jpg", "Assets/Resources/cs_second_personality.jpg");
            foreach (var n in new[] { "cutscene-intro-ezhidze-krosh.jpg", "cutscene-krosh-intro.jpg", "cutscene-krosh.jpg", "cutscene-krosh-ghost.jpg", "cutscene-intro-krosh.jpg" })
                CopyV2Cutscene(n, "Assets/Resources/cs_krosh_backdrop.jpg");
            AssetDatabase.Refresh();
        }

        static void SyncCurlCharactersToStreamingAssets()
        {
            string srcDir = Path.Combine(StoreArtRoot, "v2", "characters");
            string dstDir = Path.Combine(Application.dataPath, "StreamingAssets", "art", "characters");
            if (!Directory.Exists(srcDir)) return;
            Directory.CreateDirectory(dstDir);
            foreach (var name in new[]
                     {
                         "ezhidze-curl-ball.png",
                         "ezhidze-curl-ball-front.png",
                         "ezhidze-curl-ball-top.png",
                         "ezhidze-curl-turnaround-3x1.png",
                         "ezhidze-fps-hands-bracelet.png"
                     })
            {
                string src = Path.Combine(srcDir, name);
                if (!File.Exists(src)) continue;
                File.Copy(src, Path.Combine(dstDir, name), true);
                // Keep FPS billboard path in sync (CreateBillboard uses ArtRoot/Sprites/...).
                string spriteDst = Path.Combine(Application.dataPath, "Arcadium", "Art", "Sprites", name);
                Directory.CreateDirectory(Path.GetDirectoryName(spriteDst) ?? ".");
                File.Copy(src, spriteDst, true);
            }
        }

        static void CopyV2Cutscene(string fileName, string dstAssetPath)
        {
            string src = Path.Combine(StoreArtRoot, "v2", "cutscenes", fileName);
            if (!File.Exists(src)) return;
            File.Copy(src, dstAssetPath, true);
        }

        static void TryCopyStoreTree(string srcDir, string dstDir, bool overwrite = true)
        {
            if (!Directory.Exists(srcDir)) return;
            Directory.CreateDirectory(dstDir);
            foreach (var file in Directory.GetFiles(srcDir))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") continue;
                string dst = Path.Combine(dstDir, Path.GetFileName(file)).Replace('\\', '/');
                if (!overwrite && File.Exists(dst)) continue;
                File.Copy(file, dst, true);
            }
        }

        static void EnsureAllSpriteImports()
        {
            string[] dirs = { ArtRoot + "/Sprites", UiRoot };
            foreach (var dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var file in Directory.GetFiles(dir, "*.png"))
                {
                    string assetPath = file.Replace('\\', '/');
                    if (assetPath.StartsWith(Application.dataPath))
                        assetPath = "Assets" + assetPath.Substring(Application.dataPath.Length);
                    ConfigureSpriteImporter(assetPath);
                }
            }
        }

        static void EnsureFolders()
        {
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Resources");
            Directory.CreateDirectory(ArtRoot + "/Sprites");
            Directory.CreateDirectory(ArtRoot + "/Cutscenes/WebGL");
            Directory.CreateDirectory(ArtRoot + "/Cutscenes/Hi");
            Directory.CreateDirectory(AudioRoot + "/SFX");
            Directory.CreateDirectory(AudioRoot + "/Music");
            Directory.CreateDirectory(AudioRoot + "/Originals");
            Directory.CreateDirectory(UiRoot);
        }

        static void EnsureLayersAndTags()
        {
            EnsureTag("Player");
            EnsureTag("Boss");
            EnsureTag("Biteable");
            EnsureTag("BossHit");

            EnsureLayer("Player");
            EnsureLayer("Boss");
            EnsureLayer("BossHit");
            EnsureLayer("Biteable");
            EnsureLayer("Arena");
            EnsureLayer("TriggerOnly");
        }

        static void EnsureTag(string tag)
        {
            var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset").FirstOrDefault();
            if (asset == null) return;
            var so = new SerializedObject(asset);
            var tags = so.FindProperty("tags");
            for (int i = 0; i < tags.arraySize; i++)
            {
                if (tags.GetArrayElementAtIndex(i).stringValue == tag) return;
            }
            tags.InsertArrayElementAtIndex(tags.arraySize);
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
            so.ApplyModifiedProperties();
        }

        static void EnsureLayer(string layer)
        {
            var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset").FirstOrDefault();
            if (asset == null) return;
            var so = new SerializedObject(asset);
            var layers = so.FindProperty("layers");
            for (int i = 0; i < layers.arraySize; i++)
            {
                if (layers.GetArrayElementAtIndex(i).stringValue == layer) return;
            }
            for (int i = 8; i < layers.arraySize; i++)
            {
                var sp = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(sp.stringValue))
                {
                    sp.stringValue = layer;
                    so.ApplyModifiedProperties();
                    return;
                }
            }
        }

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "Arcadium";
            PlayerSettings.productName = "Arcadium";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = false;
            PlayerSettings.WebGL.memorySize = 512;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, ManagedStrippingLevel.High);
            // First interactive scene must stay lean - MainMenu only.
            var scenes = new[]
            {
                new EditorBuildSettingsScene(MenuPath, true),
                new EditorBuildSettingsScene(BootPath, true),
                new EditorBuildSettingsScene(ArenaPath, true)
            };
            EditorBuildSettings.scenes = scenes;
        }

        static void EnsureHeartIcon()
        {
            // Prefer Art v2 hearts when present.
            string[] v2Candidates =
            {
                Path.Combine(StoreArtRoot, "v2", "ui", "heart_filled.png"),
                Path.Combine(StoreArtRoot, "v2", "ui", "heart_icon.png"),
                Path.Combine(StoreArtRoot, "v2", "sprites", "heart_filled.png"),
                Path.Combine(StoreArtRoot, "v2", "heart_filled.png")
            };
            foreach (var c in v2Candidates)
            {
                if (!File.Exists(c)) continue;
                Directory.CreateDirectory(UiRoot);
                File.Copy(c, HeartSpritePath, true);
                AssetDatabase.ImportAsset(HeartSpritePath);
                ConfigureSpriteImporter(HeartSpritePath);
                return;
            }

            if (File.Exists(HeartSpritePath))
            {
                ConfigureSpriteImporter(HeartSpritePath);
                return;
            }

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var clear = new Color(0f, 0f, 0f, 0f);
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;

            // Procedural heart (two circles + diamond) filled red with soft edge + rim.
            Vector2 c1 = new Vector2(size * 0.35f, size * 0.62f);
            Vector2 c2 = new Vector2(size * 0.65f, size * 0.62f);
            float r = size * 0.22f;
            Vector2 tip = new Vector2(size * 0.5f, size * 0.12f);
            Vector2 left = new Vector2(size * 0.18f, size * 0.48f);
            Vector2 right = new Vector2(size * 0.82f, size * 0.48f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    bool inCircle = (p - c1).sqrMagnitude <= r * r || (p - c2).sqrMagnitude <= r * r;
                    bool inTri = PointInTriangle(p, tip, left, right);
                    if (inCircle || inTri)
                    {
                        float d1 = Mathf.Sqrt((p - c1).sqrMagnitude) - r;
                        float d2 = Mathf.Sqrt((p - c2).sqrMagnitude) - r;
                        float d = inCircle ? Mathf.Min(d1, d2) : 0f;
                        float a = Mathf.Clamp01(1f - d * 0.35f);
                        float highlight = Mathf.Clamp01(1f - (p.y / size));
                        pixels[y * size + x] = new Color(
                            Mathf.Lerp(0.92f, 1f, highlight),
                            Mathf.Lerp(0.12f, 0.32f, highlight),
                            Mathf.Lerp(0.28f, 0.42f, highlight),
                            a);
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(HeartSpritePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(HeartSpritePath);
            ConfigureSpriteImporter(HeartSpritePath);
        }

        static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float s = a.y * c.x - a.x * c.y + (c.y - a.y) * p.x + (a.x - c.x) * p.y;
            float t = a.x * b.y - a.y * b.x + (a.y - b.y) * p.x + (b.x - a.x) * p.y;
            if ((s < 0) != (t < 0)) return false;
            float A = -b.y * c.x + a.y * (c.x - b.x) + a.x * (b.y - c.y) + b.x * c.y;
            return A < 0 ? (s <= 0 && s + t >= A) : (s >= 0 && s + t <= A);
        }

        static void ConfigureSpriteImporter(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }
            if (importer.spritePixelsPerUnit != 100f)
            {
                importer.spritePixelsPerUnit = 100;
                dirty = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }
            if (importer.filterMode != FilterMode.Bilinear)
            {
                importer.filterMode = FilterMode.Bilinear;
                dirty = true;
            }
            if (importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                dirty = true;
            }
            if (dirty) importer.SaveAndReimport();
        }

        static void BindAudioResources()
        {
            // Heavy music / amb beds > StreamingAssets (async at runtime). Keep only short SFX in Resources.
            CopyToStreaming("audio/bgm_wave1.mp3", AudioRoot + "/Music/menacing-otherworld.mp3");
            CopyToStreaming("audio/bgm_wave2.mp3", AudioRoot + "/Music/the-9th-circle.mp3");
            CopyToStreaming("audio/bgm_wave3.ogg", AudioRoot + "/Music/heavy-boss-battle-1.ogg");
            CopyToStreaming("audio/amb_poison_rain_loop.wav", AudioRoot + "/SFX/amb_poison_rain_loop.wav");
            CopyToStreaming("audio/mus_cue_arkavrik_death_bed.wav", AudioRoot + "/SFX/mus_cue_arkavrik_death_bed.wav");
            DeleteFromResources(
                "bgm_wave1.mp3", "bgm_wave2.mp3", "bgm_wave3.ogg",
                "amb_poison_rain_loop.wav", "mus_cue_arkavrik_death_bed.wav");

            CopyToResources(AudioRoot + "/SFX/sfx_boss_cube_slam.wav", "Resources/sfx_boss_cube_slam.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_boss_tail_impact.wav", "Resources/sfx_boss_tail_impact.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_boss_laser.wav", "Resources/sfx_boss_laser.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_boss_claw_swipe.wav", "Resources/sfx_boss_claw_swipe.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_player_bite.wav", "Resources/sfx_player_bite.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_player_curl_reflect.wav", "Resources/sfx_player_curl_reflect.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_ui_heart_lose.wav", "Resources/sfx_ui_heart_lose.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_ui_heart_gain.wav", "Resources/sfx_ui_heart_gain.wav");
            CopyToResources(ArtRoot + "/Cutscenes/WebGL/intro_lo.jpg", "Resources/intro_lo.jpg");
            CopyToResources(ArtRoot + "/Cutscenes/WebGL/confront_lo.jpg", "Resources/confront_lo.jpg");
            CopyToResources(ArtRoot + "/Cutscenes/WebGL/finale_lo.jpg", "Resources/finale_lo.jpg");
            AssetDatabase.Refresh();
        }

        static void CopyToStreaming(string relativeUnderStreaming, string src)
        {
            if (!File.Exists(src)) return;
            string dst = Path.Combine("Assets/StreamingAssets", relativeUnderStreaming).Replace('\\', '/');
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(src, dst, true);
        }

        static void DeleteFromResources(params string[] fileNames)
        {
            foreach (var name in fileNames)
            {
                string path = "Assets/Resources/" + name;
                if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
                string meta = path + ".meta";
                if (File.Exists(meta)) File.Delete(meta);
            }
        }

        static void CopyToResources(string src, string dstUnderAssets)
        {
            string dst = "Assets/" + dstUnderAssets.Replace('\\', '/');
            if (!File.Exists(src)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            if (File.Exists(dst)) File.Delete(dst);
            FileUtil.CopyFileOrDirectory(src, dst);
        }

        static Texture2D LoadTex(string path)
        {
            EnsureTextureReadableDefault(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void EnsureTextureReadableDefault(string path)
        {
            if (!File.Exists(path)) return;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            bool dirty = false;
            if (importer.textureType == TextureImporterType.Sprite)
            {
                // Keep sprites for UI/billboards; for 3D albedo we still can sample mainTexture.
            }
            else if (importer.textureType != TextureImporterType.Default)
            {
                importer.textureType = TextureImporterType.Default;
                dirty = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }
            if (dirty) importer.SaveAndReimport();
        }

        static Sprite LoadUiSprite(string path)
        {
            ConfigureSpriteImporter(path);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void CreateMainMenuScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.02f, 0.08f);
            camGo.AddComponent<AudioListener>();
            var menu = new GameObject("MainMenu");
            menu.AddComponent<PauseMenu>().mainMenuMode = true;
            EditorSceneManager.SaveScene(scene, MenuPath);
        }

        static void CreateBootScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Always-on Main Camera so Game view never shows "No cameras rendering".
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = 0; // UI is Overlay; camera only clears the buffer.
            cam.depth = -100;
            cam.enabled = true;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 1f, -10f);

            var root = new GameObject("BootRoot");
            var canvasGo = CreateCanvas("BootCanvas");
            canvasGo.transform.SetParent(root.transform);

            // Letterbox stage - black canvas; poster FitInParent so full subject is visible.
            var stage = new GameObject("PosterStage", typeof(RectTransform), typeof(Image));
            stage.transform.SetParent(canvasGo.transform, false);
            Stretch(stage.GetComponent<RectTransform>());
            stage.GetComponent<Image>().color = Color.black;
            stage.GetComponent<Image>().raycastTarget = false;

            var posterGo = new GameObject("BootPoster", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            posterGo.transform.SetParent(stage.transform, false);
            Stretch(posterGo.GetComponent<RectTransform>());
            var poster = posterGo.GetComponent<RawImage>();
            poster.color = Color.white;
            var introTex = LoadTex(ArtRoot + "/Cutscenes/WebGL/intro_lo.jpg")
                           ?? LoadTex("Assets/Resources/intro_lo.jpg");
            poster.texture = introTex;
            poster.raycastTarget = false;
            var fit = posterGo.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            if (introTex != null && introTex.height > 0)
                fit.aspectRatio = (float)introTex.width / introTex.height;
            else
                fit.aspectRatio = 16f / 9f;

            // Soft bottom vignette only - no title captions burned over the art.
            var vignette = new GameObject("BottomVignette", typeof(RectTransform), typeof(Image));
            vignette.transform.SetParent(canvasGo.transform, false);
            var vRt = vignette.GetComponent<RectTransform>();
            vRt.anchorMin = new Vector2(0f, 0f);
            vRt.anchorMax = new Vector2(1f, 0.28f);
            vRt.offsetMin = Vector2.zero;
            vRt.offsetMax = Vector2.zero;
            vignette.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
            vignette.GetComponent<Image>().raycastTarget = false;

            // Lore dialogue only (not Display/No cameras / not brand title on the art).
            var status = CreateText(canvasGo.transform, "Status", "", 26, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0.185f), new Vector2(0.5f, 0.185f), new Vector2(1100, 70));
            status.color = new Color(0.92f, 0.94f, 1f, 0.95f);

            var fadeGo = new GameObject("BootFade", typeof(RectTransform), typeof(Image));
            fadeGo.transform.SetParent(canvasGo.transform, false);
            Stretch(fadeGo.GetComponent<RectTransform>());
            var fade = fadeGo.GetComponent<Image>();
            fade.color = new Color(0f, 0f, 0f, 1f);
            fade.raycastTarget = false;

            var boot = root.AddComponent<BootController>();
            boot.poster = poster;
            boot.statusText = status;
            boot.fadeOverlay = fade;
            boot.introLo = introTex;
            boot.confrontLo = LoadTex(ArtRoot + "/Cutscenes/WebGL/confront_lo.jpg");
            boot.arenaSceneName = "Arena";

            EditorSceneManager.SaveScene(scene, BootPath);
        }

        static void CreateArenaScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.78f, 0.72f, 0.95f);
            light.intensity = 1.35f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.85f;
            lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.22f, 0.18f, 0.35f);
            RenderSettings.ambientEquatorColor = new Color(0.16f, 0.12f, 0.2f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.04f, 0.07f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.08f, 0.05f, 0.12f);
            RenderSettings.fogDensity = 0.018f;
            RenderSettings.subtractiveShadowColor = new Color(0.12f, 0.08f, 0.16f);

            var arenaRoot = new GameObject("ArenaRoot");
            BuildVolumetricColosseum(arenaRoot.transform);

            // Neon accent lights
            CreatePointLight(arenaRoot.transform, "NeonCyan", new Vector3(-6f, 4f, -6f),
                new Color(0.2f, 0.95f, 1f), 2.2f, 18f);
            CreatePointLight(arenaRoot.transform, "NeonMagenta", new Vector3(6f, 4f, 6f),
                new Color(1f, 0.2f, 0.85f), 2.0f, 18f);
            CreatePointLight(arenaRoot.transform, "NeonCyan2", new Vector3(7f, 3.5f, -5f),
                new Color(0.35f, 0.9f, 1f), 1.4f, 14f);

            // Boss (billboards OK) - prefer full-body sprite when Art drops it.
            var bossAnchor = new GameObject("BossAnchor");
            bossAnchor.transform.SetParent(arenaRoot.transform);
            bossAnchor.transform.position = Vector3.zero;

            var platform = CreateBillboard("CubePlatform", ArtRoot + "/Sprites/arkavrik-cube-platform.png",
                new Vector3(0f, 1.6f, 0f), new Vector3(6.5f, 6.5f, 1f), new Color(0.4f, 0.2f, 0.7f));
            platform.transform.SetParent(bossAnchor.transform);
            platform.transform.rotation = Quaternion.Euler(78f, 0f, 0f);

            string bodySprite = ResolveBossBodySprite();
            // Whole subject visible: sit bust/fullbody above platform, scale so feet/waist aren't clipped.
            var body = CreateBillboard("ArkavrikBody", bodySprite,
                new Vector3(0f, 3.8f, 1.2f), new Vector3(7.2f, 7.2f, 1f), new Color(0.55f, 0.25f, 0.75f));
            body.transform.SetParent(bossAnchor.transform);
            body.tag = "Boss";
            SetLayer(body, "Boss");
            var bodyFace = body.AddComponent<BillboardFacing>();
            bodyFace.yawOnly = true;

            var boss = bossAnchor.AddComponent<BossController>();
            boss.platform = platform.transform;
            boss.bodyBillboard = body.transform;
            boss.maxHp = 60f;
            boss.hp = 40f;

            CreateBiteable(body.transform, "Boss_Biteable_Chest", new Vector3(0f, 0.2f, -0.2f), new Vector3(2.6f, 2.8f, 2f), "chest", 1.2f);
            CreateBiteable(body.transform, "Boss_Biteable_Arm", new Vector3(2.1f, -0.6f, -0.2f), new Vector3(1.8f, 2.2f, 2f), "arm", 1f);

            boss.cubeZone = CreateHitZone(bossAnchor.transform, "Boss_Hit_Cube", BossAttackKind.CubeSlam, 1.5f,
                new Vector3(0f, 0.5f, 0f), new Vector3(10f, 1.2f, 10f));
            boss.tailZone = CreateHitZone(bossAnchor.transform, "Boss_Hit_Tail", BossAttackKind.Tail, 1f,
                new Vector3(0f, 1.2f, -4f), new Vector3(8f, 2f, 4f));
            boss.laserZone = CreateHitZone(bossAnchor.transform, "Boss_Hit_LaserOrigin", BossAttackKind.Laser, 1.5f,
                new Vector3(0f, 4.6f, 1.5f), new Vector3(1.5f, 1.5f, 14f));
            boss.clawZone = CreateHitZone(bossAnchor.transform, "Boss_Hit_Claws", BossAttackKind.Claw, 1f,
                new Vector3(2f, 1.5f, 2f), new Vector3(4f, 2f, 4f));

            boss.slamVfx = CreateVfxQuad("VFX_Slam", ArtRoot + "/Sprites/vfx-cube-slam-ripple.png",
                new Vector3(0f, 0.08f, 0f), new Vector3(8f, 8f, 1f));
            boss.slamVfx.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            boss.laserVfx = CreateVfxQuad("VFX_Laser", ArtRoot + "/Sprites/vfx-laser-beam.png",
                new Vector3(0f, 4.6f, 1.5f), new Vector3(0.55f, 0.55f, 10f));
            boss.clawVfx = CreateVfxQuad("VFX_Claw", ArtRoot + "/Sprites/vfx-claw-slash.png",
                new Vector3(2f, 2f, 3f), new Vector3(4f, 3f, 1f));
            boss.tailVfx = CreateVfxQuad("VFX_Tail", ArtRoot + "/Sprites/vfx-claw-slash.png",
                new Vector3(0f, 1.2f, -2.5f), new Vector3(5f, 1.5f, 1f));
            boss.poisonRainFx = CreateVfxQuad("VFX_PoisonRain", ArtRoot + "/Sprites/vfx-poison-rain-sheet.png",
                new Vector3(0f, 8f, 0f), new Vector3(20f, 12f, 1f));
            boss.poisonRainFx.SetActive(false);

            // Player
            var spawn = new GameObject("PlayerSpawn");
            spawn.transform.position = new Vector3(0f, 1.15f, -8f);

            var player = new GameObject("Player");
            player.tag = "Player";
            SetLayer(player, "Player");
            player.transform.position = spawn.transform.position;
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform);
            camGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 80f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 120f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.06f, 0.04f, 0.1f);
            cam.allowMSAA = true;
            cam.enabled = true;
            camGo.AddComponent<AudioListener>();

            var view = CreateBillboard("ViewmodelHands", ArtRoot + "/Sprites/ezhidze-fps-hands-bracelet.png",
                new Vector3(0.35f, -0.35f, 0.7f), new Vector3(0.9f, 0.7f, 1f), Color.white);
            view.transform.SetParent(camGo.transform, false);
            view.transform.localPosition = new Vector3(0.25f, -0.28f, 0.55f);
            view.transform.localRotation = Quaternion.identity;
            view.transform.localScale = new Vector3(0.55f, 0.4f, 0.4f);

            var motor = player.AddComponent<PlayerMotor>();
            motor.lookPivot = camGo.transform;
            var health = player.AddComponent<PlayerHealth>();
            var combat = player.AddComponent<PlayerCombat>();
            combat.playerCamera = cam;
            combat.health = health;
            combat.viewmodel = view;

            boss.player = combat;

            // UI
            var canvas = CreateCanvas("UICanvas");
            var heartsHud = canvas.AddComponent<HeartsHud>();
            heartsHud.health = health;
            var heartSprite = LoadUiSprite(HeartSpritePath);
            heartsHud.heart1Empty = CreateHeartImage(canvas.transform, "Heart1Empty", new Vector2(0.07f, 0.93f), heartSprite,
                new Color(0.22f, 0.12f, 0.18f, 0.9f), false);
            heartsHud.heart2Empty = CreateHeartImage(canvas.transform, "Heart2Empty", new Vector2(0.14f, 0.93f), heartSprite,
                new Color(0.22f, 0.12f, 0.18f, 0.9f), false);
            heartsHud.heart1 = CreateHeartImage(canvas.transform, "Heart1", new Vector2(0.07f, 0.93f), heartSprite,
                new Color(1f, 0.28f, 0.42f, 1f), true);
            heartsHud.heart2 = CreateHeartImage(canvas.transform, "Heart2", new Vector2(0.14f, 0.93f), heartSprite,
                new Color(1f, 0.28f, 0.42f, 1f), true);

            var overlay = new GameObject("ReflectOverlay", typeof(RectTransform), typeof(Image));
            overlay.transform.SetParent(canvas.transform, false);
            Stretch(overlay.GetComponent<RectTransform>());
            var overlayImg = overlay.GetComponent<Image>();
            overlayImg.color = new Color(0f, 0f, 0f, 0.85f);
            overlay.SetActive(false);
            combat.reflectOverlay = overlay;

            // Curl is procedural 3D EzhidzeCurlBall only - do NOT spawn CurlFX Art quads.
            combat.curlFx = null;

            var finaleLineGo = CreateText(canvas.transform, "FinaleLine", "", 36, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), new Vector2(1100, 100));
            finaleLineGo.gameObject.SetActive(false);
            boss.finaleLine = finaleLineGo;

            var finalePosterGo = new GameObject("FinalePoster", typeof(RectTransform), typeof(RawImage));
            finalePosterGo.transform.SetParent(canvas.transform, false);
            var fRt = finalePosterGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            var fRaw = finalePosterGo.GetComponent<RawImage>();
            fRaw.texture = LoadTex(ArtRoot + "/Cutscenes/WebGL/finale_lo.jpg");
            fRaw.color = Color.white;
            finalePosterGo.SetActive(false);
            boss.finalePoster = finalePosterGo;

            var deathOverlay = new GameObject("DeathOverlay", typeof(RectTransform), typeof(Image));
            deathOverlay.transform.SetParent(canvas.transform, false);
            Stretch(deathOverlay.GetComponent<RectTransform>());
            deathOverlay.GetComponent<Image>().color = new Color(0.05f, 0f, 0.08f, 0.72f);
            deathOverlay.SetActive(false);

            var deathBanner = CreateText(canvas.transform, "DeathBanner", "You died", 48, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), new Vector2(900, 90));
            deathBanner.fontStyle = FontStyle.Bold;
            deathBanner.color = new Color(1f, 0.55f, 0.7f);
            deathBanner.gameObject.SetActive(false);

            var audioGo = new GameObject("AudioDirector");
            var audio = audioGo.AddComponent<AudioDirector>();
            WireAudio(audio);

            var director = arenaRoot.AddComponent<ArenaDirector>();
            director.boss = boss;
            director.playerHealth = health;
            director.playerMotor = motor;
            director.playerSpawn = spawn.transform;
            director.deathBanner = deathBanner;
            director.deathOverlay = deathOverlay;
            director.fallKillY = -6f;
            director.respawnDelay = 1.6f;

            EditorSceneManager.SaveScene(scene, ArenaPath);
        }

        static void CreateArenaScene3D()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.78f, 0.72f, 0.95f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.8f;
            lightGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.26f, 0.2f, 0.4f);
            RenderSettings.ambientEquatorColor = new Color(0.18f, 0.14f, 0.24f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.05f, 0.09f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.09f, 0.06f, 0.14f);
            RenderSettings.fogDensity = 0.011f;

            var arenaRoot = new GameObject("ArenaRoot");
            ColosseumBuilder.Build(arenaRoot.transform,
                LoadTex(ArtRoot + "/Sprites/arena-wall-arch-pieces.png"),
                LoadTex(ArtRoot + "/Sprites/arena-floor-ring.png"),
                LoadTex(ArtRoot + "/Sprites/arena-debris-set.png"));

            CreatePointLight(arenaRoot.transform, "NeonCyan", new Vector3(-6f, 4f, -6f),
                new Color(0.2f, 0.95f, 1f), 2.2f, 18f);
            CreatePointLight(arenaRoot.transform, "NeonMagenta", new Vector3(6f, 4f, 6f),
                new Color(1f, 0.2f, 0.85f), 2.0f, 18f);
            CreatePointLight(arenaRoot.transform, "NeonCyan2", new Vector3(7f, 3.5f, -5f),
                new Color(0.35f, 0.9f, 1f), 1.4f, 14f);
            CreatePointLight(arenaRoot.transform, "BossGlow", new Vector3(0f, 7f, 0f),
                new Color(0.7f, 0.3f, 1f), 1.6f, 16f);

            // --- Boss: purple T-rex on opaque cover-style cube (legs only); flies with pedestal.
            var bossAnchor = new GameObject("BossAnchor");
            bossAnchor.transform.SetParent(arenaRoot.transform);
            bossAnchor.transform.position = Vector3.zero;

            var platform = new GameObject("CubePlatform");
            platform.transform.SetParent(bossAnchor.transform, false);
            platform.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            ArkavrikRig.BuildPlatform(platform.transform);

            var rigGo = new GameObject("ArkavrikRig");
            rigGo.transform.SetParent(platform.transform, false);
            // Feet on shell floor; open-top walls hide legs; torso sticks out.
            rigGo.transform.localPosition = new Vector3(0f, ArkavrikRig.CubeFloor + 0.02f, 0f);
            rigGo.transform.localScale = Vector3.one * 0.85f;
            var rig = rigGo.AddComponent<ArkavrikRig>();

            var boss = bossAnchor.AddComponent<BossController>();
            boss.platform = platform.transform;
            boss.rig = rig;
            boss.platformTop = ArkavrikRig.CubeTopY;
            boss.platformHalf = ArkavrikRig.CubeSize * 0.5f;
            boss.hoverIdleY = 1.6f;
            boss.hoverMeleeY = 0.15f;
            boss.hoverLaserY = 7.5f;
            boss.maxHp = 60f;
            boss.hp = 40f;

            boss.clawVfx = CreateVfxQuad("VFX_ClawSlash", ArtRoot + "/Sprites/vfx-claw-slash.png",
                new Vector3(0f, 3f, 3f), new Vector3(6f, 4.5f, 1f));
            boss.poisonRainFx = CreatePoisonRain(arenaRoot.transform);

            // --- Player
            var spawn = new GameObject("PlayerSpawn");
            spawn.transform.position = new Vector3(0f, 0.15f, -8f);

            var player = new GameObject("Player");
            player.tag = "Player";
            SetLayer(player, "Player");
            player.transform.position = spawn.transform.position;
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.4f;
            cc.skinWidth = 0.05f;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform);
            camGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 80f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 150f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.045f, 0.12f);
            cam.allowMSAA = true;
            cam.enabled = true;
            camGo.AddComponent<AudioListener>();

            var view = new GameObject("FpsHands");
            view.transform.SetParent(camGo.transform, false);
            var fpsHands = view.AddComponent<FpsHands>();

            var motor = player.AddComponent<PlayerMotor>();
            motor.lookPivot = camGo.transform;
            var health = player.AddComponent<PlayerHealth>();
            fpsHands.health = health;
            var combat = player.AddComponent<PlayerCombat>();
            combat.playerCamera = cam;
            combat.health = health;
            combat.viewmodel = view;
            combat.hands = fpsHands;
            combat.biteRange = 3.2f;
            combat.meleeRangeCap = 3.6f;
            combat.biteCooldown = 0.4f;

            boss.player = combat;
            rig.lookTarget = player.transform;

            // --- UI
            var canvas = CreateCanvas("UICanvas");
            var heartsHud = canvas.AddComponent<HeartsHud>();
            heartsHud.health = health;
            var heartSprite = LoadUiSprite(HeartSpritePath);
            heartsHud.heart1Empty = CreateHeartImage(canvas.transform, "Heart1Empty", new Vector2(0.07f, 0.93f), heartSprite,
                new Color(0.22f, 0.12f, 0.18f, 0.9f), false);
            heartsHud.heart2Empty = CreateHeartImage(canvas.transform, "Heart2Empty", new Vector2(0.14f, 0.93f), heartSprite,
                new Color(0.22f, 0.12f, 0.18f, 0.9f), false);
            heartsHud.heart1 = CreateHeartImage(canvas.transform, "Heart1", new Vector2(0.07f, 0.93f), heartSprite,
                new Color(1f, 0.28f, 0.42f, 1f), true);
            heartsHud.heart2 = CreateHeartImage(canvas.transform, "Heart2", new Vector2(0.14f, 0.93f), heartSprite,
                new Color(1f, 0.28f, 0.42f, 1f), true);

            var crosshair = canvas.AddComponent<CrosshairHud>();
            crosshair.combat = combat;

            var hpBar = bossAnchor.AddComponent<BossHpBar>();
            hpBar.boss = boss;

            var overlay = new GameObject("ReflectOverlay", typeof(RectTransform), typeof(Image));
            overlay.transform.SetParent(canvas.transform, false);
            Stretch(overlay.GetComponent<RectTransform>());
            overlay.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.85f);
            overlay.SetActive(false);
            combat.reflectOverlay = overlay;

            // Curl is procedural 3D EzhidzeCurlBall only - do NOT spawn CurlFX Art quads.
            combat.curlFx = null;

            var finaleLineGo = CreateText(canvas.transform, "FinaleLine", "", 36, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), new Vector2(1100, 100));
            finaleLineGo.gameObject.SetActive(false);
            boss.finaleLine = finaleLineGo;

            var finalePosterGo = new GameObject("FinalePoster", typeof(RectTransform), typeof(RawImage));
            finalePosterGo.transform.SetParent(canvas.transform, false);
            var fRt = finalePosterGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            var fRaw = finalePosterGo.GetComponent<RawImage>();
            fRaw.texture = LoadTex(ArtRoot + "/Cutscenes/WebGL/finale_lo.jpg");
            fRaw.color = Color.white;
            finalePosterGo.SetActive(false);
            boss.finalePoster = finalePosterGo;

            var deathOverlay = new GameObject("DeathOverlay", typeof(RectTransform), typeof(Image));
            deathOverlay.transform.SetParent(canvas.transform, false);
            Stretch(deathOverlay.GetComponent<RectTransform>());
            deathOverlay.GetComponent<Image>().color = new Color(0.05f, 0f, 0.08f, 0.72f);
            deathOverlay.SetActive(false);

            var deathBanner = CreateText(canvas.transform, "DeathBanner", "You died", 48, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), new Vector2(900, 90));
            deathBanner.fontStyle = FontStyle.Bold;
            deathBanner.color = new Color(1f, 0.55f, 0.7f);
            deathBanner.gameObject.SetActive(false);

            var audioGo = new GameObject("AudioDirector");
            var audio = audioGo.AddComponent<AudioDirector>();
            WireAudio(audio);

            var director = arenaRoot.AddComponent<ArenaDirector>();
            director.boss = boss;
            director.playerHealth = health;
            director.playerMotor = motor;
            director.playerSpawn = spawn.transform;
            director.deathBanner = deathBanner;
            director.deathOverlay = deathOverlay;
            director.fallKillY = -0.15f;
            director.fallGraceSeconds = 0f;
            director.escapeRadius = 13.2f;
            director.respawnDelay = 1.6f;

            EditorSceneManager.SaveScene(scene, ArenaPath);
        }

        static GameObject CreatePoisonRain(Transform parent)
        {
            var go = new GameObject("PoisonRainFX");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 18f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = 1.4f;
            main.startSpeed = 0f;
            main.startSize = 0.07f;
            main.startColor = new Color(0.55f, 1f, 0.6f, 0.65f);
            main.gravityModifier = 3.2f;
            main.maxParticles = 1800;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 900f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 0.5f, 26f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 5f;
            r.velocityScale = 0.08f;
            var mat = new Material(Shader.Find("Sprites/Default")) { color = Color.white };
            r.sharedMaterial = mat;
            go.SetActive(false);
            return go;
        }

        static void BuildVolumetricColosseum(Transform root)
        {
            var stone = MakeOpaqueMat(new Color(0.28f, 0.24f, 0.32f), 0.12f, 0.55f,
                LoadTex(ArtRoot + "/Sprites/arena-wall-arch-pieces.png"));
            var stoneDark = MakeOpaqueMat(new Color(0.16f, 0.14f, 0.2f), 0.08f, 0.7f, null);
            var floorMat = MakeOpaqueMat(new Color(0.32f, 0.28f, 0.34f), 0.2f, 0.45f,
                LoadTex(ArtRoot + "/Sprites/arena-floor-ring.png"));
            var seatMat = MakeOpaqueMat(new Color(0.22f, 0.2f, 0.28f), 0.1f, 0.6f, null);
            var neonCyan = MakeUnlitMat(new Color(0.25f, 0.95f, 1f, 1f));
            var neonMagenta = MakeUnlitMat(new Color(1f, 0.25f, 0.85f, 1f));
            var pillarMat = MakeOpaqueMat(new Color(0.34f, 0.3f, 0.4f), 0.25f, 0.4f, null);

            // Thick fighting floor (collider)
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "ArenaFloor";
            floor.transform.SetParent(root);
            floor.transform.position = new Vector3(0f, 0f, 0f);
            floor.transform.localScale = new Vector3(22f, 0.35f, 22f);
            Object.DestroyImmediate(floor.GetComponent<CapsuleCollider>());
            var floorCol = floor.AddComponent<MeshCollider>();
            floorCol.convex = false;
            ApplyMat(floor, floorMat);
            SetLayer(floor, "Arena");

            // Inner lip / curb so player feels the ring edge
            var curb = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            curb.name = "FloorCurb";
            curb.transform.SetParent(root);
            curb.transform.position = new Vector3(0f, 0.25f, 0f);
            curb.transform.localScale = new Vector3(22.6f, 0.2f, 22.6f);
            Object.DestroyImmediate(curb.GetComponent<CapsuleCollider>());
            // Hollow look: thin ring via scaled torus approximation - use outer wall instead.
            ApplyMat(curb, stoneDark);
            // Don't block movement: remove collider on decorative curb visual by making it trigger-less and destroy collider
            Object.DestroyImmediate(curb.GetComponent<Collider>());
            // Actually curb without collider is fine as visual only; hide by scaling thin ring using second mesh.
            curb.SetActive(false);

            // Thick outer wall segments (real cubes with BoxColliders)
            var walls = new GameObject("WallsRing");
            walls.transform.SetParent(root);
            const int wallCount = 16;
            const float wallRadius = 13.5f;
            for (int i = 0; i < wallCount; i++)
            {
                float ang = (i / (float)wallCount) * Mathf.PI * 2f;
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "Wall_" + i;
                wall.transform.SetParent(walls.transform);
                wall.transform.position = new Vector3(Mathf.Sin(ang) * wallRadius, 3.2f, Mathf.Cos(ang) * wallRadius);
                wall.transform.localScale = new Vector3(5.6f, 6.6f, 1.8f); // thick
                wall.transform.rotation = Quaternion.LookRotation(new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)));
                ApplyMat(wall, stone);
                SetLayer(wall, "Arena");

                // Arch cut suggestion: darker inset cube (visual recess)
                var recess = GameObject.CreatePrimitive(PrimitiveType.Cube);
                recess.name = "ArchRecess_" + i;
                recess.transform.SetParent(wall.transform);
                recess.transform.localPosition = new Vector3(0f, -0.15f, -0.55f);
                recess.transform.localScale = new Vector3(0.55f, 0.7f, 0.35f);
                Object.DestroyImmediate(recess.GetComponent<BoxCollider>());
                ApplyMat(recess, stoneDark);

                // Neon strip along top of wall
                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = "NeonStrip_" + i;
                strip.transform.SetParent(wall.transform);
                strip.transform.localPosition = new Vector3(0f, 0.48f, 0.52f);
                strip.transform.localScale = new Vector3(0.92f, 0.04f, 0.08f);
                Object.DestroyImmediate(strip.GetComponent<BoxCollider>());
                ApplyMat(strip, (i % 2 == 0) ? neonCyan : neonMagenta);
            }

            // Pillars between walls
            var pillars = new GameObject("Pillars");
            pillars.transform.SetParent(root);
            for (int i = 0; i < wallCount; i++)
            {
                float ang = ((i + 0.5f) / wallCount) * Mathf.PI * 2f;
                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pillar.name = "Pillar_" + i;
                pillar.transform.SetParent(pillars.transform);
                pillar.transform.position = new Vector3(Mathf.Sin(ang) * 12.2f, 3.5f, Mathf.Cos(ang) * 12.2f);
                pillar.transform.localScale = new Vector3(0.9f, 3.5f, 0.9f);
                ApplyMat(pillar, pillarMat);
                SetLayer(pillar, "Arena");

                // Capital
                var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cap.name = "Capital";
                cap.transform.SetParent(pillar.transform);
                cap.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                cap.transform.localScale = new Vector3(1.6f, 0.18f, 1.6f);
                Object.DestroyImmediate(cap.GetComponent<BoxCollider>());
                ApplyMat(cap, stone);
            }

            // Seating ring (stepped tiers outside fight floor but inside outer wall)
            var seats = new GameObject("SeatingRing");
            seats.transform.SetParent(root);
            for (int tier = 0; tier < 3; tier++)
            {
                float y = 0.6f + tier * 1.1f;
                float rad = 15.5f + tier * 1.35f;
                for (int i = 0; i < 24; i++)
                {
                    float ang = (i / 24f) * Mathf.PI * 2f;
                    var seat = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    seat.name = "Seat_" + tier + "_" + i;
                    seat.transform.SetParent(seats.transform);
                    seat.transform.position = new Vector3(Mathf.Sin(ang) * rad, y, Mathf.Cos(ang) * rad);
                    seat.transform.localScale = new Vector3(2.2f, 0.55f, 1.4f);
                    seat.transform.rotation = Quaternion.LookRotation(new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)));
                    ApplyMat(seat, seatMat);
                    SetLayer(seat, "Arena");
                }
            }

            // Upper gallery ring (visual mass)
            var gallery = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            gallery.name = "UpperGallery";
            gallery.transform.SetParent(root);
            gallery.transform.position = new Vector3(0f, 7.2f, 0f);
            gallery.transform.localScale = new Vector3(30f, 0.4f, 30f);
            Object.DestroyImmediate(gallery.GetComponent<CapsuleCollider>());
            var gCol = gallery.AddComponent<MeshCollider>();
            gCol.convex = false;
            ApplyMat(gallery, stoneDark);
            SetLayer(gallery, "Arena");

            // Inner void under gallery - approximate with inverted scale not possible; leave solid ring look via dark under-trim
            var underTrim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            underTrim.name = "GalleryTrim";
            underTrim.transform.SetParent(root);
            underTrim.transform.position = new Vector3(0f, 6.6f, 0f);
            underTrim.transform.localScale = new Vector3(28.5f, 0.25f, 28.5f);
            Object.DestroyImmediate(underTrim.GetComponent<Collider>());
            ApplyMat(underTrim, neonCyan);

            // Debris blocks (3D, not flat sprites)
            var debrisRoot = new GameObject("DebrisBlocks");
            debrisRoot.transform.SetParent(root);
            var debrisMat = MakeOpaqueMat(new Color(0.4f, 0.36f, 0.42f), 0.15f, 0.5f,
                LoadTex(ArtRoot + "/Sprites/arena-debris-set.png"));
            for (int i = 0; i < 8; i++)
            {
                float ang = (i * 45f + 18f) * Mathf.Deg2Rad;
                float rad = 8.5f + (i % 3) * 0.8f;
                var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
                d.name = "Debris_" + i;
                d.transform.SetParent(debrisRoot.transform);
                d.transform.position = new Vector3(Mathf.Sin(ang) * rad, 0.55f, Mathf.Cos(ang) * rad);
                d.transform.localScale = new Vector3(1.4f + (i % 3) * 0.3f, 0.7f + (i % 2) * 0.5f, 1.1f);
                d.transform.rotation = Quaternion.Euler(0f, i * 30f, (i % 2) * 8f);
                ApplyMat(d, debrisMat);
                SetLayer(d, "Arena");
            }

            // Ground kill volume marker (invisible) - logic is Y-based; add solid safety plane far below? skip.
            // Optional under-arena void visual
            var voidPlane = GameObject.CreatePrimitive(PrimitiveType.Quad);
            voidPlane.name = "AbyssPlane";
            voidPlane.transform.SetParent(root);
            voidPlane.transform.position = new Vector3(0f, -8f, 0f);
            voidPlane.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            voidPlane.transform.localScale = new Vector3(80f, 80f, 1f);
            Object.DestroyImmediate(voidPlane.GetComponent<Collider>());
            ApplyMat(voidPlane, MakeUnlitMat(new Color(0.02f, 0.01f, 0.04f)));
        }

        static void CreatePointLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        static Material MakeOpaqueMat(Color color, float metallic, float smoothness, Texture2D albedo)
        {
            var shader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            var mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (albedo != null)
            {
                mat.mainTexture = albedo;
                mat.color = Color.white;
            }
            return mat;
        }

        static Material MakeUnlitMat(Color color)
        {
            var shader = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = color;
            return mat;
        }

        static void ApplyMat(GameObject go, Material mat)
        {
            var r = go.GetComponent<MeshRenderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        static void WireAudio(AudioDirector audio)
        {
            // Do NOT serialize music / long amb beds into scenes - they live in StreamingAssets
            // and load async (keeps the first WebGL data blob ~14 MB lighter).
            audio.wave1Music = null;
            audio.wave2Music = null;
            audio.wave3Music = null;
            audio.poisonRain = null;
            audio.deathCue = null;
            audio.cubeSlam = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_boss_cube_slam.wav");
            audio.tailImpact = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_boss_tail_impact.wav");
            audio.laser = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_boss_laser.wav");
            audio.clawSwipe = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_boss_claw_swipe.wav");
            audio.bite = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_player_bite.wav");
            audio.curlReflect = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_player_curl_reflect.wav");
            audio.heartLose = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_ui_heart_lose.wav");
            audio.heartGain = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_ui_heart_gain.wav");
        }

        static void SetBuildSettings()
        {
            var scenes = new[]
            {
                new EditorBuildSettingsScene(MenuPath, true),
                new EditorBuildSettingsScene(BootPath, true),
                new EditorBuildSettingsScene(ArenaPath, true)
            };
            EditorBuildSettings.scenes = scenes;
        }

        static GameObject CreateCanvas(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                    typeof(UnityEngine.EventSystems.StandaloneInputModule));
            }
            return go;
        }

        static Text CreateText(Transform parent, string name, string text, int size, TextAnchor anchor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = sizeDelta;
            rt.anchoredPosition = Vector2.zero;
            var t = go.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                     ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static Button CreateButton(Transform parent, string name, string label, Vector2 anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(160, 44);
            go.GetComponent<Image>().color = new Color(0.12f, 0.14f, 0.22f, 0.92f);
            var txt = CreateText(go.transform, "Label", label, 22, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero);
            Stretch(txt.rectTransform);
            return go.GetComponent<Button>();
        }

        static string ResolveBossBodySprite()
        {
            string[] candidates =
            {
                ArtRoot + "/Sprites/arkavrik-fullbody.png",
                ArtRoot + "/Sprites/arkavrik-full-body.png",
                ArtRoot + "/Sprites/arkavrik-roar-full.png",
                ArtRoot + "/Sprites/arkavrik-roar-bust.png"
            };
            foreach (var c in candidates)
            {
                if (File.Exists(c)) return c;
            }
            return ArtRoot + "/Sprites/arkavrik-roar-bust.png";
        }

        static Image CreateHeartImage(Transform parent, string name, Vector2 anchor, Sprite sprite,
            Color color, bool filled)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(72, 72);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            if (filled)
            {
                img.type = Image.Type.Filled;
                img.fillMethod = Image.FillMethod.Horizontal;
                img.fillOrigin = (int)Image.OriginHorizontal.Left;
                img.fillAmount = 1f;
            }
            else
            {
                img.type = Image.Type.Simple;
            }
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static GameObject CreateBillboard(string name, string spritePath, Vector3 pos, Vector3 scale, Color fallback)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<MeshCollider>());
            ApplySpriteMaterial(go, spritePath, fallback);
            return go;
        }

        static GameObject CreateVfxQuad(string name, string spritePath, Vector3 pos, Vector3 scale)
        {
            var go = CreateBillboard(name, spritePath, pos, scale, Color.white);
            go.SetActive(false);
            return go;
        }

        static void ApplySpriteMaterial(GameObject go, string path, Color fallback)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            ConfigureSpriteImporter(path);
            var shader = Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            var tex = LoadTex(path);
            if (tex != null)
            {
                mat.mainTexture = tex;
                mat.color = Color.white;
                // Transparent queue so alpha punches through in Game view.
                mat.renderQueue = 3000;
            }
            else
            {
                // Opaque fallback - never leave missing-texture checkerboard.
                mat = MakeOpaqueMat(fallback, 0f, 0.4f, null);
            }
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static void CreateBiteable(Transform parent, string name, Vector3 localPos, Vector3 size, string id, float mult)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.tag = "Biteable";
            SetLayer(go, "Biteable");
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            var part = go.AddComponent<BiteablePart>();
            part.partId = id;
            part.damageMultiplier = mult;
        }

        static BossHitZone CreateHitZone(Transform parent, string name, BossAttackKind kind, float damage,
            Vector3 localPos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.tag = "BossHit";
            SetLayer(go, "BossHit");
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            box.enabled = false;
            var zone = go.AddComponent<BossHitZone>();
            zone.kind = kind;
            zone.damage = damage;
            return zone;
        }

        static void SetLayer(GameObject go, string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer >= 0) go.layer = layer;
        }
    }
}
#endif
