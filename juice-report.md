# Juice report: Ron'nRun

Scanned 26 Dec 2026 with juice_scan.py 1.9.0. Engine: unity (ProjectSettings/ProjectVersion.txt, `6000.6.4f1`). Libraries: none found.
Moments found: 143 (ui_button 36, transition 26, camera 17, movement 15, jump 12, death 10, hit 9, attack 9, score 5, input 4). Read in full: 17 (all new `Assets/Scritps/Juice` runtime files plus `Car.cs`, `CarData.cs`, `RoadBlocker.cs`, `CameraManager.cs`, `GameManager.cs`, `MenuManager.cs`, `Dashboard.cs`; third-party demo scripts were not reviewed).
Intended feel: high-energy arcade drift chase — weighty, readable hits; sliding but controllable drifts; escalating risk/reward scoring; punchy, celebratory rewards.
Baseline scan before this pass: 88 moments in 34 files / 348 functions (transition 24, ui_button 21, camera 14, movement 8, attack 8, death 7, input 4, hit 2). Findings before: `no_shake_toggle` (high), `no_pitch_variation` (medium), `no_hit_stop` (medium). Findings after: only `scattered_feel_constants` (low). Note: `jump` rows in the after-scan are method-name matches for garage/UI methods (`OpenShop`, `CloseShop`, `BuildShop`, ...), not platforming.
Feel type (P-23): control + space + polish — the player steers a physics-driven car on a 2D road in real time (control), reads speed against road/look-ahead/zoom (space), and receives camera, particle, audio, haptic and UI feedback (polish).
Inferred properties (P-24, P-25): top speed = `CarData.MovementMaxSpeed` (default 15, cap 20; `Assets/Scritps/Car/CarData.cs:9-10,40-41`), clamped to `MovementMaxSpeed × 1.1` while boosting (`Car.cs:316-318`); acceleration = `CarData.MovemetAcceleration` (default 2500, cap 8000; `CarData.cs:11,43-44`); rotation = `RotationMaxSpeed` (default 220, cap 500; `CarData.cs:12,49-50`); drift enter 26° / exit 20° at speed ≥1.5 / ≥1.1 (`Car.cs:38-41`), drift drag 2.2, grip 3.2 (`Car.cs:42-43`); fuel drains at `FuelConsumption` per second (default 0.1, cap 0.2; `CarData.cs:13,52-53`), refills to 1 below 0.995 (`Car.cs:53,529-534`); no HP — hitting a road blocker costs 0.2 RPM and wreck at ≤0 (`Car.cs:47,494-506`), touching road crashes (`Car.cs:582-590`), empty tank ends the run (`Car.cs:163-167`); scoring caps: multiplier ×4, bank window 2.35 s, chain hold 3.0 s (`ScoreManager.cs:33-36,82`), near-miss 80 × multiplier (`ScoreManager.cs:43,475`), refuel +100 (`ScoreManager.cs:44,377`), leaderboard top 10 (`LeaderboardSystem.cs:49`); camera zoom clamp 5.6–10.6, follow zoom 6.2–9.9 (`CameraManager.cs:25-29`); shake max offset 0.42 units / 1.7° roll, trauma², decay 1.35/s (`CameraManager.cs:38-41`).

## Moment map

Channels listed are the effective ones in the current build. The scanner only sees direct calls inside a function, so helper-routed channels (for example `OnTriggerEnter2D` → `Sfx.PlayImpact` / `CameraManager` / `JuiceFx`) still show as syntactic gaps in its table; those are noted below.

