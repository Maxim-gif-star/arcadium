# Arcadium — Unity WebGL build checklist

Use when the self-hosted worker can reach  
`C:\Users\kravt\Documents\Хакатончики\arcadium`.  
Until then this is the contract for Art scenes + Coach teaching order.

**No ready mechanic scripts here.** Only settings, scene order, and what to verify.

---

## A. Build Settings

1. **File → Build Settings → Platform: WebGL** → Switch Platform.
2. **Scenes In Build** (order matters):
   1. `Boot` (index 0) — tiny: canvas UI, Skip, load bar, no arena.
   2. `Arena` (or load exclusively via Addressables — then only Boot is required in list).
   3. Do **not** add cutscene-only scenes that pull hi-res plates into the player data unless they are empty shells.
3. **Architecture:** default WebGL2.
4. **Development Build:** off for itch upload; on only for local debug.
5. **Autoconnect Profiler / Deep Profiling:** off for release.

---

## B. Player Settings → Resolution and Presentation

| Setting | Recommendation |
|---|---|
| Default Canvas Width × Height | 1280 × 720 (matches itch embed fallback) |
| Run In Background | Off (saves CPU in background tab) |
| WebGL Template | Default or minimal custom with short “Loading Arcadium…” text — no huge banner images |
| Fullscreen mode | Handled by itch “click to launch”; game should still handle resize |

---

## C. Player Settings → WebGL / Publishing

| Setting | Recommendation | Why |
|---|---|---|
| **Compression Format** | **Brotli** | Best size for ≤10s target |
| Name Files As Hashes | On (optional) | Cache-friendly re-uploads |
| Data caching | On | Repeat visits faster |
| **Exception support** | None (release) | Smaller + faster |
| **Enable Exceptions** debug | Only in Dev builds | — |
| **Memory size** | Start **256–512 MB**; raise only if crash | Large heaps slow cold start / fail on low-end |
| **Multithreading** | **Off** for jam default | Avoids SharedArrayBuffer / COOP-COEP pain on itch; turn on only with Embed → SharedArrayBuffer + testing |
| WebAssembly table / SIMD | Follow Unity version defaults; re-test on itch if enabled | Some older browsers lag |

---

## D. Player Settings → Other / Optimization

| Area | Recommendation |
|---|---|
| Scripting Backend | IL2CPP (WebGL standard) |
| Api Compatibility | .NET Standard 2.1 (or project default) |
| **Managed Stripping Level** | **High** |
| Engine code stripping | Enabled where Unity version offers it |
| Texture Mipmap Streaming | On for large arena/boss textures if using mip maps |
| Quality level (WebGL) | One mid preset: shadows soft/low or off, no SSR, light post only |
| Color space | Match project (Linear OK if URP already Linear) |
| Static batching | On |
| GPU instancing | Prefer shared materials over many unique ones |

**Strip / remove from release packages if unused:** analytics, ads, unused XR, unused 2D physics if purely 3D CharacterController, unused AI nav if unused.

---

## E. Quality & URP (WebGL)

- One **WebGL** quality tier (or “Medium”) as default for the platform.
- Shadows: low resolution or disabled for critical path; add later if FPS allows.
- Post-processing: prefer none or a single cheap color tweak on boot→arena; heavy bloom/DOF deferred.
- MSAA: 2× max or off; rely on FXAA if needed.
- Realtime lights: keep count tiny (1 main + maybe 1 accent); bake what Art can bake.

---

## F. First scene = Boot → stream Arena

### Boot scene contents (keep tiny)
- UI Canvas: title wordmark (small), loading slider, **Skip** / **Continue**.
- Optional: one low-res poster (≤1 MB compressed) — not Art master cutscene.
- Script hooks (user-authored later with Coach): start Addressables download of `arena_core`; when ready, load Arena; allow Skip to cancel waiting on deferred intro only.

### Arena readiness definition (first playable)
- Player can look + move (Coach step 01+).
- Floor collision present.
- Boss **LOD1** visible on platform.
- Critical SFX bank loaded (or stubs).

### What Boot must not reference
- Hi-res cutscene Addressables as **Preload** / scene dependencies.
- Full Audio music playlist.
- Editor-only test scenes.

---

## G. Addressables / AssetBundles (labels)

Suggested labels (Art + Audio pack into these; Coach teaches load API later):

| Label / group | When | Contents |
|---|---|---|
| `arena_core` | Critical | Arena mid, player view, boss LOD1, combat SFX bed |
| `intro_lo` | Optional critical / immediate post-boot | Low-res lore stills |
| `intro_hi` | Deferred | Art master intro plates / flipbook |
| `music_combat` | Deferred | Loop + stingers |
| `boss_lod0` | Deferred | Hi boss mesh/textures |
| `finale_hi` | Prefetch wave 3 | Finale plates + poison FX |

Play Mode: Use Existing Build / Use Asset Database as Coach prefers while teaching — release build must use packed play mode.

Remote load path for itch: **relative** (`StreamingAssets` or built-in local catalog) so one ZIP works on itch CDN without absolute `https://` to foreign hosts (COEP-safe).

---

## H. Texture / audio import defaults (project-wide WebGL overrides)

1. Texture max size WebGL override: 1024 default; 2048 only for unique hero props.
2. Generate mip maps: on for world textures; off for UI/posters.
3. Audio: Compressed In Memory or Streaming for long music; Decompress On Load only for tiny UI blips.
4. Disable **Read/Write Enabled** unless a mechanic truly needs it (Coach should warn — doubles mesh/texture memory).

---

## I. Pre-upload verification checklist

- [ ] Boot is scene 0.
- [ ] Brotli release build succeeds.
- [ ] Folder sizes within `size-budget.md` critical caps.
- [ ] Game runs locally via `Build/index.html` served over HTTP (not `file://`).
- [ ] Skip works if intro assets still downloading.
- [ ] No console spam of missing Addressables on critical path.
- [ ] Multithreading setting matches itch SharedArrayBuffer checkbox decision.
- [ ] ZIP layout matches `upload-steps.md` (`index.html` at archive root).

---

## J. Coordination

- **Art:** deliver arena/boss for `arena_core` at mid quality; masters only under `*_hi` labels.
- **Coach:** when teaching scene load / Addressables, keep examples short (syntax crumbs), never paste a full boot loader system unless Олег asks to implement after «скажи, как исправить» style rules for errors.
- **Publish:** re-check this list against real Unity version once the self-hosted machine connects; adjust memory size & compression if the editor version differs.
