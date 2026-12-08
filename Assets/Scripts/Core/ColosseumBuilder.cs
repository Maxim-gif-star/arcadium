using UnityEngine;

namespace Arcadium
{
    /// <summary>
    /// Real 3D colosseum: thick podium wall with solid colliders enclosing the pit, arcades, pilasters,
    /// stepped cavea, ruined outer facade, braziers and a tall invisible safety barrier.
    /// Floor top surface is exactly y = 0 so the kill plane can sit a hair below it.
    /// </summary>
    public static class ColosseumBuilder
    {
        public const float PlayRadius = 12.6f;
        public const float WallOuterRadius = 14.4f;
        public const float WallHeight = 4.6f;
        public const float FloorTopY = 0f;

        static readonly string ArenaLayer = "Arena";

        public static GameObject Build(Transform parent, Texture wallTex, Texture floorTex, Texture debrisTex)
        {
            var root = new GameObject("Colosseum");
            root.transform.SetParent(parent, false);

            var stone = ArcFx.Lit(new Color(0.34f, 0.29f, 0.38f), 0.12f, 0.1f, wallTex);
            var stoneDark = ArcFx.Lit(new Color(0.17f, 0.14f, 0.22f), 0.08f, 0.1f);
            var stoneLight = ArcFx.Lit(new Color(0.42f, 0.37f, 0.46f), 0.15f, 0.1f);
            var voidMat = ArcFx.Lit(new Color(0.03f, 0.02f, 0.06f), 0.05f, 0f);
            var seatA = ArcFx.Lit(new Color(0.25f, 0.22f, 0.32f), 0.1f, 0.05f);
            var seatB = ArcFx.Lit(new Color(0.2f, 0.17f, 0.27f), 0.1f, 0.05f);
            var floorMat = ArcFx.Lit(new Color(0.36f, 0.31f, 0.4f), 0.25f, 0.05f, floorTex);
            var neonCyan = ArcFx.Glow(new Color(0.25f, 0.95f, 1f));
            var neonMagenta = ArcFx.Glow(new Color(1f, 0.25f, 0.85f));
            var flameMat = ArcFx.Glow(new Color(1f, 0.55f, 0.15f));

            BuildFloor(root.transform, floorMat, neonCyan, neonMagenta);
            BuildPodiumWall(root.transform, stone, stoneDark, stoneLight, voidMat, neonCyan, neonMagenta);
            BuildCavea(root.transform, seatA, seatB, neonCyan, neonMagenta);
            BuildFacade(root.transform, stone, stoneDark, voidMat);
            BuildBarrier(root.transform);
            BuildBraziers(root.transform, stoneDark, flameMat);
            BuildDebris(root.transform, stoneLight, debrisTex);

            SetStatic(root);
            return root;
        }