| Moment | Where | Has | Missing |
|---|---|---|---|
| hit · obstacle | `Car.OnTriggerEnter2D` (Assets/Scritps/Car/Car.cs:487) | timing (hit-stop), visual (burst, flash, popup), camera (trauma, kick, zoom), audio, UI (`RPM -20%`), haptic | — (all channels route through helpers/inline branches) |
| hit · crash | `Car.OnCollisionEnter2D` (Car.cs:582) → `Lose` (Car.cs:422) | timing (0.2 slow-mo), visual (burst, popup), camera (big trauma/kick), audio, UI, haptic | — (scanner row sees direct gaps only) |
| hit · AI traffic | `AICar.OnCollisionEnter2D` (Assets/Scritps/Car/AICar.cs:361) | audio, haptic (existing) | timing, visual, camera, UI (AI-only collision, not changed) |
| movement · drift | `Car.UpdateDriftState` (Car.cs:205), `Movement` (283), `Effects` (226); `ScoreManager.UpdateDrift` (ScoreManager.cs:249) | motion (hysteresis, drag, grip), visual (smoke, wheel traces, pooled sparks), audio (screech pitch 0.9–1.15), timing (bank/chain) | — (core loop complete) |
| movement · boost | `Car.CheckBoosing` (Car.cs:373), `Movement` (283) | camera (zoom/trauma punch), visual (burst, vignette), motion (×1.1 speed cap, drift force ×0.55) | dedicated boost SFX loop (existing boost particles/audio untouched) |
| score · live drift bank | `ScoreManager.UpdateDrift` (ScoreManager.cs:249), `BankDrift` (303); `GameUi.HandleDriftBanked` (GameUi.cs:520), `UpdateHud` (832) | UI (live score, pending, multiplier, bars), motion (score/card punch), audio (pitch ladder), camera, FX, haptic | — |
| score · near miss | `ScoreManager.UpdateNearMiss` (ScoreManager.cs:401), `AwardNearMiss` (473); `GameUi.HandleNearMiss` (GameUi.cs:545) | UI popup, visual, audio, camera, bonus points | — |
| score · refuel | `Car.OnTriggerEnter2D` (Car.cs:487); `ScoreManager.NotifyRefuel` (ScoreManager.cs:374); `GameUi.HandleRefueled` (GameUi.cs:550), `UpdateVignettes` (1100) | UI, visual (ring + particles + green vignette), audio, camera, haptic, +100 | — |
| score · combo/drift broken | `ScoreManager.NotifyObstacleHit` (ScoreManager.cs:343), `NotifyCrash` (358), `OnWaitForLoseAction` (141); `GameUi.HandleDriftBroken` (GameUi.cs:531) | UI (`DRIFT LOST -N` / `CHAIN BROKEN`), card punch, state reset | `Sfx.PlayComboBreak` exists as an optional hook but is not currently called |
| death · wreck / fuel out | `Car.Lose` (Car.cs:422), `Car.Update` (Car.cs:130); `GameUi.OnWaitForLoseAction` (GameUi.cs:402); `GameManager.OpenWaitForLosePanel` (GameManager.cs:248) | timing (slow-mo), visual, camera, audio, UI popup, haptic; results via `Finish` | — (scanner `death` rows point at `OnDestroy` cleanup, not player death) |
| score · results | `ScoreManager.FinishRun` (ScoreManager.cs:488), `OnFinishAction` (174); `GameUi.BuildResults` (GameUi.cs:1495), `PresentResults` (1539), `UpdateResultsCount` (1637) | UI count-up, ribbon, stats, confetti, unlock SFX, leaderboard submit | — |
| ui_button · menu / quick actions | `GameUi.BuildMenuOverlay` (GameUi.cs:969), `HookOriginalMenuButtons` (1007); `UiKit.Button` (Assets/Scritps/Juice/UiKit.cs:283) | UI, press/hover scale, click sound; HELP / SETTINGS / LEADERBOARD / GARAGE / SHOP | scanner shows syntactic gaps only; feedback lives in `UiKit.Button` / `UiPressFx` and handlers |
| ui_button · garage / shop | `GameUi.BuildShop` (GameUi.cs:2008), `OpenShop` (2108), `HandleShopActionClick` (2314); `MenuManager.BuyCar` (MenuManager.cs:146) | UI, animated stat bars, car preview, ownership states, unlock banner + confetti, SFX, deny feedback | 3D showroom (2D preview only) |
| transition · pause / resume / restart | `GameUi.PauseGame` (GameUi.cs:446), `ResumeGame` (458), `RestartRun` (1698); `GameManager.RestartGame` (GameManager.cs:297) | unscaled UI, pause modal, `AudioListener.pause`, time-scale restore, SFX | — |
| camera · follow / zoom / shake | `CameraManager.LateUpdate` (Assets/Scritps/+Managers/CameraManager.cs:93), `ResetSmoothing` (188), `AddTrauma` (212) | motion (exp smoothing, look-ahead, speed zoom), additive shake/kick, teleport snap | — |

## Quick wins

### S-01 · Hit-stop on obstacle hits · impact 3 / effort 1
- **Moment**: hit · `Car.OnTriggerEnter2D` in Assets/Scritps/Car/Car.cs:487 → `JuiceRuntime.HitStop` in Assets/Scritps/Juice/JuiceRuntime.cs:47
- **Technique**: freeze real time for 0.05 s on a non-fatal obstacle hit (cooldown 0.05 s); lethal crashes use the existing 0.2 s slow-mo wait panel instead of stacking a second freeze. Particles keep ticking at 15% speed during hit-stop so it reads as impact, not a dropped frame.
- **Why**: the contact frame needs time to register and scale with severity (P-04, P-01, P-11).
- **Parameters**: `ObstacleHitStop = 0.05 s` (Car.cs:48, called at Car.cs:511); `HitStopFxStep = 0.15` (JuiceFx.cs:53); `cooldown = 0.05 s`.
- **Toggle / access**: `JuiceSettings.HitStopEnabled` (`Juice.HitStop`, default ON); `JuiceRuntime.HitStop` returns early when off, and cancels on state change/pause.
- **Implemented**: JuiceRuntime.cs:47-105; GameManager.cs:250,258,268,288,305; GameUi.cs:474,488,1728.

