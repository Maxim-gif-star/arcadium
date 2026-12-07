# Как открыть Arcadium в Unity Hub (для Олега)

**Путь проекта (единственный):**  
`C:\Users\kravt\Documents\Хакатончики\arcadium`

**Не открывать:** `C:\Users\kravt\Documents\game_itc`

**Editor:** **2022.3.62f2** (LTS) — уже стоит на машине:  
`C:\Program Files\Unity\Hub\Editor\2022.3.62f2\Editor\Unity.exe`

---

## Первый запуск

1. Открой **Unity Hub**.
2. **Projects → Add** / **Add project from disk**.
3. Выбери папку `C:\Users\kravt\Documents\Хакатончики\arcadium`.
4. Если Hub просит версию — **2022.3.62f2**.
5. Дождись импорта (`Library/`), пока не исчезнет прогресс.

## Если сцен Boot/Arena ещё нет

В Editor: меню **Arcadium → Build Boot + Arena Scenes**.  
Это создаст:

- `C:\Users\kravt\Documents\Хакатончики\arcadium\Assets\Scenes\Boot.unity`
- `C:\Users\kravt\Documents\Хакатончики\arcadium\Assets\Scenes\Arena.unity`

и пропишет их в Build Settings (Boot = 0, Arena = 1).

Либо из PowerShell (когда Editor закрыт):

```powershell
& "C:\Program Files\Unity\Hub\Editor\2022.3.62f2\Editor\Unity.exe" `
  -batchmode -nographics -quit `
  -projectPath "C:\Users\kravt\Documents\Хакатончики\arcadium" `
  -executeMethod Arcadium.Editor.ArcadiumBootstrap.BuildAll `
  -logFile "C:\Users\kravt\Documents\Хакатончики\arcadium\Logs\bootstrap-build.log"
```

## Play

1. Открой `Assets/Scenes/Boot.unity`.
2. **Play**.
3. Skip/Continue → Arena.

## Управление

| Ввод | Действие |
|---|---|
| WASD | Бег |
| Мышь | Обзор |
| Space | Прыжок / double jump |
| LMB | Укус по частям босса |
| RMB | Клубок / reflect 2 с (¾ урона боссу, +1 сердце) |

## Ассеты

Канон для сборки: `Assets/Arcadium/Art` и `Assets/Arcadium/Audio`.  
Старые копии под `Assets/Art` и `Assets/Audio` можно оставить — bootstrap читает `Assets/Arcadium/...`.

## WebGL / itch (нужен клик Олега)

Модуль **WebGL Build Support** для 2022.3.62f2 на этой машине **не установлен**.

1. Hub → **Installs → 2022.3.62f2 → Add modules → WebGL Build Support**.
2. После установки: File → Build Settings → **WebGL** → Switch Platform → Build в `Builds/WebGL`.
3. ZIP: `index.html` в корне архива — см. `docs/publish/upload-steps.md`.
4. Чеклист Player Settings: `docs/publish/unity-build-checklist.md`.

Агенты **не** делают `git commit` / `git push` и **не** логинятся в itch.
