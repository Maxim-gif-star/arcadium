# Arcadium — cutscene streaming (Art quality off the critical path)

**Problem:** Art delivers **high-quality** intro / beat / finale visuals (quality bar: `media/refs/cutscene-quality-ref.jpg`). If those plates sit in the initial WebGL `data` payload, the ≤10s itch cold start fails.

**Rule:** Cutscenes are first-class content, but they **stream**. Boot and first arena control never wait on master plates.

---

## Beats that involve cutscenes

From project context (lore + finale):

1. **Opening lore** — second personality narrates mammals vs reptiles, bracelet, arrival at ruins (still sequence or short flipbook).
2. **In-fight optional stingers** — rare; prefer UI/SFX over full-screen hi-res mid-wave.
3. **Finale** — Аркаврик falls, «Прости, нас заставили», poison rain, battered Ежидзе.

Wave telegraphs (cube slam, laser, claws) are **gameplay VFX**, not Art cutscenes — keep those in combat packs, budgeted separately.

---

## Delivery contract for Art

For **each** cutscene beat, Art hands **two** tiers:

| Tier | Label | Spec | Used when |
|---|---|---|---|
| **Poster / lo** | `intro_lo` / `finale_lo` | Longest edge ≤1280, JPEG/WebP, ≤300–500 KB each | Boot, skip-friendly intro, instant fallback |
| **Master / hi** | `intro_hi` / `finale_hi` | Match quality ref; can be multi-plate or short WebM/VP9 if chosen later | After download; swap over poster |

Also deliver:
- Stable **filename / Addressable address** list (so Boot UI can bind without guessing).
- Preferred **display aspect** 16:9.
- Optional **duration hint** per plate (for auto-advance).

Do **not** place master plates in:
- Scenes that are in the initial Build list as baked references
- `Resources/`
- Materials used by the Boot scene

---

## Runtime pattern (what Coach will teach later — outline only)

Conceptual flow (user writes the C#; agents do not paste a full loader):

1. Boot shows `intro_lo` poster immediately (embedded tiny or from `intro_lo` pack that fits critical budget).
2. Start async download/load of `intro_hi` Addressables group.
3. If `intro_hi` ready before player presses Continue → play/show hi sequence.
4. If not ready → stay on poster / lo flipbook; **Skip** always enabled.
5. On Skip or end → load/activate Arena (`arena_core`); **do not** unload hi mid-download if finale will need cache — or cancel to free bandwidth for arena if arena not ready yet (prefer arena first).
6. During Wave 3, prefetch `finale_hi` in background.
7. Finale trigger: show `finale_lo` instantly; swap to `finale_hi` when available; Skip → credits/quit.

Same pattern works with **AssetBundles** if Addressables are not set up yet: lo in critical bundle, hi in deferred bundle.

---

## Poster-then-swap (visual)

```
[time]  0s          ~3–8s              later
Boot    LO poster ─► (hi arrives) ─► crossfade/swap to HI plates
                 \→ Skip ─────────────► Arena playable
```

- Crossfade ≤0.25s; avoid long fancy transitions that hide “already playable”.
- Never block input on HI.
- If HI is a **video**: use streaming video under `StreamingAssets` or Addressables; poster is first frame JPEG; provide Skip; keep video out of initial `data.unityweb`.

---

## Format choices (publish recommendation)

| Approach | Pros | Cons | Verdict for slice |
|---|---|---|---|
| Still plates (sprites/UI RawImage) | Simple, Skip-friendly, Art pipeline already stills | Less “cinematic motion” | **Default** |
| Flipbook (6–12 plates) | Motion without video decode cost | Heavier than single poster | OK for intro if deferred |
| WebM/VP9 video | Smooth | Bigger encode pipeline; browser decode quirks | Optional later |

Unity WebGL + itch: prefer **stills/flipbook** for v1 unless Audio/Art specifically need timed video.

---

## Memory & unload

- After intro completes and arena is up: **release** `intro_hi` assets (Addressables release / unload unused) before wave combat spikes.
- Keep `finale_lo` tiny resident or reload on demand.
- Prefetch finale only when bandwidth free (after `arena_core` + combat SFX ready).

---

## Skip UX (required)

Every full-screen narrative surface:
- Visible **Skip** (keyboard hint: Esc or Space — match what Coach teaches for UI).
- Skip during lo or hi must land in the **same** gameplay state (arena start / post-finale screen).
- Do not require HI download to finish to Skip.

---

## Size linkage

See `size-budget.md`:
- Critical posters: **0.5–1 MB** total.
- Deferred hi cutscenes: **8–25 MB** combined OK if streamed after playable.

If Art masters exceed deferred budget, publish asks for:
- fewer plates, or
- stronger JPEG compression on mid shots, or
- 1920→1600 longest-edge pass — **without** dropping the quality bar on hero frames (cover-quality key moments stay sharp).

---

## Coordination checklist

- [ ] Art labels packs `*_lo` / `*_hi` and keeps masters out of Boot scene refs.
- [ ] Audio stingers for intro/finale are deferred with music, not in `arena_core`, unless a single short sting ≤100 KB.
- [ ] Coach lesson on finale trigger (roadmap step 12) mentions “hook under cutscene” + Skip, not a pasted cutscene director script.
- [ ] Publish verifies hi groups absent from initial Build size report.