### S-02 · Trauma shake, directional kick and speed-reactive zoom · impact 3 / effort 2
- **Moment**: camera · `CameraManager.LateUpdate` in Assets/Scritps/+Managers/CameraManager.cs:93
- **Technique**: exponential follow and look-ahead, RPM/drift/boost-driven zoom, then additive Perlin trauma² shake + decaying directional kick/roll/zoom punch applied in `LateUpdate` after the follow pose. Teleports snap instead of sweeping. Impulses are cleared on menu/ad/finish/restart; crash shake survives into the slow-mo wait panel.
- **Why**: camera is the cheapest channel that sells speed and force (P-03, P-11, P-14); additive-only shake keeps follow readable (P-17, P-18).
- **Parameters**: menu ortho 5 + noise ×1, smooth 2.4; play ortho 7.0→8.7 by RPM, +0.3 drift, +0.42 boost, clamp 6.2–9.9, smooth 3.4; follow rate 8, look-ahead `velocity × 0.28` clamped 2.4, smooth 4.5; teleport snap 6; shake max offset 0.42 / roll 1.7° / decay 1.35/s / time rate 26; kick decay 6.5 / max offset 2.5 / roll 8° / zoom 1.6; zoom clamp 5.6–10.6.
- **Toggle / access**: `JuiceSettings.ShakeScale` (slider 0–100%) and `ReduceMotion` (`EffectiveShakeScale = 0` stops shake, kick and zoom punch); `EffectiveShakeScale` in CameraManager.cs:150,167,174.
- **Implemented**: CameraManager.cs:18-46,93-185,188-230,239-289.

### S-03 · Multi-channel obstacle hit feedback · impact 3 / effort 1
- **Moment**: hit · `Car.OnTriggerEnter2D` in Car.cs:487 (non-fatal branch 491-526)
- **Technique**: one event, six agreeing channels: RPM −0.2 and pending drift/chain break (rules), `boom` SFX, two-layer pooled burst (rings + amber sparks + gold stars), trauma 0.55 + zoom 0.06 + directional kick, `RPM -20%` popup + HUD damage pulse, light haptic.
- **Why**: two or three agreeing channels read as one event and survive a muted/colour-blind channel (P-06, P-07, P-10, P-13); ordinary hits stay below the crash tier (P-11, P-15).
- **Parameters**: `ObstacleRpmPenalty = 0.2`, `ObstacleHitStop = 0.05`, `PopupHeight = 0.9`; burst count 10, power 0.9; trauma 0.55, zoom 0.06, kick 0.26 units, roll ±1.8°; damage vignette alpha 0.55 decaying at 3.2/s, capped by `TryFlash`.
- **Toggle / access**: `Reduce Motion` / `Screen Flashes` (vignette), `Shake Scale` (camera), `Haptics`, `Sound`; gameplay damage itself is never gated.
- **Implemented**: Car.cs:491-526; JuiceFx.cs:268-288; GameUi.cs:567-571,622-635,1100-1131; Sfx.cs:102-105.

### S-04 · Refuel celebration and low-fuel readability · impact 3 / effort 1
- **Moment**: refuel · `Car.OnTriggerEnter2D` in Car.cs:527-536 → `ScoreManager.NotifyRefuel` (ScoreManager.cs:374-382) → `GameUi.HandleRefueled` (GameUi.cs:550-556)
- **Technique**: only fires when the tank is actually below 0.995, then sets fuel to 1, awards +100, plays `REFUEL +100`, pops two rings + green/cyan/gold confetti-style particles, adds camera bump/zoom, green refuel vignette, fuel-bar flash to green and a light haptic. Low fuel is separately signalled by `LOW FUEL` label, red bar and a slow, gated vignette pulse — never by colour alone.
- **Why**: pickups need a readable reward beat (P-03, P-10, P-11); low-fuel warning stays visible without hiding the road (P-17, P-18).
- **Parameters**: `RefuelThreshold = 0.995`; `RefuelBonus = 100`; particles 18; camera trauma 0.22 + 0.1 zoom (Car) and 0.16 + 0.1 (ScoreManager); low-fuel thresholds 0.22 / 0.28; pulse 4.2 rad/s frozen to a static 0.14 under `ReduceMotion`; fade 2.4/s.
- **Toggle / access**: `Reduce Motion`, `Screen Flashes`, `Shake Scale`, `Haptics`, `Sound`.
- **Implemented**: Car.cs:527-536; ScoreManager.cs:374-382; JuiceFx.cs:290-304; GameUi.cs:550-556,948-964,1100-1131; Sfx.cs:128-132.

