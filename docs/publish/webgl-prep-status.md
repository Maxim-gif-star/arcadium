# WebGL prep status (local)

**Unity:** 2022.3.62f2  
**Project:** `C:\Users\kravt\Documents\Хакатончики\arcadium`  
**Updated (Europe/Moscow):** 2026-12-07 ~16:20

## Prepared in project

- Unity 2022.3 scaffold: `Assets/`, `ProjectSettings/`, `Packages/`.
- Art + audio under **`Assets/Arcadium/Art`** and **`Assets/Arcadium/Audio`** (store media imported).
- Legacy copies may still exist under `Assets/Art` / `Assets/Audio` (not deleted).
- FPS fight C# under `Assets/Scripts/` (player / boss waves / boot / audio / HUD).
- Editor menu **Arcadium → Build Boot + Arena Scenes** (`ArcadiumBootstrap`) wires Boot+Arena, tags/layers, WebGL-oriented Player Settings.
- Publish docs in `docs/publish/` (itch plan, size budget, upload steps, build checklist).
- Hub guide: `docs/open-in-unity-hub.md`.

## Player Settings targets (set by bootstrap)

| Setting | Value |
|---|---|
| Product | Arcadium |
| Resolution | 1280×720 |
| Run In Background | Off |
| WebGL memory | 512 MB |
| Compression | Brotli |
| Exceptions | None |
| Managed stripping (WebGL) | High |
| Multithreading | Off (itch-safe default) |

## Blocker: actual WebGL build

`C:\Program Files\Unity\Hub\Editor\2022.3.62f2\Editor\Data\PlaybackEngines\WebGLSupport` — **missing**.  
Installed playback engines: Windows Standalone only.

**Олег:** Unity Hub → Installs → **2022.3.62f2** → Add modules → **WebGL Build Support** → install → reopen → Build Settings → WebGL → Build to `Builds/WebGL` → zip per `upload-steps.md`.

## Scene bootstrap

**Done (batchmode 2026-12-07 ~16:16 Europe/Moscow):**  
`Assets/Scenes/Boot.unity` + `Assets/Scenes/Arena.unity` exist; Build Settings Boot=0, Arena=1.  
Re-run **Arcadium → Build Boot + Arena Scenes** only if regenerating after asset path changes.
