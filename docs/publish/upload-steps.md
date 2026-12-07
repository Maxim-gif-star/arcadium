# Arcadium — itch.io upload steps (Олег click-path)

Agents **cannot** log into the itch account. Follow this exactly after a Release WebGL build exists.

Official refs: [Uploading HTML5 games](https://itch.io/docs/creators/html5), [SharedArrayBuffer support](https://itch.io/t/2025776/experimental-sharedarraybuffer-support).

---

## 1. Prepare the ZIP

Unity WebGL output folder typically looks like:

```
WebGLBuild/
  index.html
  Build/
    <name>.loader.js
    <name>.framework.js(.unityweb)
    <name>.data(.unityweb)
    <name>.wasm(.unityweb)
  TemplateData/          (if template uses it)
  StreamingAssets/       (Addressables / bundles / videos — if any)
```

### ZIP rules (itch will reject or break otherwise)

1. Select the **contents** of the build folder so that **`index.html` is at the root of the ZIP** (not `WebGLBuild/index.html` nested one level down).
2. Include `Build/`, `TemplateData/` (if present), `StreamingAssets/` (if present).
3. Case-sensitive names; do not rename Unity’s `index.html`.
4. No `__MACOSX` / `Thumbs.db` junk.
5. Suggested archive name: `arcadium-webgl-vNNN.zip`.

**Windows tip:** open the build folder → select all → Send to → Compressed folder; or 7-Zip “Add to archive” from inside the folder.

**Size sanity:** compare critical payload to `size-budget.md` before upload.

---

## 2. Create / open the itch project

1. Log in at [itch.io](https://itch.io) as Олег.
2. **Create new project** (or open existing Arcadium page).
3. **Kind of project:** set so the page can host an HTML game (project type that allows browser play / HTML5).
4. Fill title + short description from `itch-webgl-plan.md`.
5. Upload cover image (Art export from `media/refs/cover-arkavrik.png`).

---

## 3. Upload the build as browser-playable

1. Go to the project **Edit** page.
2. Scroll to **Uploads**.
3. **Upload** `arcadium-webgl-vNNN.zip`.
4. After processing, open the upload’s checkboxes / type marks:
   - Enable **«This file will be played in the browser»** (wording may be “This file will be played in the browser” / HTML5 playable).
   - Do **not** mark it as the only “Downloadable” channel if you want primary browser play — browser flag is the important one.
5. Save.

If itch shows **Embed options** only after the HTML ZIP is marked playable — that is expected.

---

## 4. Embed options (dimensions + launch mode)

On **Edit game → Embed options**:

| Option | Recommended for Arcadium slice |
|---|---|
| **Click to launch in fullscreen** | **Preferred** — better pointer lock / FPS feel |
| **Embed in page** | Alternative: set size **1280 × 720** |
| Mobile friendly | Off / no claim for this FPS slice |
| Frame options → **SharedArrayBuffer support** | See section 5 |

Save changes.

---

## 5. SharedArrayBuffer / multithreading notes

Unity WebGL **with multithreading** needs cross-origin isolation (`SharedArrayBuffer`).

| Unity setting | itch Embed → SharedArrayBuffer | Notes |
|---|---|---|
| Multithreading **OFF** (default for this jam) | Leave **unchecked** | Broader compatibility; recommended until proven need |
| Multithreading **ON** | **Check** SharedArrayBuffer support | Serves game via `html.itch.zone` with COOP/COEP; avoid third-party cross-origin assets without CORP |

**If SharedArrayBuffer is ON:**
- Do not load random third-party scripts/fonts/CDNs from the game page template.
- Keep Addressables **inside** the ZIP (same origin as the game iframe).
- Retest: Chrome DevTools console for COEP/CORP failures.
- Known side effect: some embeds/widgets on the itch page behave oddly; game iframe is the priority.

**If players report “browser does not support multithreading”** on itch but local works: Embed SharedArrayBuffer was left off while Unity MT was on — align the two.

---

## 6. Page polish before “Public”

1. Classification / genre tags (Unity, WebGL, boss fight, …).
2. Controls blurb (WASD, mouse, LMB, RMB reflect, Space).
3. Note: “First load targets ~10s; cutscenes may sharpen after start.”
4. Set visibility: **Public** or **Restricted** draft link for testers first.
5. Open the public URL in a **private window** → Launch → confirm Boot → Arena.

---

## 7. Update / replace a build

1. Build new WebGL → new ZIP (`vNNN+1`).
2. Edit project → Uploads → upload new ZIP → mark **played in the browser**.
3. Remove or disable the old ZIP once the new one is verified (avoids wrong file as default).
4. If Name Files As Hashes was on, caches behave better; still hard-refresh once (Ctrl+F5) when testing.

---

## 8. Quick failure matrix

| Symptom | Likely cause | Fix direction |
|---|---|---|
| itch says no HTML game / blank | `index.html` not at ZIP root | Re-zip from inside build folder |
| Endless load / huge wait | Critical payload > budget; cutscenes in data | Move hi Art to Addressables deferred; Brotli; strip |
| Black screen after load | Wrong scene order; missing StreamingAssets | Boot = 0; include StreamingAssets in ZIP |
| Pointer lock / mouse look odd | Embedded tiny iframe | Use click-to-launch fullscreen |
| MT / SAB errors | MT on, Embed SAB off (or vice versa) | Align settings (section 5) |
| COEP blocked asset | External CDN + SAB mode | Bundle assets in ZIP |

---

## 9. What publish agent does vs Олег

| Publish agent | Олег |
|---|---|
| Plans, budgets, checklists, ZIP layout rules | Owns itch login + upload clicks |
| Later: refine Player Settings on self-hosted Unity machine | Confirms feel in browser, page text, public toggle |
| Never commit/push | Optional: store exported WebGL outside git if desired |

No agent automation of itch credentials.