### S-05 · Pitch-varied pooled SFX · impact 2 / effort 1
- **Moment**: audio · `Sfx.PlayRaw` in Assets/Scritps/Juice/Sfx.cs:61
- **Technique**: 10 pooled voices (oldest stolen when busy), every cue carries a small random pitch offset; bank cues climb with the combo (`1 + min(combo,8) × 0.045`) and add a gem layer from chain 3; crash/impact/refuel/near-miss/unlock cues are built from clips already in `Assets/Resources/Sfx`.
- **Why**: repeated identical samples fatigue the ear; rising pitch tells the player the chain is still paying (P-09, P-11, P-13).
- **Parameters**: `VoiceCount = 10`, `MinPitch = 0.5`, `MaxPitch = 2.4`, jitter ±0.045; bank base 0.72 at pitch `1 + min(combo,8) × 0.045`; gem layer 0.26 + combo × 0.015 at 1.22; crash `boom` 0.82 @0.86 + `wrongClick` 0.32 @0.7; refuel `pop` 0.8 @0.95 + `shield` 0.42 @1.22; near-miss `pop` 0.55 @1.65; unlock `unlockChar` + `gemSoundFX`.
- **Toggle / access**: `JuiceSettings.SoundEnabled` (`Juice.Sound`, default ON).
- **Implemented**: Sfx.cs:10-12,61-144.

### S-06 · Responsive UI kit, menu quick actions and pause · impact 2 / effort 2
- **Moment**: ui_button / transition · `GameUi.BuildMenuOverlay` (GameUi.cs:969), `UiKit.Button` / `UiPressFx` (UiKit.cs:283,442)
- **Technique**: runtime-built overlay canvas (sorting order 1500, CanvasScaler 800×600 match height 1, safe-area fitter), poolable cards/panels with rounded procedural sprites; buttons tint plus scale on hover 1.035 / press 0.94 in unscaled time with click SFX. Menu adds HELP, SETTINGS, LEADERBOARD, BEST chip, and hooks the original GARAGE/SHOP buttons while closing the legacy panel. In-run: GO! banner, fading control hint and pause button; Esc opens/closes/resumes.
- **Why**: UI response must fuse with input (P-01) and small second-order motion makes presses feel tactile (P-03, P-08); layout respects safe areas and readable font sizes (P-18).
- **Parameters**: CanvasSortingOrder 1500; modal pop 0.22 s from scale 0.88 ease-out cubic; GO banner 0.85 s; hint 5.5 s with 0.8 s fade; hover 1.035 / press 0.94 / speed 18; body = LiberationSans SDF, display = digital-7 SDF.
- **Toggle / access**: `Reduce Motion` freezes decorative scaling (GO pop, score/card punch, popup rise ×0.35); `Sound` mutes UI cues; `JuiceSettings.Save()` persists.
- **Implemented**: UiKit.cs (UiSprites, UiFonts, UiPalette, Ui, UiPressFx 442-492, SafeAreaFitter 395-439); GameUi.cs:245-350,446-493,832-868,969-1098,1399-1493.

## Medium changes

