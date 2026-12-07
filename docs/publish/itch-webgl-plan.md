# Arcadium — itch.io WebGL publish plan

**Task:** ARC-5 (parent ARC-1)  
**Goal:** browser play on itch.io; first interactive / playable frame within ~10s on a typical home connection.  
**Engine choice:** Unity WebGL (matches local project at `C:\Users\kravt\Documents\Хакатончики\arcadium`). No alternate runtime for this slice.

Agents never log into Олег’s itch account and never `git commit` / `git push`. This doc is the pipeline; click-path upload lives in `upload-steps.md`.

---

## Why Unity WebGL (not downloadable .exe / WebGPU-only)

| Option | Verdict for Arcadium |
|---|---|
| Unity WebGL HTML5 on itch | **Chosen.** Same codebase as the local Unity slice; itch hosts the ZIP; no install friction for judges/players. |
| itch downloadable Windows build | Secondary later if needed; fails the “play in browser” hard target. |
| Non-Unity HTML/three.js rewrite | Out of scope; Art/Coach/Audio already assume Unity scenes + C# by user. |

When a self-hosted worker reaches the Unity machine, refine Player Settings against the real project; until then treat the checklists as the contract Art + Coach build toward.

---

## Product shape on itch

- **Kind of project:** HTML / browser game (not “downloadable only”).
- **Embed mode (recommended for jam / slice):** **Click to launch in fullscreen** — avoids cramped iframe + pointer-lock fights; still works as “play in browser”.
- **Fallback embed:** Embed in page at **1280×720** (16:9) if fullscreen launch is undesirable for a specific page layout.
- **Orientation:** landscape; no mobile-first claim for this vertical slice (FPS + mouse aim).
- **Pricing / access:** Free (or “name your own price” at $0) unless Олег decides otherwise at upload time.
- **Cover:** use Art cover mood (`media/refs/cover-arkavrik.png`) once exported to itch-friendly PNG/JPG; keep page text short (pitch from `docs/project-context.md`).

---

## Page template notes (what to write on itch)

**Title:** Arcadium (or “Аркадиум — Ежидзе vs Аркаврик” if RU-facing).

**Short description (1–2 lines):**
First-person colosseum fight: hedgehog soldier Ежидзе vs purple T-rex Аркаврик. Reflect, heal, three boss waves — Ultrakill Minos *feel*, original cast.

**Long description blocks (keep light):**
1. Controls: WASD, mouse look, LMB bite, RMB reflect (curl), Space jump / double jump.
2. “Cold start ~10s target; hi-res cutscenes stream after boot.”
3. Credits: Art / Audio / Code by Олег (agents coach + assets).

**Do not** paste long lore dump from `syuzhet.txt` onto the page — link or one-paragraph tease only.

**Tags (suggestions):** Unity, WebGL, FPS, boss fight, jam, browser, arena.

---

## Cold-start architecture (contract with Art + Coach)

```
[itch iframe / fullscreen]
        │
        ▼
 index.html + tiny loader UI
        │
        ▼
 Boot scene (≤ few MB after Brotli)  →  interactive: Skip / Continue
        │
        ├─ background: stream Addressables (arena mid, boss LODs, SFX bed)
        │
        ▼
 Arena scene ready  →  first playable frame (≤10s budget)
        │
        ├─ optional: low-res lore poster / stills
        │
        ▼
 Hi-res cutscenes + music stems (Art/Audio) load off critical path
```

Rules:
- **First scene in Build Settings = Boot**, never the full arena+cutscene stack.
- Cutscenes Art delivers are **high quality** but **must not** sit inside the initial `data`/`wasm` payload — see `cutscene-streaming.md`.
- Coach later teaches build-friendly patterns (Addressables labels, async scene load); **no ready mechanic scripts** from publish or coach agents.

---

## Compression & hosting assumptions

- Unity **Publishing Settings → Compression Format: Brotli** (preferred on modern browsers). Keep gzip fallback build only if a target browser lacks Brotli decoding for the Unity loader path you use.
- itch serves the uploaded ZIP contents; enable **SharedArrayBuffer support** in Embed options **only if** the Unity WebGL build enables multithreading. Default recommendation for this jam slice: **multithreading OFF** → broader compatibility, fewer CORP/COEP headaches. Details in `upload-steps.md`.
- All Addressables remote catalog / bundles for this slice should ship **inside the same ZIP** (relative URLs) so itch CDN hosts them — no third-party CDN required for v1.

---

## Success criteria (slice)

1. Player opens itch page → Launch → sees boot UI quickly.
2. Within ~10s on a typical connection (~20–50 Mbps down effective): can move in the arena (or at least reach controllable state after one click to skip intro poster).
3. Lore intro / finale cutscenes play at Art quality when ready; **Skip** always available.
4. No login/automation by agents; Олег follows `upload-steps.md` once.

---

## Sibling docs

| Doc | Purpose |
|---|---|
| `size-budget.md` | MB caps: critical vs deferred |
| `unity-build-checklist.md` | Player Settings, stripping, boot→arena |
| `cutscene-streaming.md` | Art hi-res out of critical path |
| `upload-steps.md` | ZIP layout + itch click path |
