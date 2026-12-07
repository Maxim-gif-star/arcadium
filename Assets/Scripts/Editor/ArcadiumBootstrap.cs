#if UNITY_EDITOR
using System.IO;
using System.Linq;
using Arcadium;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Arcadium.Editor
{
    public static class ArcadiumBootstrap
    {
        const string BootPath = "Assets/Scenes/Boot.unity";
        const string ArenaPath = "Assets/Scenes/Arena.unity";
        const string ArtRoot = "Assets/Arcadium/Art";
        const string AudioRoot = "Assets/Arcadium/Audio";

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
            BindAudioResources();
            CreateBootScene();
            CreateArenaScene();
            SetBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[Arcadium] Boot + Arena scenes built. Open Boot and press Play.");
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
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, ManagedStrippingLevel.High);
            // Multithreading left off (jam / itch default).
        }

        static void BindAudioResources()
        {
            // Copy/reference key clips into Resources for runtime auto-wire if inspector refs missing.
            CopyToResources(AudioRoot + "/Music/menacing-otherworld.mp3", "Resources/bgm_wave1.mp3");
            CopyToResources(AudioRoot + "/Music/the-9th-circle.mp3", "Resources/bgm_wave2.mp3");
            CopyToResources(AudioRoot + "/Music/heavy-boss-battle-1.ogg", "Resources/bgm_wave3.ogg");
            CopyToResources(AudioRoot + "/SFX/sfx_boss_cube_slam.wav", "Resources/sfx_boss_cube_slam.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_boss_tail_impact.wav", "Resources/sfx_boss_tail_impact.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_boss_laser.wav", "Resources/sfx_boss_laser.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_boss_claw_swipe.wav", "Resources/sfx_boss_claw_swipe.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_player_bite.wav", "Resources/sfx_player_bite.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_player_curl_reflect.wav", "Resources/sfx_player_curl_reflect.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_ui_heart_lose.wav", "Resources/sfx_ui_heart_lose.wav");
            CopyToResources(AudioRoot + "/SFX/sfx_ui_heart_gain.wav", "Resources/sfx_ui_heart_gain.wav");
            CopyToResources(AudioRoot + "/SFX/amb_poison_rain_loop.wav", "Resources/amb_poison_rain_loop.wav");
            CopyToResources(AudioRoot + "/SFX/mus_cue_arkavrik_death_bed.wav", "Resources/mus_cue_arkavrik_death_bed.wav");
            CopyToResources(ArtRoot + "/Cutscenes/WebGL/intro_lo.jpg", "Resources/intro_lo.jpg");
            CopyToResources(ArtRoot + "/Cutscenes/WebGL/confront_lo.jpg", "Resources/confront_lo.jpg");
            CopyToResources(ArtRoot + "/Cutscenes/WebGL/finale_lo.jpg", "Resources/finale_lo.jpg");
            AssetDatabase.Refresh();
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
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Sprite LoadSprite(string path)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) return null;
            string assetPath = AssetDatabase.GetAssetPath(tex);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 100;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        static void CreateBootScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            foreach (var cam in Object.FindObjectsOfType<Camera>())
                Object.DestroyImmediate(cam.gameObject);
            foreach (var light in Object.FindObjectsOfType<Light>())
                Object.DestroyImmediate(light.gameObject);

            var root = new GameObject("BootRoot");
            var canvasGo = CreateCanvas("BootCanvas");
            canvasGo.transform.SetParent(root.transform);

            var posterGo = new GameObject("BootPoster", typeof(RectTransform), typeof(RawImage));
            posterGo.transform.SetParent(canvasGo.transform, false);
            var posterRt = posterGo.GetComponent<RectTransform>();
            Stretch(posterRt);
            var poster = posterGo.GetComponent<RawImage>();
            poster.color = Color.white;
            poster.texture = LoadTex(ArtRoot + "/Cutscenes/WebGL/intro_lo.jpg")
                             ?? LoadTex("Assets/Resources/intro_lo.jpg");

            var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            dim.transform.SetParent(canvasGo.transform, false);
            Stretch(dim.GetComponent<RectTransform>());
            dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);

            var title = CreateText(canvasGo.transform, "Title", "ARCADIUM", 64, TextAnchor.UpperCenter,
                new Vector2(0.5f, 0.92f), new Vector2(0.5f, 0.92f), new Vector2(900, 80));
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(0.75f, 0.9f, 1f);

            var status = CreateText(canvasGo.transform, "Status", "Loading…", 28, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0.18f), new Vector2(0.5f, 0.18f), new Vector2(1000, 60));

            var skip = CreateButton(canvasGo.transform, "SkipButton", "Skip", new Vector2(0.72f, 0.08f));
            var cont = CreateButton(canvasGo.transform, "ContinueButton", "Continue", new Vector2(0.88f, 0.08f));

            var boot = root.AddComponent<BootController>();
            boot.poster = poster;
            boot.statusText = status;
            boot.skipButton = skip;
            boot.continueButton = cont;
            boot.introLo = LoadTex(ArtRoot + "/Cutscenes/WebGL/intro_lo.jpg");
            boot.confrontLo = LoadTex(ArtRoot + "/Cutscenes/WebGL/confront_lo.jpg");
            boot.arenaSceneName = "Arena";

            EditorSceneManager.SaveScene(scene, BootPath);
        }

        static void CreateArenaScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            // Keep directional light; replace camera with player camera.
            foreach (var oldCam in Object.FindObjectsOfType<Camera>())
                Object.DestroyImmediate(oldCam.gameObject);

            var light = Object.FindObjectOfType<Light>();
            if (light != null)
            {
                light.color = new Color(0.75f, 0.7f, 0.95f);
                light.intensity = 1.1f;
                light.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.18f, 0.14f, 0.22f);

            var arenaRoot = new GameObject("ArenaRoot");

            // Floor
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "FloorRing";
            floor.transform.SetParent(arenaRoot.transform);
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(18f, 0.15f, 18f);
            Object.DestroyImmediate(floor.GetComponent<CapsuleCollider>());
            var floorCol = floor.AddComponent<MeshCollider>();
            floorCol.convex = false;
            ApplySpriteMaterial(floor, ArtRoot + "/Sprites/arena-floor-ring.png", new Color(0.25f, 0.22f, 0.28f));
            SetLayer(floor, "Arena");

            // Walls ring (billboard quads)
            var walls = new GameObject("WallsRing");
            walls.transform.SetParent(arenaRoot.transform);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * 45f * Mathf.Deg2Rad;
                var wall = CreateBillboard("Wall_" + i, ArtRoot + "/Sprites/arena-wall-arch-pieces.png",
                    new Vector3(Mathf.Sin(ang) * 14f, 3.5f, Mathf.Cos(ang) * 14f),
                    new Vector3(6f, 7f, 1f), new Color(0.35f, 0.3f, 0.45f));
                wall.transform.SetParent(walls.transform);
                wall.transform.LookAt(new Vector3(0f, 3.5f, 0f));
                wall.transform.Rotate(0f, 180f, 0f);
            }

            // Debris
            var debrisRoot = new GameObject("DebrisFar");
            debrisRoot.transform.SetParent(arenaRoot.transform);
            for (int i = 0; i < 6; i++)
            {
                float ang = (i * 60f + 20f) * Mathf.Deg2Rad;
                var d = CreateBillboard("Debris_" + i, ArtRoot + "/Sprites/arena-debris-set.png",
                    new Vector3(Mathf.Sin(ang) * 10f, 0.8f, Mathf.Cos(ang) * 10f),
                    new Vector3(2.2f, 1.6f, 1f), new Color(0.4f, 0.38f, 0.42f));
                d.transform.SetParent(debrisRoot.transform);
                d.transform.LookAt(new Vector3(0f, 0.8f, 0f));
                d.transform.Rotate(0f, 180f, 0f);
            }

            // Boss
            var bossAnchor = new GameObject("BossAnchor");
            bossAnchor.transform.SetParent(arenaRoot.transform);
            bossAnchor.transform.position = new Vector3(0f, 0f, 0f);

            var platform = CreateBillboard("CubePlatform", ArtRoot + "/Sprites/arkavrik-cube-platform.png",
                new Vector3(0f, 2.2f, 0f), new Vector3(5f, 5f, 1f), new Color(0.4f, 0.2f, 0.7f));
            platform.transform.SetParent(bossAnchor.transform);
            platform.transform.rotation = Quaternion.Euler(70f, 0f, 0f);

            var body = CreateBillboard("ArkavrikBody", ArtRoot + "/Sprites/arkavrik-roar-bust.png",
                new Vector3(0f, 5.5f, 1.5f), new Vector3(10f, 10f, 1f), new Color(0.55f, 0.25f, 0.75f));
            body.transform.SetParent(bossAnchor.transform);
            body.tag = "Boss";
            SetLayer(body, "Boss");

            var boss = bossAnchor.AddComponent<BossController>();
            boss.platform = platform.transform;
            boss.bodyBillboard = body.transform;
            boss.maxHp = 40f;
            boss.hp = 40f;

            // Biteables
            CreateBiteable(body.transform, "Boss_Biteable_Chest", new Vector3(0f, 0f, -0.2f), new Vector3(3f, 3f, 2f), "chest", 1.2f);
            CreateBiteable(body.transform, "Boss_Biteable_Arm", new Vector3(2.5f, -1f, -0.2f), new Vector3(2f, 2.5f, 2f), "arm", 1f);

            // Hit zones
            boss.cubeZone = CreateHitZone(bossAnchor.transform, "Boss_Hit_Cube", BossAttackKind.CubeSlam, 0.5f,
                new Vector3(0f, 0.5f, 0f), new Vector3(10f, 1.2f, 10f));
            boss.tailZone = CreateHitZone(bossAnchor.transform, "Boss_Hit_Tail", BossAttackKind.Tail, 1f,
                new Vector3(0f, 1.2f, -4f), new Vector3(8f, 2f, 4f));
            boss.laserZone = CreateHitZone(bossAnchor.transform, "Boss_Hit_LaserOrigin", BossAttackKind.Laser, 1.5f,
                new Vector3(0f, 5.2f, 2f), new Vector3(1.5f, 1.5f, 14f));
            boss.clawZone = CreateHitZone(bossAnchor.transform, "Boss_Hit_Claws", BossAttackKind.Claw, 1f,
                new Vector3(2f, 1.5f, 2f), new Vector3(4f, 2f, 4f));

            boss.slamVfx = CreateVfxQuad("VFX_Slam", ArtRoot + "/Sprites/vfx-cube-slam-ripple.png",
                new Vector3(0f, 0.08f, 0f), new Vector3(8f, 8f, 1f));
            boss.slamVfx.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            boss.laserVfx = CreateVfxQuad("VFX_Laser", ArtRoot + "/Sprites/vfx-laser-beam.png",
                new Vector3(0f, 5.2f, 2f), new Vector3(0.4f, 0.4f, 8f));
            boss.clawVfx = CreateVfxQuad("VFX_Claw", ArtRoot + "/Sprites/vfx-claw-slash.png",
                new Vector3(2f, 2f, 3f), new Vector3(3f, 2f, 1f));
            boss.poisonRainFx = CreateVfxQuad("VFX_PoisonRain", ArtRoot + "/Sprites/vfx-poison-rain-sheet.png",
                new Vector3(0f, 8f, 0f), new Vector3(20f, 12f, 1f));
            boss.poisonRainFx.SetActive(false);

            // Player
            var spawn = new GameObject("PlayerSpawn");
            spawn.transform.position = new Vector3(0f, 1.1f, -8f);

            var player = new GameObject("Player");
            player.tag = "Player";
            SetLayer(player, "Player");
            player.transform.position = spawn.transform.position;
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);

            var camGo = new GameObject("FPSCamera");
            camGo.transform.SetParent(player.transform);
            camGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 80f;
            cam.nearClipPlane = 0.05f;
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
            heartsHud.heart1 = CreateHeartImage(canvas.transform, "Heart1", new Vector2(0.08f, 0.92f));
            heartsHud.heart2 = CreateHeartImage(canvas.transform, "Heart2", new Vector2(0.14f, 0.92f));

            var overlay = new GameObject("ReflectOverlay", typeof(RectTransform), typeof(Image));
            overlay.transform.SetParent(canvas.transform, false);
            Stretch(overlay.GetComponent<RectTransform>());
            var overlayImg = overlay.GetComponent<Image>();
            overlayImg.color = new Color(0f, 0f, 0f, 0.85f);
            overlay.SetActive(false);
            combat.reflectOverlay = overlay;

            var curl = CreateVfxQuad("CurlFX", ArtRoot + "/Sprites/vfx-curl-ball.png",
                Vector3.zero, new Vector3(1.2f, 1.2f, 1f));
            curl.transform.SetParent(camGo.transform, false);
            curl.transform.localPosition = new Vector3(0f, 0f, 0.8f);
            curl.SetActive(false);
            combat.curlFx = curl;

            var finaleLineGo = CreateText(canvas.transform, "FinaleLine", "", 36, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), new Vector2(1100, 100));
            finaleLineGo.gameObject.SetActive(false);
            boss.finaleLine = finaleLineGo;

            var finalePosterGo = new GameObject("FinalePoster", typeof(RectTransform), typeof(RawImage));
            finalePosterGo.transform.SetParent(canvas.transform, false);
            var fRt = finalePosterGo.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.15f, 0.12f);
            fRt.anchorMax = new Vector2(0.85f, 0.48f);
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            var fRaw = finalePosterGo.GetComponent<RawImage>();
            fRaw.texture = LoadTex(ArtRoot + "/Cutscenes/WebGL/finale_lo.jpg");
            fRaw.color = Color.white;
            finalePosterGo.SetActive(false);
            boss.finalePoster = finalePosterGo;

            // Audio director in scene
            var audioGo = new GameObject("AudioDirector");
            var audio = audioGo.AddComponent<AudioDirector>();
            WireAudio(audio);

            var director = arenaRoot.AddComponent<ArenaDirector>();
            director.boss = boss;
            director.playerHealth = health;
            director.playerMotor = motor;

            EditorSceneManager.SaveScene(scene, ArenaPath);
        }

        static void WireAudio(AudioDirector audio)
        {
            audio.wave1Music = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/Music/menacing-otherworld.mp3");
            audio.wave2Music = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/Music/the-9th-circle.mp3");
            audio.wave3Music = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/Music/heavy-boss-battle-1.ogg");
            audio.cubeSlam = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_boss_cube_slam.wav");
            audio.tailImpact = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_boss_tail_impact.wav");
            audio.laser = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_boss_laser.wav");
            audio.clawSwipe = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_boss_claw_swipe.wav");
            audio.bite = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_player_bite.wav");
            audio.curlReflect = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_player_curl_reflect.wav");
            audio.heartLose = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_ui_heart_lose.wav");
            audio.heartGain = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/sfx_ui_heart_gain.wav");
            audio.poisonRain = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/amb_poison_rain_loop.wav");
            audio.deathCue = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "/SFX/mus_cue_arkavrik_death_bed.wav");
        }

        static void SetBuildSettings()
        {
            var scenes = new[]
            {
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
                var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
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
            go.GetComponent<Image>().color = new Color(0.15f, 0.18f, 0.28f, 0.9f);
            var txt = CreateText(go.transform, "Label", label, 22, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero);
            Stretch(txt.rectTransform);
            return go.GetComponent<Button>();
        }

        static Image CreateHeartImage(Transform parent, string name, Vector2 anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.sizeDelta = new Vector2(48, 48);
            var img = go.GetComponent<Image>();
            img.color = new Color(0.95f, 0.25f, 0.35f, 1f);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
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
            var shader = Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            var tex = LoadTex(path);
            if (tex != null)
            {
                mat.mainTexture = tex;
                mat.color = Color.white;
            }
            else
            {
                mat.color = fallback;
            }
            renderer.sharedMaterial = mat;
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