### S-07 · Live drift score with bank window, chain multiplier and near-miss bonuses · impact 3 / effort 3
- **Moment**: score · `ScoreManager.UpdateDrift` (ScoreManager.cs:249), `BankDrift` (303), `UpdateDistanceAndScore` (226), `UpdateNearMiss` (401); HUD `GameUi.UpdateHud` (GameUi.cs:832)
- **Technique**: live score shows `banked + floor(pending drift)` so the player watches points charge. Leaving a drift starts a 2.35 s bank window; straightening out banks the pending points, raises the chain multiplier (`x1.0`, `x1.5`, `x2.0` ... capped ×4) and extends a 3 s hold to start the next drift. Obstacles/crashes throw away pending points and reset the chain. Distance, near-misses (pass a blocker at speed and clear it) and refuels feed the same banked score. The HUD drift card shows pending, multiplier, status (`NO CHAIN` / `DRIFTING` / `BANKING...` / `CHAIN READY` / `CHAIN BROKEN`) and a bank/chain progress bar; the top score card counts up with a punch; no banked-only surprise at the results screen.
- **Why**: a visible, at-risk pot makes drifts meaningful and rewards mastery (P-08, P-10, P-11, P-25); the live number is feedback, not decoration (P-01).
- **Parameters**: `BankWindow = 2.35 s`, `ChainHoldWindow = 3.0 s`, `MaxMultiplier = 4`, `MultiplierStep = 0.5`, `BaseDriftScorePerSecond = 78`, `MinDriftSpeed = 1.6`, `MinBankPoints = 8`, `DistanceScorePerMeter = 1.25`, `MetersPerUnit = 4`, `MaxTeleportStep = 5`, `NearMissBonus = 80`, `RefuelBonus = 100`, `NearMissEnterDistance = 1.15`, `NearMissExitDistance = 1.9`, `NearMissMinSpeed = 3.5`, `DriftSparkInterval = 0.065`; drift rate = 78 × `(0.65 + 0.55 × angleFactor)` (angle 18–55°) × `(0.75 + 0.35 × speedFactor)` × `1.2 if boosting` × multiplier; score lerp 12/s; score punch 0.12 decaying 7/s; popup pool 14, life 0.95 s, rise 46 px; bank camera bump `min(0.22 + combo × 0.035, 0.48)` + zoom `0.12 + min(combo,6) × 0.025`; near-miss trauma 0.2 + 0.05 zoom.
- **Toggle / access**: visual punches/rise are reduced under `Reduce Motion`; bank/exposure feedback stays readable in text/numbers without audio or haptics. Gameplay scoring is a deliberate rules addition, not behind the juice toggles.
- **Implemented**: ScoreManager.cs:33-97,127-197,199-330,343-485,488-533; GameUi.cs:520-548,832-964; RoadBlocker.cs:7-37; LeaderboardSystem.cs.

### S-08 · Drift hysteresis, controllable slide and boost rising-edge beat · impact 3 / effort 2
- **Moment**: movement · `Car.UpdateDriftState` (Car.cs:205), `Movement` (283), `Effects` (226), `CheckBoosing` (373)
- **Technique**: drift enter 26° / exit 20° with speed gates removes state flicker. While drifting without boost, a gentle speed bleed plus soft velocity pull toward the nose keeps the slide alive but catchable; boosting while drifting trades most of the extra forward force for stability and raises the speed cap by 10%. Tire screech uses random pitch; boost only fires its burst, vignette and camera punch on the rising edge, not every physics tick.
- **Why**: forgiving, readable control first (P-16, P-26, P-27); perceived controllability depends on drag/grip tuning rather than raw force (P-14).
- **Parameters**: `DriftEnterAngle = 26°`, `DriftExitAngle = 20°`, `DriftEnterMinSpeed = 1.5`, `DriftExitMinSpeed = 1.1`, `DriftDrag = 2.2` units/s², `DriftGripRate = 3.2`/s, `BoostDriftForceFactor = 0.55`, boost cap ×1.1, `TireScreechMinPitch = 0.9`, `TireScreechMaxPitch = 1.15`, `BoostTrauma = 0.12`, `BoostZoomPunch = 0.1`.
- **Toggle / access**: handling numbers are gameplay tuning (not disabled by juice toggles); boost burst/camera/vignette respond to `Reduce Motion`, `Shake Scale`.
- **Implemented**: Car.cs:38-56,205-281,283-323,373-416; JuiceFx.cs:353-361; GameUi.cs:573-576.

### S-09 · Pooled drift sparks, bank/near-miss/boost bursts · impact 2 / effort 2
- **Moment**: visual · `JuiceFx` in Assets/Scritps/Juice/JuiceFx.cs (pool 240, `Update` 379)
- **Technique**: a single procedural mesh/sprite pool serves rings, circles, stars, diamonds and squares with gravity, drag and spin; `DriftSparks` emits every 0.065 s from the rear wheels (amber, cyan while boosting), `ScoreBank` scales star count with combo, `NearMiss` adds a cyan ring + stars at the midpoint, `BoostBurst` emits a short cyan/amber puff, `Confetti` feeds celebration moments. World FX use sorting order 28 (above road, below overlay UI) and tick in unscaled time during menu, slow-mo at 15% during hit-stop while in Play.
- **Why**: layered impact particles need role-based short lifetimes and pooling to avoid GC spikes and visual noise (P-03, P-06, P-11, P-15, P-22).
- **Parameters**: `PoolSize = 240`, `SortingOrder = 28`, `HitStopFxStep = 0.15`, `MaxFrameDt = 0.05`; Impact rings + 10–20 sparks + 4 gold stars; bank stars `clamp(6 + combo × 2, 8, 22)`; near-miss 5 stars; boost 7 puffs; confetti 38 (capped 8 under `ReduceMotion`).
- **Toggle / access**: `Reduce Motion` caps confetti and (in UI) removes spin; particles are cosmetic.
- **Implemented**: JuiceFx.cs:51-54,210-266,268-376,379-432; ScoreManager.cs:332-340.