        /// <summary>
        /// Play Mode / legacy scene: replace old cylinder pilasters + cube clutter with classical columns
        /// and ruined drums without requiring a full scene rebuild.
        /// </summary>
        public static void UpgradeIfNeeded(Transform arenaRoot)
        {
            if (arenaRoot == null) return;
            var colo = arenaRoot.Find("Colosseum");
            if (colo == null) return;

            var decor = colo.Find("PodiumDecor");
            bool needsColumns = decor != null && decor.Find("Pilaster_0") != null && decor.Find("ColPlinth_0") == null;
            var debris = colo.Find("CoverAndDebris");
            bool needsDebris = debris != null && debris.Find("Block_0") != null;

            if (!needsColumns && !needsDebris) return;

            var stone = ArcFx.Lit(new Color(0.34f, 0.29f, 0.38f), 0.12f, 0.1f);
            var stoneDark = ArcFx.Lit(new Color(0.17f, 0.14f, 0.22f), 0.08f, 0.1f);
            var stoneLight = ArcFx.Lit(new Color(0.42f, 0.37f, 0.46f), 0.15f, 0.1f);

            if (needsColumns)
            {
                for (int i = decor.childCount - 1; i >= 0; i--)
                {
                    var ch = decor.GetChild(i);
                    string n = ch.name;
                    if (n.StartsWith("Pilaster_") || n.StartsWith("PilasterBase_") || n.StartsWith("PilasterCap_"))
                        ArcFx.Kill(ch.gameObject);
                }
                const int count = 28;
                float innerFaceR = PlayRadius;
                for (int i = 0; i < count; i++)
                {
                    float seam = (i + 0.5f) / count * Mathf.PI * 2f;
                    float seamYaw = seam * Mathf.Rad2Deg;
                    Vector3 colBase = Ring(seam, innerFaceR - 0.15f, 0f);
                    ArcFx.Prim(PrimitiveType.Cube, "ColPlinth_" + i, decor,
                        colBase + Vector3.up * 0.22f, new Vector3(0f, seamYaw, 0f),
                        new Vector3(1.15f, 0.44f, 1.15f), stoneDark, true, ArenaLayer);
                    ArcFx.Prim(PrimitiveType.Cylinder, "ColShaft_" + i, decor,
                        colBase + Vector3.up * 2.15f, new Vector3(0f, seamYaw, 0f),
                        new Vector3(0.72f, 1.85f, 0.72f), stoneLight, true, ArenaLayer);
                    for (int f = 0; f < 4; f++)
                    {
                        float fa = seam + f * (Mathf.PI * 0.5f);
                        ArcFx.Prim(PrimitiveType.Cube, "ColFlute_" + i + "_" + f, decor,
                            Ring(fa, innerFaceR - 0.15f + 0.34f, 2.15f), new Vector3(0f, fa * Mathf.Rad2Deg, 0f),
                            new Vector3(0.08f, 3.4f, 0.08f), stone);
                    }
                    ArcFx.Prim(PrimitiveType.Cylinder, "ColNeck_" + i, decor,
                        colBase + Vector3.up * 4.05f, new Vector3(0f, seamYaw, 0f),
                        new Vector3(0.78f, 0.12f, 0.78f), stoneDark, true, ArenaLayer);
                    ArcFx.Prim(PrimitiveType.Cube, "ColAbacus_" + i, decor,
                        colBase + Vector3.up * 4.35f, new Vector3(0f, seamYaw, 0f),
                        new Vector3(1.25f, 0.28f, 1.25f), stoneDark, true, ArenaLayer);
                    ArcFx.Prim(PrimitiveType.Cylinder, "ColEchinus_" + i, decor,
                        colBase + Vector3.up * 4.18f, new Vector3(0f, seamYaw, 0f),
                        new Vector3(1.05f, 0.16f, 1.05f), stoneLight, true, ArenaLayer);
                }
            }

            EnsureColumnColliders(colo);

            if (needsDebris)
            {
                ArcFx.Kill(debris.gameObject);
                BuildDebris(colo, stoneLight, null);
            }
        }

        /// <summary>
        /// Runtime: any ColPlinth / ColShaft / ColAbacus without a non-trigger collider gets one
        /// so the player cannot walk through decorative columns in older scenes.
        /// </summary>
        public static void EnsureColumnColliders(Transform coloRoot)
        {
            if (coloRoot == null) return;
            foreach (var t in coloRoot.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                bool structural = n.StartsWith("ColPlinth_") || n.StartsWith("ColShaft_")
                    || n.StartsWith("ColAbacus_") || n.StartsWith("ColNeck_")
                    || n.StartsWith("ColEchinus_") || n.StartsWith("Pilaster_");
                if (!structural) continue;

                var col = t.GetComponent<Collider>();
                if (col == null)
                {
                    // BoxCollider auto-fits mesh bounds; non-trigger so CharacterController collides.
                    var box = t.gameObject.AddComponent<BoxCollider>();
                    box.isTrigger = false;
                    col = box;
                }
                else
                {
                    col.isTrigger = false;
                    col.enabled = true;
                }
                ArcFx.SafeLayer(t.gameObject, ArenaLayer);
            }
        }

