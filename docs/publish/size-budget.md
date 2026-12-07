# Arcadium — WebGL size budget (≤10s cold start)

**Assumption for “typical connection”:** ~25 Mbps effective download ≈ **~3 MB/s**.  
**10-second download envelope:** ≈ **30 MB** uncompressed-equivalent on the wire.  
With **Brotli**, Unity `.unityweb` often lands ~40–60% of raw; we budget **compressed on-wire** sizes below.

Hard rule: anything needed for first **playable** frame must fit the **Critical (T≤10s)** column. Art hi-res cutscenes, full music stems, and spare VFX live in **Deferred**.

---

## Budget table (compressed / on-wire targets)

| Bucket | Critical T≤10s | Deferred (after playable) | Notes |
|---|---:|---:|---|
| **WASM + framework + loader** (`*.wasm` / framework js) | **4–7 MB** | — | Strip engine modules; disable unused APIs. Multithreading OFF preferred. |
| **Boot data** (Boot scene only) | **1–2 MB** | — | Logo/poster still, Skip button, tiny font/UI. No arena meshes. |
| **Arena stream pack** (Addressables group `arena_core`) | **6–10 MB** | — | Colosseum mid poly, collision, sky/light probes lite, player capsule/viewmodel low, boss **LOD1** body + cube platform. |
| **Combat SFX bed** (hits, slam whoosh, reflect cue) | **0.5–1.5 MB** | — | Short mono/stereo Vorbis/Opus-style clips; no long music loops here. |
| **Lore intro low-res posters** (optional on critical) | **0.5–1 MB** | — | 1280-wide JPEG/WebP stills; not the Art master plates. |
| **Subtotal critical** | **≈12–22 MB** | | Target mid: **≤18 MB** → ~6s @ 25 Mbps, headroom for TCP/TLS. |
| Hi-res cutscene plates / flipbook / video | — | **8–25 MB** | Art quality bar (`media/refs/cutscene-quality-ref.jpg`); stream per beat. |
| Music beds / stingers | — | **3–8 MB** | Audio agent; load after arena ready or on first combat. |
| Boss LOD0 / hi-res skins / particle banks | — | **4–12 MB** | Swap after wave 1 stable. |
| Finale poison-rain FX + epilogue plates | — | **3–8 MB** | Prefetch during wave 3. |
| **Subtotal deferred** | | **≈18–50 MB** | Overlap with play; never block first input. |

**Ceiling warning:** if critical compressed payload exceeds **~25 MB**, the 10s target fails on mid connections. Cut textures/mips or move content to Addressables before shipping.

---

## What loads in the first 10 seconds

**Must:**
1. Unity loader + wasm (+ Brotli decode).
2. Boot scene → interactive Skip / Continue.
3. `arena_core` Addressables (or single tiny additive scene) until CharacterController / player can move and boss silhouette is visible.
4. Minimal SFX so first slam/reflect is not silent (can be 2–3 stubs).

**Must not (in those 10s):**
- Full lore cinematic at Art master resolution.
- Entire soundtrack.
- All three wave VFX banks.
- Unused URP features / post stack that inflate player data.

**Nice-to-have during the same window (background, non-blocking):**
- Start download of intro hi-res pack while player reads one poster.
- Prefetch wave-1 telegraph SFX.

---

## Per-asset class rules (Art / Audio handoff)

### Textures (Art)
| Use | Max import (WebGL) | Format bias |
|---|---|---|
| Arena albedo/ORM | 1024 (2048 only if unique hero surface) | DXT/BC or ASTC via Unity; crunch where quality OK |
| Boss LOD1 | 1024 body, 512 extras | Same |
| UI / posters critical | 1280 longest edge JPEG/WebP source | Don’t ship PNG masters in build |
| Cutscene masters | Keep out of Resources/Scenes; Addressables label `cutscene_hi` | See `cutscene-streaming.md` |

### Meshes
- Arena: one merged mid mesh or few chunks; avoid dozens of unique materials (material count hurts more than verts for WebGL).
- Boss: LOD1 in `arena_core`; LOD0 deferred.
- No dense sculpt displaces in critical path.

### Audio
- Critical SFX: ≤1.5 MB total compressed.
- Music: deferred; loop can start after first movement if prefetch finished.

### Code / IL2CPP
- Managed stripping **High**; link.xml only for reflection the user actually needs (Coach can teach later — no pasted game scripts here).
- Do not embed Editor-only or unused packages in the player.

---

## Measurement loop (when Unity machine is connected)

1. Build WebGL Development once to verify boot→arena flow.
2. Build **Release** + Brotli.
3. Note folder sizes:
   - `Build/*.wasm` (+ `.unityweb` if split)
   - `Build/*data*`
   - `StreamingAssets` / Addressables remote bundles in ZIP
4. Compare to table; if over budget, cut deferred labels first, then texture max size on `arena_core`.
5. Optional: Chrome DevTools Network → throttle “Fast 3G” / custom 25 Mbps — time to first input.

Record numbers in a future `internal/publish/build-size-log.md` when real builds exist (not required for this first pack).

---

## Coordination assumptions

- **Art:** masters for cutscenes exist and stay high quality; deliver **also** low-res posters for boot/intro. Label packs so publish can keep `cutscene_hi` off critical path.
- **Audio:** ship a tiny combat bed for critical; full score deferred.
- **Coach:** later steps should prefer Addressables / async loads over `Resources.Load` of huge clips; teach patterns, don’t write full systems for the user.
- **Publish (this role):** owns budgets and itch pipeline; does not implement game C#.