### S-10 · Settings and accessibility hook · impact 3 / effort 2
- **Moment**: accessibility / transition · `JuiceSettings` (Assets/Scritps/Juice/JuiceSettings.cs), `GameUi.BuildSettings` (GameUi.cs:1714), `TryFlash` (622)
- **Technique**: persistent PlayerPrefs-backed toggles for camera shake intensity, Reduce Motion, Hit Stop, Screen Flashes, Haptics and Sound, all reachable from the menu and pause screen. Effective shake is 0 under Reduce Motion; flashes require both the flash toggle and non-reduced motion; full-screen pulses pass a rolling one-second cap of three. Haptics are mobile-only with light/heavy cooldowns. Settings save when closing the modal.
- **Why**: comfort and access are part of feel; motion/flashing settings and a non-sensory path for information are required (P-17, P-18; accessibility defaults).
- **Parameters**: keys `Juice.ShakeScale` (default 1), `Juice.ReduceMotion` (0), `Juice.HitStop` (1), `Juice.Flashes` (1), `Juice.Haptics` (1), `Juice.Sound` (1); `HapticCooldownLight = 0.14 s`, `HapticCooldownHeavy = 0.28 s`; `MaxFlashesPerSecond = 3`, `FlashWindow = 1 s`.
- **Toggle / access**: all six live in SETTINGS; `JuiceSettings.Save()` on close.
- **Implemented**: JuiceSettings.cs:10-171; GameUi.cs:622-635,1714-1819; CameraManager.cs:150,167,174; Sfx.cs:63; JuiceRuntime.cs:49.

### S-11 · Local top-10 leaderboard and saved records · impact 2 / effort 2
- **Moment**: score / persistence · `LeaderboardSystem.Submit` (LeaderboardSystem.cs:117), `GetSummary` (98), `GameUi.BuildLeaderboard` (GameUi.cs:1883)
- **Technique**: every finished run is submitted once (idempotent `FinishRun`) as a `RunRecord` (score, distance, max combo, best drift, duration, car, date, continued flag). JSON is stored in PlayerPrefs under `RonRun.Leaderboard.v1`, sorted score desc → distance desc → duration asc, trimmed to 10; corrupt JSON loads as an empty board. Menu shows a BEST chip; results show rank / new-best / top-10 ribbon; the LEADERBOARD modal shows best score, distance, max chain, total runs and the top-10 table highlighting the just-finished entry.
- **Why**: saved mastery records give runs meaning after a loss (P-19, P-25); a loss screen should show what went well.
- **Parameters**: `MaxEntries = 10`; key `RonRun.Leaderboard.v1`; summary = best score, best distance, best combo, total runs; results count-up `0.9 s`, ribbon labels `RUN COMPLETE` / `TOP 10 FINISH` / `NEW PERSONAL BEST!`.
- **Toggle / access**: no toggle needed; read-only persistent data. Clear PlayerPrefs key to reset locally.
- **Implemented**: LeaderboardSystem.cs:5-154; ScoreManager.cs:488-533; GameUi.cs:1883-2006 (and `RefreshBestChip`).