        static void SetStatic(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                // Braziers keep their lights dynamic; everything else is static for batching.
                if (t.GetComponent<Light>() == null) t.gameObject.isStatic = true;
            }
        }

        // Stamp: slice-waves-peace-v25 — thicker floor so feet cannot punch through the texture.
        public const float FloorThickness = 2.4f;

        static void BuildFloor(Transform root, Material floorMat, Material neonCyan, Material neonMagenta)
        {
            // Visual slab: top face stays at FloorTopY (0); thickness extends downward.
            float half = FloorThickness * 0.5f;
            var floor = ArcFx.Prim(PrimitiveType.Cylinder, "ArenaFloor", root,
                new Vector3(0f, -half, 0f), Vector3.zero,
                new Vector3(29.2f, half, 29.2f), floorMat, false, ArenaLayer);

            // Wide solid collider under the walk surface (top at y=0).
            var solid = new GameObject("FloorSolid");
            solid.transform.SetParent(root, false);
            solid.transform.localPosition = new Vector3(0f, -half, 0f);
            var box = solid.AddComponent<BoxCollider>();
            box.size = new Vector3(70f, FloorThickness, 70f);
            ArcFx.SafeLayer(solid, ArenaLayer);

            MakeFloorRing(root, "FloorRing_Inner", 3.5f, new Color(0.25f, 0.95f, 1f, 0.9f), 0.14f);
            MakeFloorRing(root, "FloorRing_Mid", 7.2f, new Color(0.6f, 0.35f, 1f, 0.55f), 0.1f);
            MakeFloorRing(root, "FloorRing_Outer", 11.9f, new Color(1f, 0.25f, 0.85f, 0.85f), 0.14f);
        }

        /// <summary>Runtime thicken for already-baked Arena scenes without a full rebuild.</summary>
        public static void EnsureThickFloor(Transform arenaRoot)
        {
            if (arenaRoot == null) return;
            var colo = arenaRoot.Find("Colosseum");
            if (colo == null) return;
            float half = FloorThickness * 0.5f;

            var floor = colo.Find("ArenaFloor");
            if (floor != null)
            {
                floor.localPosition = new Vector3(0f, -half, 0f);
                var s = floor.localScale;
                // Unity cylinder default height is 2 → world thickness = 2 * scale.y.
                floor.localScale = new Vector3(Mathf.Max(s.x, 29.2f), half, Mathf.Max(s.z, 29.2f));
            }

            var solid = colo.Find("FloorSolid");
            if (solid != null)
            {
                solid.localPosition = new Vector3(0f, -half, 0f);
                var box = solid.GetComponent<BoxCollider>();
                if (box != null) box.size = new Vector3(70f, FloorThickness, 70f);
            }
        }

        static void MakeFloorRing(Transform root, string name, float radius, Color color, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 0.015f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.alignment = LineAlignment.TransformZ;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            const int n = 72;
            lr.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            lr.sharedMaterial = ArcFx.Translucent(Color.white);
            lr.startColor = color;
            lr.endColor = color;
        }

        static Vector3 Ring(float angle, float radius, float y)
        {
            return new Vector3(Mathf.Sin(angle) * radius, y, Mathf.Cos(angle) * radius);
        }

        static float ChordWidth(float radius, int count)
        {
            return 2f * radius * Mathf.Tan(Mathf.PI / count) + 0.06f;
        }