### S-12 · Garage/shop upgrade with animated stats and purchase feedback · impact 3 / effort 3
- **Moment**: ui_button · `GameUi.BuildShop` (GameUi.cs:2008), `OpenShop` (2108), `SelectShopIndex` (2136), `RefreshShopDetail` (2197), `UpdateShopBars` (2302), `HandleShopActionClick` (2314)
- **Technique**: GARAGE modal with a 5-car list (status LOCKED + price / OWNED / SELECTED), selected car preview sprite, friendly name, tagline, four animated bars (`TOP SPEED`, `ACCELERATION`, `HANDLING`, `FUEL ECO`) derived from `CarData`, live money chip, and one contextual action button (`SELECTED`, `SELECT`, `BUY • N COINS`, `NEED N COINS`, `NOT ENOUGH COINS`). Buying deducts coins, persists unlock (`CarUnlocked_<index>`), selects the car, plays unlock SFX + banner + confetti; insufficient funds show a deny caption/button pulse + error cue. Results can jump into the garage and return to results.
- **Why**: shop decisions need clear affordances and immediate confirmation (P-01, P-10, P-13); purchases are real progress worth a small celebration (P-19).
- **Parameters**: `ShopStatCount = 4`, `ShopBarLerpRate = 9`; names/taglines in `CarCatalog`; stat normalization: speed / `CarData.MaxMovementSpeed` (display ×10 km/h), acceleration / `MaxMovemetAcceleration`, handling / `MaxRotationSpeed` (deg/s), fuel eco `1 − FuelConsumption / MaxFuelConsumption`; banner enter 0.22 s / hold 1.9 s / exit 0.35 s, top Y −36 px; unlock confetti 40.
- **Toggle / access**: `Reduce Motion` reduces confetti and spin; `Sound` mutes unlock/deny cues; purchase states always also appear as text.
- **Implemented**: GameUi.cs:2008-2358; CarCatalog.cs:14-103; GameManager.cs:184-244; MenuManager.cs:128-176; JuiceFx.cs:363-376; GameUi.cs:1215-1251.

## Signature moments

### S-13 · Results ceremony and personal-best celebration · impact 4 / effort 2
- **Moment**: score / finish · `GameUi.BuildResults` (GameUi.cs:1495), `PresentResults` (1539), `UpdateResultsCount` (1637), `FillResultsContent` (1581)
- **Technique**: results modal animates in over 0.22 s, hides HUD/pause, labels the ribbon (`NEW PERSONAL BEST!` gold, `TOP 10 FINISH` cyan, otherwise `RUN COMPLETE`), counts the final score from 0 over 0.9 s (ease-out cubic) with a gold score, shows rank line, car + `clean run`/`continued run` meta and four stat boxes (DISTANCE, BEST CHAIN, BEST DRIFT, TIME). New best triggers `Sfx.PlayUnlock`, 40 confetti and a second small confetti puff when the count-up lands; top-10 triggers 18 then 8. Actions: GARAGE, LEADERBOARD, RETRY.
- **Why**: the finish is the payoff; staged count-up + celebration reward meaning, not every action (P-08, P-11, P-19). The live HUD is replaced by the results only when state is `Finish`.
- **Parameters**: `ModalPopTime = 0.22 s`, `ModalPopStartScale = 0.88`; `ResultCountDuration = 0.9 s`; confetti pool 56, gravity 380, drag 0.9; new-best 40 + 16, top-10 18 + 8; `ReduceMotion` caps any burst to 8 and zeroes spin.
- **Toggle / access**: `Reduce Motion`, `Sound`; every celebration fact is also stated in ribbon/rank/stats text.
- **Implemented**: GameUi.cs:1399-1664,1215-1293; ScoreManager.cs:488-533; LeaderboardSystem.cs.

### S-14 · Crash slow-mo, camera weight and continue recovery beat · impact 4 / effort 2
- **Moment**: death / continue · `Car.Lose` (Car.cs:422), `Lose` callers `Car.OnTriggerEnter2D` (502-506), `Car.OnCollisionEnter2D` (582-590), `Car.Update` fuel-out (163-167), `ContnueDriving` (648-671); `GameManager.OpenWaitForLosePanel` (248-254)
- **Technique**: any fatal crash turns the engine off, plays crash SFX (pitch 0.85–1.1) + `Sfx.PlayCrash`, breaks bank/chain, spawns a 20-particle red impact burst, heavy trauma 0.95 + zoom 0.2 + upward kick, heavy haptic, and shows `CRASH!` / `WRECKED!` / `OUT OF FUEL!`. `OpenWaitForLosePanel` cancels hit-stop (without restoring), sets 0.2 s slow-mo and enters `WaitLose`; camera keeps impulses through the wait panel. Continue resets pending/combo, marks the run `continued`, restores engine, fires EMP (3 particles, 1 under Reduce Motion) + trauma 0.3/zoom 0.12 and returns through `Contnue` → `Play` with camera smoothing preserved. `Lose` is guarded by `isEngineOn` so the death beat cannot double-fire.
- **Why**: the heaviest event gets the biggest, longest beat (P-03, P-04, P-11); slow-mo and shake are cancelled or restored on every exit path (P-17, P-18).
- **Parameters**: `CrashMinPitch = 0.85`, `CrashMaxPitch = 1.1`; impact count 20, power 1.5; trauma 0.95, zoom 0.2, kick y 0.35 / roll ±2.2°; slow-mo 0.2; EMP count 3 / 1; continue trauma 0.3, zoom 0.12; popup life 1.6 s at height 0.9.
- **Toggle / access**: `Hit Stop` (non-fatal obstacle freeze only), `Shake Scale` / `Reduce Motion` (trauma/kick/zoom), `Haptics`, `Sound`, `Screen Flashes`; death rules unchanged.
- **Implemented**: Car.cs:422-449,502-506,582-590,648-671; GameManager.cs:248-293; ScoreManager.cs:141-177,358-371; CameraManager.cs:243-289; GameUi.cs:402-407,446-493; JuiceFx.cs:268-288; Sfx.cs:107-111.

## Over-juice and accessibility

- **Flash cap** in GameUi.TryFlash (Assets/Scritps/Juice/GameUi.cs:622): rolling 1 s window, at most `MaxFlashesPerSecond = 3` full-screen pulses. Damage feedback is an edge vignette (alpha ×0.55, 3.2/s decay), not a saturated red full-screen flash. Turning `Screen Flashes` off or `Reduce Motion` on disables it (`JuiceSettings.FlashesAllowed`).
- **Reduce Motion** (JuiceSettings.cs:48,135,138): zeroes effective shake/kick/zoom punch, freezes the low-fuel vignette pulse (holds static 0.14), removes GO/score/card punch scaling, shortens popup rise to 35%, caps all confetti bursts to 8 and stops confetti spin, reduces EMP particles to 1. Looping decorative motion therefore holds a static state rather than vanishing.
- **Gameplay-critical information is never carried only by shake, colour, flash or sound**: score/pending/multiplier/status are numeric + text on the HUD; low fuel shows `LOW FUEL` + bar; combo break shows `DRIFT LOST`/`CHAIN BROKEN`; shop states and insufficient funds are written on the button/caption; results show rank/ribbon/stats as text. Toggles off leaves rules unchanged (handling/scoring tuning is a deliberate gameplay change, not gated by juice toggles).
- **Hit-stop / time-scale safety**: hit-stop runs only in `Play`, never while paused, is refused below ~0 scale, stores the restore scale and restores it in `Update` or `CancelHitStop`; `OpenWaitForLosePanel`, `ShowAdvertise`, `AdvertiseReward`, `LoseGame`, `RestartGame`, `PauseGame`, `ResumeGame`, `RestartRun` all cancel hit-stop before setting their own scale; `OnApplicationQuit` restores 1; `MenuManager.SlowMotion` stops touching scale while hit-stopped.
- **`scattered_feel_constants` (low)** in `JuiceRuntime.HitStop`, `Car.OnTriggerEnter2D`, `CameraManager.AddTrauma` and `ScoreManager.BankDrift`: each class has a named tuning block at the top, but a few event-local values (trauma amounts, combo zoom terms) remain literals at call sites instead of one frozen shared table (P-29). If the feel is tuned often, promote those call-site values into the class constants tables (or a shared `FeelTuning` table) next; no behaviour change needed now.
- **Scanner risks remaining**: `spawn_in_update` in Epic Toon FX demo `ETFXFireProjectile.cs:27` and `ETFXProjectileScript.cs:25` (third-party demo scripts; not referenced by gameplay); `timescale_zero` in `GameManager.ShowAdvertise` (Assets/Scritps/+Managers/GameManager.cs:256) — verified restored in `AdvertiseReward` (269, both rewarded and failed branches reach `Contnue`/`LoseGame`), `LoseGame` (289) and `RestartGame` (307), with hit-stop cancelled first on each path.
- **Baseline findings cleared**: `no_shake_toggle`, `no_pitch_variation` and `no_hit_stop` are absent from the after-scan.

## Not checked

- Scene YAML, prefabs and Animator controllers were not hand-edited or opened in a running Editor; `RoadBlocker` components on the hazards tagged `RoadBlocker` are assumed for near-miss tracking (without the component the near-miss loop simply has no entries; no error), and `CarData` values baked into prefabs may differ from the class defaults quoted here.
- Audio clip contents/loudness and mixer routing were not auditioned; cues silently no-op if a clip is missing from `Resources/Sfx`.
- No Play Mode, device (Android haptics/safe area) or automated runtime test was run: the Unity Editor was open and no Unity MCP/driver was available, so verification is a clean compile only (`Assembly-CSharp.csproj`, Unity 6000.6.4f1 bundled dotnet, 0 errors, 2 pre-existing CS0162 warnings in `Police.cs:36` and `AICar.cs:364`). New files do not have `.meta` files yet; Unity generates them on reimport.
- Third-party packages/demo scripts (`Epic Toon FX`, `2DxFX`) were not reviewed or changed. No new packages were added.
- Performance/GC profiling, Android build and build size were not measured.
- Localisation was not added; new UI strings are English.