        static void BuildPodiumWall(Transform root, Material stone, Material stoneDark, Material stoneLight,
            Material voidMat, Material neonCyan, Material neonMagenta)
        {
            var walls = new GameObject("PodiumWall");
            walls.transform.SetParent(root, false);
            var decor = new GameObject("PodiumDecor");
            decor.transform.SetParent(root, false);

            const int count = 28;
            const float thick = 1.8f;
            float centerR = WallOuterRadius - thick * 0.5f;
            float innerFaceR = PlayRadius;

            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                float yaw = a * Mathf.Rad2Deg;
                float w = ChordWidth(WallOuterRadius, count);

                // Solid wall segment - the real collider enclosing the pit.
                ArcFx.Prim(PrimitiveType.Cube, "Wall_" + i, walls.transform,
                    Ring(a, centerR, WallHeight * 0.5f), new Vector3(0f, yaw, 0f),
                    new Vector3(w, WallHeight, thick), stone, true, ArenaLayer);

                // Arched bay on the inner face: dark rectangle topped by a dark disc.
                float faceR = innerFaceR - 0.05f;
                ArcFx.Prim(PrimitiveType.Cube, "ArchPanel_" + i, decor.transform,
                    Ring(a, faceR, 1.5f), new Vector3(0f, yaw, 0f), new Vector3(1.6f, 2.4f, 0.1f), voidMat);
                var disc = ArcFx.Prim(PrimitiveType.Cylinder, "ArchTop_" + i, decor.transform,
                    Ring(a, faceR, 2.7f), new Vector3(90f, yaw, 0f), new Vector3(1.6f, 0.05f, 1.6f), voidMat);
                disc.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);

                // Glow strip over the arch.
                ArcFx.Prim(PrimitiveType.Cube, "ArchGlow_" + i, decor.transform,
                    Ring(a, faceR - 0.02f, 3.65f), new Vector3(0f, yaw, 0f), new Vector3(1.9f, 0.07f, 0.06f),
                    (i % 2 == 0) ? neonCyan : neonMagenta);

                // Classical column: plinth + shaft + capital (reads as colosseum, not raw cylinders).
                float seam = (i + 0.5f) / count * Mathf.PI * 2f;
                float seamYaw = seam * Mathf.Rad2Deg;
                Vector3 colBase = Ring(seam, innerFaceR - 0.15f, 0f);
                // Structural parts keep non-trigger colliders so the player cannot walk through.
                ArcFx.Prim(PrimitiveType.Cube, "ColPlinth_" + i, decor.transform,
                    colBase + Vector3.up * 0.22f, new Vector3(0f, seamYaw, 0f),
                    new Vector3(1.15f, 0.44f, 1.15f), stoneDark, true, ArenaLayer);
                ArcFx.Prim(PrimitiveType.Cylinder, "ColShaft_" + i, decor.transform,
                    colBase + Vector3.up * 2.15f, new Vector3(0f, seamYaw, 0f),
                    new Vector3(0.72f, 1.85f, 0.72f), stoneLight, true, ArenaLayer);
                // Fluting suggestion - thin vertical ribs (visual only).
                for (int f = 0; f < 4; f++)
                {
                    float fa = seam + f * (Mathf.PI * 0.5f);
                    ArcFx.Prim(PrimitiveType.Cube, "ColFlute_" + i + "_" + f, decor.transform,
                        Ring(fa, innerFaceR - 0.15f + 0.34f, 2.15f), new Vector3(0f, fa * Mathf.Rad2Deg, 0f),
                        new Vector3(0.08f, 3.4f, 0.08f), stone);
                }
                ArcFx.Prim(PrimitiveType.Cylinder, "ColNeck_" + i, decor.transform,
                    colBase + Vector3.up * 4.05f, new Vector3(0f, seamYaw, 0f),
                    new Vector3(0.78f, 0.12f, 0.78f), stoneDark, true, ArenaLayer);
                ArcFx.Prim(PrimitiveType.Cube, "ColAbacus_" + i, decor.transform,
                    colBase + Vector3.up * 4.35f, new Vector3(0f, seamYaw, 0f),
                    new Vector3(1.25f, 0.28f, 1.25f), stoneDark, true, ArenaLayer);
                ArcFx.Prim(PrimitiveType.Cylinder, "ColEchinus_" + i, decor.transform,
                    colBase + Vector3.up * 4.18f, new Vector3(0f, seamYaw, 0f),
                    new Vector3(1.05f, 0.16f, 1.05f), stoneLight, true, ArenaLayer);

                // Cornice ledge on top (visual only).
                ArcFx.Prim(PrimitiveType.Cube, "Cornice_" + i, decor.transform,
                    Ring(a, centerR - 0.45f, WallHeight + 0.17f), new Vector3(0f, yaw, 0f),
                    new Vector3(w + 0.2f, 0.34f, thick + 0.9f), stoneLight);
            }
        }

        static void BuildCavea(Transform root, Material seatA, Material seatB, Material neonCyan, Material neonMagenta)
        {
            var cavea = new GameObject("Cavea");
            cavea.transform.SetParent(root, false);
            const int count = 40;
            for (int tier = 0; tier < 6; tier++)
            {
                float r = WallOuterRadius + tier * 1.1f;
                float top = WallHeight + 0.15f + tier * 1.0f;
                float depth = 1.3f;
                for (int i = 0; i < count; i++)
                {
                    float a = i / (float)count * Mathf.PI * 2f;
                    float yaw = a * Mathf.Rad2Deg;
                    ArcFx.Prim(PrimitiveType.Cube, "Tier" + tier + "_" + i, cavea.transform,
                        Ring(a, r, top * 0.5f), new Vector3(0f, yaw, 0f),
                        new Vector3(ChordWidth(r + depth * 0.5f, count), top, depth),
                        ((i + tier) % 2 == 0) ? seatA : seatB, true, ArenaLayer);

                    if (tier == 1 || tier == 4)
                    {
                        ArcFx.Prim(PrimitiveType.Cube, "TierGlow" + tier + "_" + i, cavea.transform,
                            Ring(a, r - depth * 0.5f - 0.03f, top - 0.12f), new Vector3(0f, yaw, 0f),
                            new Vector3(ChordWidth(r, count) * 0.9f, 0.06f, 0.05f),
                            tier == 1 ? neonCyan : neonMagenta);
                    }
                }
            }
        }

        static void BuildFacade(Transform root, Material stone, Material stoneDark, Material voidMat)
        {
            var facade = new GameObject("RuinedFacade");
            facade.transform.SetParent(root, false);
            const int count = 44;
            const float r = 22.6f;
            const float thick = 1.8f;
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                float yaw = a * Mathf.Rad2Deg;
                // Deterministic "ruined" skyline.
                float rnd = Mathf.Abs(Mathf.Sin(i * 12.9898f));
                float h = 12.5f + rnd * 5.5f;
                ArcFx.Prim(PrimitiveType.Cube, "Facade_" + i, facade.transform,
                    Ring(a, r, h * 0.5f), new Vector3(0f, yaw, 0f),
                    new Vector3(ChordWidth(r + thick * 0.5f, count), h, thick),
                    (i % 3 == 0) ? stoneDark : stone, true, ArenaLayer);

                float faceR = r - thick * 0.5f - 0.04f;
                for (int row = 0; row < 2; row++)
                {
                    float baseY = 10.2f + row * 3.6f;
                    if (baseY + 3.2f > h) continue;
                    ArcFx.Prim(PrimitiveType.Cube, "FacadeWin_" + i + "_" + row, facade.transform,
                        Ring(a, faceR, baseY + 1.1f), new Vector3(0f, yaw, 0f), new Vector3(1.4f, 2.2f, 0.1f), voidMat);
                    var disc = ArcFx.Prim(PrimitiveType.Cylinder, "FacadeArch_" + i + "_" + row, facade.transform,
                        Ring(a, faceR, baseY + 2.2f), Vector3.zero, new Vector3(1.4f, 0.05f, 1.4f), voidMat);
                    disc.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);
                }
            }
        }

        static void BuildBarrier(Transform root)
        {
            var barrier = new GameObject("InvisibleBarrier");
            barrier.transform.SetParent(root, false);
            const int count = 32;
            const float r = PlayRadius + 0.35f;
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                var go = new GameObject("Barrier_" + i);
                go.transform.SetParent(barrier.transform, false);
                go.transform.localPosition = Ring(a, r, 20f);
                go.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(ChordWidth(r, count) + 0.4f, 40f, 0.6f);
                ArcFx.SafeLayer(go, ArenaLayer);
            }
        }

        static void BuildBraziers(Transform root, Material stoneDark, Material flameMat)
        {
            var braziers = new GameObject("Braziers");
            braziers.transform.SetParent(root, false);
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) / 8f * Mathf.PI * 2f;
                Vector3 p = Ring(a, PlayRadius - 0.85f, 0f);
                var b = new GameObject("Brazier_" + i);
                b.transform.SetParent(braziers.transform, false);
                b.transform.localPosition = p;
                ArcFx.Prim(PrimitiveType.Cylinder, "Bowl", b.transform, new Vector3(0f, 0.55f, 0f), Vector3.zero,
                    new Vector3(0.8f, 0.55f, 0.8f), stoneDark, true, ArenaLayer);
                ArcFx.Prim(PrimitiveType.Sphere, "Flame", b.transform, new Vector3(0f, 1.35f, 0f), Vector3.zero,
                    new Vector3(0.6f, 0.75f, 0.6f), flameMat);
                if (i % 2 == 0)
                {
                    var l = new GameObject("FireLight").AddComponent<Light>();
                    l.transform.SetParent(b.transform, false);
                    l.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                    l.type = LightType.Point;
                    l.color = new Color(1f, 0.55f, 0.2f);
                    l.intensity = 1.3f;
                    l.range = 9f;
                    l.shadows = LightShadows.None;
                }
            }
        }

        static void BuildDebris(Transform root, Material stoneLight, Texture debrisTex)
        {
            // Cover: ruined column drums / capitals only - no casual cube clutter.
            var debris = new GameObject("CoverAndDebris");
            debris.transform.SetParent(root, false);
            var mat = debrisTex != null ? ArcFx.Lit(new Color(0.4f, 0.36f, 0.42f), 0.15f, 0.05f, debrisTex) : stoneLight;
            for (int i = 0; i < 5; i++)
            {
                float a = (i * 72f + 22f) * Mathf.Deg2Rad;
                float rad = 7.8f + (i % 2) * 1.1f;
                // Stacked broken drums.
                ArcFx.Prim(PrimitiveType.Cylinder, "Drum_" + i, debris.transform,
                    Ring(a, rad, 0.35f), new Vector3(8f, i * 25f, 6f),
                    new Vector3(1.1f, 0.35f, 1.1f), mat, true, ArenaLayer);
                if (i % 2 == 0)
                {
                    ArcFx.Prim(PrimitiveType.Cylinder, "DrumTop_" + i, debris.transform,
                        Ring(a, rad + 0.15f, 0.85f), new Vector3(-6f, i * 40f, 4f),
                        new Vector3(0.95f, 0.28f, 0.95f), stoneLight, true, ArenaLayer);
                }
            }
            // Toppled column shafts to hop over (readable cover, not junk primitives).
            for (int i = 0; i < 3; i++)
            {
                float a = (i * 120f + 48f) * Mathf.Deg2Rad;
                ArcFx.Prim(PrimitiveType.Cylinder, "FallenColumn_" + i, debris.transform,
                    Ring(a, 6.4f, 0.42f), new Vector3(0f, i * 90f + 30f, 88f),
                    new Vector3(0.85f, 1.55f, 0.85f), stoneLight, true, ArenaLayer);
                ArcFx.Prim(PrimitiveType.Cube, "FallenCap_" + i, debris.transform,
                    Ring(a + 0.18f, 7.6f, 0.35f), new Vector3(0f, i * 40f, 12f),
                    new Vector3(1.3f, 0.4f, 1.3f), mat, true, ArenaLayer);
            }
        }
    }
}
