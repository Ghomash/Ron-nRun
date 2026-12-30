# Juice changes — Ron'nRun

Date: 26 Dec 2026
Batch: S-01 through S-14 from [juice-report.md](juice-report.md) (user asked for a broad gameplay/juice/UI upgrade, so these were applied together). No new packages, no scene/prefab YAML edits; all runtime UI and FX are built from code.
Version control: `git` is not available in `PATH` here, so nothing was committed. The working tree also contains the earlier uncommitted project-error fixes from the previous pass. New files under `Assets/Scritps/Juice/` have no `.meta` files yet; Unity generates them on reimport.

## Check and scanner results

- Compile check: `"C:\Program Files\Unity\Hub\Editor\6000.6.4f1\Editor\Data\DotNetSdk\dotnet.exe" build Assembly-CSharp.csproj -nologo -v:m` → **Build succeeded, 0 errors**, 2 pre-existing warnings (`CS0162` unreachable code in `Assets/Scritps/Car/Police.cs:36` and `Assets/Scritps/Car/AICar.cs:364`).
- No Play Mode / device test was possible (Unity Editor already open, no Unity MCP/driver); verification is compile-only. Feel still needs a playtest (P-20).
- `juice_scan.py 1.9.0` before this pass: 34 files, 348 functions, 88 moments. Findings: `no_shake_toggle` (high), `no_pitch_variation` (medium), `no_hit_stop` (medium).
- `juice_scan.py 1.9.0` after this pass: 44 files, 567 functions, 143 moments. Findings: only `scattered_feel_constants` (low). Risks: `spawn_in_update` in two Epic Toon FX demo scripts (not gameplay) and `timescale_zero` in `GameManager.ShowAdvertise` (`GameManager.cs:256`), audited as restored on every exit path below.
- After-scan project findings, quoted:

```text
## Project findings

- **scattered_feel_constants** (low): Feel numbers (coyote, buffer, squash, jump lift, step, shake) are set as literals in several files; gather them in one frozen tuning table (P-29).

## Risks (possible over-juicing or bugs)

- **spawn_in_update** `Update` in Assets/Epic Toon FX/Demo/Scripts/ETFXFireProjectile.cs:27: ...
- **spawn_in_update** `FixedUpdate` in Assets/Epic Toon FX/Demo/Scripts/ETFXProjectileScript.cs:25: ...
- **timescale_zero** `ShowAdvertise` in Assets/Scritps/+Managers/GameManager.cs:256: Time is frozen here; confirm it is restored ...
```

## Suggestions applied

| ID | Suggestion | Main implementation | Toggle / access |
|---|---|---|---|
| S-01 | Hit-stop on obstacle hits (0.05 s, 0.05 s cooldown); FX tick at 15% | `JuiceRuntime.HitStop`/`Update`/`CancelHitStop`, `Car.OnTriggerEnter2D`, `JuiceFx.Update` | `JuiceSettings.HitStopEnabled` (`Juice.HitStop`) |
| S-02 | Trauma² shake, directional kick, speed/drift/boost zoom, look-ahead, teleport snap | `CameraManager.LateUpdate`, `AddTrauma`, `AddKick`, `AddNoise`, state callbacks in `CameraManager.cs` | `ShakeScale`, `ReduceMotion` |
| S-03 | Obstacle hit multi-channel feedback (SFX, burst, flash, popup, kick, haptic, chain break) | `Car.OnTriggerEnter2D` non-fatal branch, `JuiceFx.Impact`, `GameUi.PulseDamage`/`ShowPopup`, `Sfx.PlayImpact` | `ReduceMotion`, `ShakeScale`, `Flashes`, `Haptics`, `Sound` |
| S-04 | Refuel celebration (+100, popup, burst, vignette, fuel pulse) and low-fuel cue | `Car.OnTriggerEnter2D` fuel branch, `ScoreManager.NotifyRefuel`, `GameUi.HandleRefueled`/`UpdateVignettes`, `JuiceFx.Refuel`, `Sfx.PlayRefuel` | `ReduceMotion`, `ShakeScale`, `Flashes`, `Haptics`, `Sound` |
| S-05 | Pooled pitch-varied SFX; combo bank pitch ladder | `Sfx` (10 voices, ±0.045 pitch jitter, event cues) | `SoundEnabled` (`Juice.Sound`) |
| S-06 | Runtime UI kit, press/hover feedback, menu quick actions, GO banner, hint, pause | `UiKit` (`UiSprites`, `UiFonts`, `UiPalette`, `Ui`, `UiPressFx`, `SafeAreaFitter`), `GameUi.BuildHud`/`BuildMenuOverlay`/`HookOriginalMenuButtons` | `ReduceMotion` (decorative scaling), `Sound` |
| S-07 | Live drift score, pending pot, bank window, chain multiplier, distance/near-miss/refuel scoring, HUD drift card | `ScoreManager` (all scoring), `RoadBlocker` registry, `GameUi.UpdateHud`, `HandleDriftBanked/Broken/NearMiss/Refueled` | Gameplay rules (always on); visual punches reduced by `ReduceMotion` |
| S-08 | Drift hysteresis, controllable drag/grip, boost force trade-off, boost rising-edge beat | `Car.UpdateDriftState`, `Movement`, `Effects`, `CheckBoosing`, `ContnueDriving` | Handling is gameplay tuning; boost visuals respect `ReduceMotion`/`ShakeScale` |
| S-09 | Pooled world particles: drift sparks, bank, near-miss, boost, impact, refuel, confetti | `JuiceFx` (pool 240), `ScoreManager.EmitDriftSparks` | `ReduceMotion` (confetti cap/spin) |
| S-10 | Persistent settings & accessibility (shake slider, reduce motion, hit-stop, flashes, haptics, sound) | `JuiceSettings`, `GameUi.BuildSettings`, `TryFlash` | `Juice.ShakeScale`, `Juice.ReduceMotion`, `Juice.HitStop`, `Juice.Flashes`, `Juice.Haptics`, `Juice.Sound` |
| S-11 | Local top-10 leaderboard in PlayerPrefs + BEST chip + results rank | `LeaderboardSystem`, `ScoreManager.FinishRun`, `GameUi.BuildLeaderboard`, `RefreshBestChip` | No toggle; key `RonRun.Leaderboard.v1` |
| S-12 | Garage/shop with 5 named cars, preview, animated stats, buy/select states, unlock feedback, return-to-results | `CarCatalog`, `GameUi.BuildShop`/`OpenShop`/`RefreshShopDetail`/`UpdateShopBars`/`HandleShopActionClick`, `GameManager.BuyCar`/`SetSelectCarIndex`, `MenuManager.SelectCar`/`BuyCar` | `ReduceMotion`, `Sound`; purchase state always in text |
| S-13 | Results ceremony: ribbon, count-up, stats, confetti, new-best/top-10 ranks, actions | `GameUi.BuildResults`/`PresentResults`/`FillResultsContent`/`UpdateResultsCount`, `ScoreManager.FinishRun` | `ReduceMotion` (confetti cap 8, no spin), `Sound` |
| S-14 | Crash/wreck/fuel-out slow-mo beat, big camera/FX/haptic response, continue recovery beat | `Car.Lose`, `Car.ContnueDriving`, `Car.Update`, `GameManager.OpenWaitForLosePanel`, `ScoreManager.OnWaitForLoseAction`/`NotifyCrash`, `CameraManager` state hooks | `HitStop` (obstacle freeze only), `ShakeScale`/`ReduceMotion`, `Haptics`, `Sound`, `Flashes`; death rules unchanged |

## Files added

| File | Purpose |
|---|---|
| `Assets/Scritps/Juice/JuiceSettings.cs` | PlayerPrefs-backed toggles, effective shake/flash helpers, mobile haptics with light/heavy cooldowns, `Save()`, `OnChanged`. |
| `Assets/Scritps/Juice/JuiceRuntime.cs` | Persistent `[JuiceRuntime]` driver (bootstrap before scene load, `DontDestroyOnLoad`) for hit-stop and hosted SFX voices. |
| `Assets/Scritps/Juice/Sfx.cs` | 10 pooled voices, clip lookup from `Resources/Sfx`, random pitch jitter, UI/gameplay cues. |
| `Assets/Scritps/Juice/ScoreManager.cs` | Live drift scoring, bank window, chain multiplier, distance/near-miss/refuel bonuses, `RunSummary`, `RunCompleted`, idempotent `FinishRun` submitting to the leaderboard. |
| `Assets/Scritps/Juice/JuiceFx.cs` | Pooled 240-particle procedural world FX with sorting order 28 and hit-stop slow tick. |
| `Assets/Scritps/Juice/JuiceBootstrap.cs` | After-scene-load boot: ensures `JuiceRuntime`, creates `[GameJuice]` with `ScoreManager`, `JuiceFx`, `GameUi` on every scene load. |
| `Assets/Scritps/Juice/UiKit.cs` | Procedural sprites (rounded, circle, soft circle, vignette, white), TMP font lookup, palette, UI builders, `UiPressFx`, `SafeAreaFitter`. |
| `Assets/Scritps/Juice/CarCatalog.cs` | Friendly names (City Hatch, Street Bruiser, Turbo Bolt, Night Runner, Drift King), taglines, short names, 4 normalized `CarData` stats. |
| `Assets/Scritps/Juice/LeaderboardSystem.cs` | JSON top-10 leaderboard in PlayerPrefs (`RonRun.Leaderboard.v1`), corrupt-data safe, `Submit`, `GetTop`, `GetSummary`, `GetBestScore`. |
| `Assets/Scritps/Juice/GameUi.cs` | Runtime overlay UI (sorting order 1500): HUD, menu overlay, vignettes, popup/confetti pools, results, pause, settings, how-to, leaderboard, garage/shop, unlock banner. |

## Existing files changed

| File | What changed |
|---|---|
| `Assets/Scritps/Car/Car.cs` | Drift hysteresis + drag/grip tuning; boost speed cap ×1.1; obstacle branch now gives RPM −0.2, SFX, hit-stop, camera kick/zoom, burst, popup, damage pulse, haptic, chain break; refuel threshold 0.995 with refuel FX/camera; `Lose(message, color, point)` single death path with crash SFX/FX/camera/haptic, popup and fuel-out `OUT OF FUEL!`; `rpm <= 0` → `WRECKED!`; `OnCollisionEnter2D` → `CRASH!`; tire/crash pitch ranges; boost rising-edge burst/vignette/camera; `ContnueDriving` EMP count reduced under ReduceMotion + continue camera bump; null guards and `BodyCollider`/`velocity` accessors. |
| `Assets/Scritps/+Managers/CameraManager.cs` | Follow/zoom/shake/kick rewrite in `LateUpdate`; unscaled-time impulses; `ResetSmoothing`, `ClearImpulses`, `AddTrauma`, `AddKick`, `AddNoise` (delegates to trauma), state callbacks; `GameUi.IsPaused` guard; legacy inspector/gizmos kept. |
| `Assets/Scritps/+Managers/GameManager.cs` | `OnMoneyChanged` event; per-car unlock persistence (`CarUnlocked_i`) and safe selection restore; `OnMoneyChanged` fired from `money` setter; cancels hit-stop before time-scale changes and resets paused UI/AudioListener on restart. |
| `Assets/Scritps/+Managers/MenuManager.cs` | Null guards in money text/animation and car select/buy; `SlowMotion` respects `JuiceRuntime.IsHitStopped`; `OnPlayButtonClick` clears slow-mo coroutine and restores time scale 1; safe selection/unlock preview handling. |
| `Assets/Scritps/Road/RoadBlocker.cs` | Static active registry (`Active`) plus cached `BlockerCollider` for near-miss distance checks. |
| `Assets/Scritps/InMenu/Dashboard.cs` | Null guards for gauges/steering wheel/odometer; odometer now driven by `GameManager.levelStartTime` instead of unset accumulator. |
| `Assembly-CSharp.csproj` | Explicit `<Compile Include="Assets\Scritps\Juice\*.cs" />` entries for the 10 new files. |

Earlier uncommitted project-error fixes (e.g. Tapsell/PlayServicesResolver cleanup, TMP shader includes, `CarData.PriceVideo`, `new` modifiers, enum `ToString` shadowing fix) are separate from this juice pass and remain in the same working tree.

## Constants added (key values)

| File | Constants / values |
|---|---|
| `JuiceRuntime.cs` | Hit-stop: restore scale clamped `0.01..1`, default `cooldown 0.06 s` parameter (obstacle call uses `0.05 s`); only in `Play`, not paused, not already at scale ≤0.0001, cooldown-gated; restores on `Update`, `CancelHitStop`, state change, `OnApplicationQuit` (1f). |
| `CameraManager.cs` | `MenuOrthoBase 5`, `MenuOrthoNoise 1`, `MenuOrthoSmoothRate 2.4`, `PlayOrthoRpmLow 7.0`, `PlayOrthoRpmHigh 8.7`, `PlayOrthoDriftBonus 0.3`, `PlayOrthoBoostBonus 0.42`, `PlayOrthoMin 6.2`, `PlayOrthoMax 9.9`, `OrthoSmoothRate 3.4`, `ZoomKickMin 5.6`, `ZoomKickMax 10.6`, `FollowSmoothRate 8`, `LookAheadFactor 0.28`, `LookAheadMax 2.4`, `LookAheadSmoothRate 4.5`, `TeleportSnapDistance 6`, `CameraZ -10`, `MaxShakeOffset 0.42`, `MaxShakeRoll 1.7`, `TraumaDecayPerSecond 1.35`, `ShakeTimeRate 26`, `KickDecayRate 6.5`, `MaxKickOffset 2.5`, `MaxKickRoll 8`, `MaxKickZoom 1.6`, `MaxUnscaledStep 0.05`. |
| `ScoreManager.cs` | `BankWindow 2.35`, `ChainHoldWindow 3.0`, `MaxMultiplier 4`, `MultiplierStep 0.5`, `BaseDriftScorePerSecond 78`, `MinDriftSpeed 1.6`, `MinBankPoints 8`, `DistanceScorePerMeter 1.25`, `MetersPerUnit 4`, `MaxTeleportStep 5`, `NearMissBonus 80`, `RefuelBonus 100`, `NearMissEnterDistance 1.15`, `NearMissExitDistance 1.9`, `NearMissMinSpeed 3.5`, `DriftSparkInterval 0.065`. Event-local values in calls: drift angle 18–55°, rate factors `0.65 + 0.55×angle`, `0.75 + 0.35×speed`, boost ×1.2; bank camera trauma `min(0.22 + combo×0.035, 0.48)`, zoom `0.12 + min(combo,6)×0.025`; near-miss trauma 0.2/zoom 0.05; refuel trauma 0.16/zoom 0.1. |
| `Car.cs` | `DriftEnterAngle 26`, `DriftExitAngle 20`, `DriftEnterMinSpeed 1.5`, `DriftExitMinSpeed 1.1`, `DriftDrag 2.2`, `DriftGripRate 3.2`, `BoostDriftForceFactor 0.55`, `ObstacleRpmPenalty 0.2`, `ObstacleHitStop 0.05`, `TireScreechMinPitch 0.9`, `TireScreechMaxPitch 1.15`, `CrashMinPitch 0.85`, `CrashMaxPitch 1.1`, `RefuelThreshold 0.995`, `PopupHeight 0.9`, `BoostTrauma 0.12`, `BoostZoomPunch 0.1`; boost max-speed factor `1.1` and event-local values at call sites: obstacle trauma 0.55/zoom 0.06/kick 0.26/roll ±1.8°, burst count 10/power 0.9, popup 22/font 1.0 s life; refuel trauma 0.22/zoom 0.1/particles 18; crash burst count 20/power 1.5, trauma 0.95/zoom 0.2/kick y 0.35/roll ±2.2°, popup 28/1.6 s; continue trauma 0.3/zoom 0.12, EMP 3 (1 reduced). |
| `GameUi.cs` | `CanvasSortingOrder 1500`, `ModalPopTime 0.22`, `ModalPopStartScale 0.88`, `GoBannerDuration 0.85`, `HintDuration 5.5`, `HintFadeTime 0.8`, `ScoreLerpRate 12`, `PunchDecayRate 7`, `PopupLife 0.95`, `PopupRise 46`, `PopupPoolSize 14`, `MaxFlashesPerSecond 3`, `FlashWindow 1`, `LowFuelThreshold 0.22`, `LowFuelEnterThreshold 0.28`, `DamageFadeRate 3.2`, `BoostFadeRate 2.4`, `ResultCountDuration 0.9`, `ConfettiPoolSize 56`, `ConfettiGravity 380`, `ConfettiDrag 0.9`, `BannerEnterTime 0.22`, `BannerHoldTime 1.9`, `BannerExitTime 0.35`, `BannerTopY -36`, `ShopStatCount 4`, `ShopBarLerpRate 9`. |
| `JuiceFx.cs` | `PoolSize 240`, `SortingOrder 28`, `HitStopFxStep 0.15`, `MaxFrameDt 0.05`; colors Gold, Amber, Cyan, Green, Red, White, Pink, Purple. |
| `JuiceSettings.cs` | PlayerPrefs keys `Juice.ShakeScale` (1), `Juice.ReduceMotion` (0), `Juice.HitStop` (1), `Juice.Flashes` (1), `Juice.Haptics` (1), `Juice.Sound` (1); `HapticCooldownLight 0.14`, `HapticCooldownHeavy 0.28`; effective shake 0 under ReduceMotion; flashes require `Flashes && !ReduceMotion`. |
| `Sfx.cs` | `VoiceCount 10`, `MinPitch 0.5`, `MaxPitch 2.4`, jitter ±0.045; cues: click 0.48, back 0.4 @0.78, select 0.72, deny 0.5 @1.05, pause 0.45 @0.9, resume 0.45 @1.08, start 0.55, impact `boom` 0.58 @0.98, crash `boom` 0.82 @0.86 + `wrongClick` 0.32 @0.7, bank `pop` 0.72 at `1 + min(combo,8)×0.045` + gem from chain 3, refuel `pop` 0.8 @0.95 + `shield` 0.42 @1.22, near-miss `pop` 0.55 @1.65, unlock `unlockChar` 0.85 + `gemSoundFX` 0.34 @1.12. |
| `UiKit.cs` | `UiPressFx`: `HoverScale 1.035`, `PressScale 0.94`, `Speed 18`; safe area fitter updates on resolution/safe-area change. |
| `LeaderboardSystem.cs` | `MaxEntries 10`, key `RonRun.Leaderboard.v1`; sort score desc → distance desc → duration asc. |
| `GameUi.cs` / `GameManager.cs` / `MenuManager.cs` | Shop/car strings, data keys `CarUnlocked_<index>`, `SelectedCarIndex`, `Money`; `Shop` stats derived via `CarCatalog` from `CarData`. |

## State and time-scale audit

- `JuiceRuntime.HitStop` (`JuiceRuntime.cs:47-61`) only runs in `GameState.Play`, not while paused, refuses scale ≤0.0001, stores restore scale, sets 0; restored in `Update` (88-94), `CancelHitStop` (67-76), `OnApplicationQuit` (97-104 → 1f); `CancelHitStop(false)` is used by callers that immediately set their own scale.
- `GameManager.OpenWaitForLosePanel` (248-254): `CancelHitStop(false)` → scale 0.2 → `WaitLose`.
- `GameManager.ShowAdvertise` (256-264): `CancelHitStop(false)` → `ShowAd` → scale 0.
- `GameManager.AdvertiseReward` (266-284): `CancelHitStop(false)` → scale 1 → rewarded: `Contnue` + delayed `Play`; failed: `LoseGame`.
- `GameManager.LoseGame` (286-293): `CancelHitStop(false)` → scale 1 → `Finish`.
- `GameManager.RestartGame` (297-312): `CancelHitStop(false)` → `GameUi.ResetForReload()` → scale 1 → `AudioListener.pause = false` → load scene 0.
- `GameUi.PauseGame` (446-456): cancels hit-stop, scale 0, `AudioListener.pause = true`; `ResumeGame` (458-468): unpauses, cancels hit-stop, scale 1; `RestartRun` (1698-1709): unpauses + cancels hit-stop + scale 1 before restart; `ResetForReload` (323-327) clears pause + `AudioListener.pause`.
- `MenuManager.SlowMotion` (86-96): ramp stops while `JuiceRuntime.IsHitStopped`, and only sets scale 1 when not hit-stopped; `OnPlayButtonClick` (99-112) stops slow-mo and sets scale 1. `WaitForLoseTimeOut` → `LoseGame` restores 1.

## How to revert

No-code / in-game (preferred for feel changes; rules and scoring are unchanged):
1. Open **SETTINGS** from the menu or pause modal.
2. Set **CAMERA SHAKE** to 0%, turn **REDUCE MOTION** ON (also zeroes shake/kick/zoom punch and disables flashes), turn **HIT STOP**, **SCREEN FLASHES**, **HAPTICS** and **SOUND** OFF as desired.
3. Settings are stored per device in PlayerPrefs under `Juice.*`; delete those keys (or call `PlayerPrefs.DeleteKey("Juice.ShakeScale")` etc.) to return to defaults.

Surgical code revert (remove one suggestion):
- S-01 / S-14 hit-stop: remove `JuiceRuntime.HitStop(...)` call in `Car.OnTriggerEnter2D` (Car.cs:511) and the `JuiceRuntime.CancelHitStop(false)` lines in `GameManager.cs:250,258,268,288,305` / `GameUi.cs:474,488,1728` if removing the runtime entirely.
- S-02 camera: restore `CameraManager.cs` from the pre-edit snapshot (see below) or set `JuiceSettings.ShakeScale = 0` in `JuiceSettings.ShakeScale` getter fallback if you want a permanent code-level off switch without touching other scripts.
- S-03 / S-04 / S-14 `Car.cs`: remove the feedback calls after `rpm = ...` / in `Lose` / fuel branch; rules (`rpm`, `fule`, `Lose` state) are separate lines and should stay.
- S-07 scoring / HUD: remove the `[GameJuice]` `ScoreManager` component creation in `JuiceBootstrap.BootScene` (JuiceBootstrap.cs:30) and hide/remove `GameUi` HUD score/drift cards (`GameUi.BuildHud`); leaderboard/results UI depends on `ScoreManager`, so remove those components together if removing scoring entirely.
- S-10 settings: remove `JuiceSettings` usage from `CameraManager`, `Sfx`, `JuiceRuntime`, `GameUi` and delete `BuildSettings`; PlayerPrefs keys can remain harmlessly.

Full removal of the juice layer:
1. Delete `Assets/Scritps/Juice/` (all 10 `.cs` files and their `.meta` files once Unity creates them).
2. Remove the ten `<Compile Include="Assets\Scritps\Juice\*.cs" />` entries from `Assembly-CSharp.csproj`.
3. Revert the juice hunks in `Assets/Scritps/Car/Car.cs`, `Assets/Scritps/+Managers/CameraManager.cs`, `Assets/Scritps/+Managers/GameManager.cs`, `Assets/Scritps/+Managers/MenuManager.cs`, `Assets/Scritps/Road/RoadBlocker.cs` and `Assets/Scritps/InMenu/Dashboard.cs`.
4. Pre-edit snapshots are in `C:\Users\AMIR\AppData\Local\Temp\opencode\RonRunBackup\` (`Assets_Scritps_Car_Car.cs`, `Assets_Scritps_+Managers_CameraManager.cs`, `Assets_Scritps_+Managers_GameManager.cs`, `Assets_Scritps_+Managers_MenuManager.cs`, `Assets_Scritps_Road_RoadBlocker.cs`, `Assets_Scritps_InMenu_Dashboard.cs`, `Assembly-CSharp.csproj`). Copying them wholesale rolls back this pass and may also drop earlier project-error fixes in those files, so port only the hunks you need if you want to keep those fixes.
5. If you want to clear saved records/ownership test data too, remove PlayerPrefs key `RonRun.Leaderboard.v1` (and `CarUnlocked_*`, `Money`, `SelectedCarIndex` only if you intend a full data reset).

## First constants to tune in play

1. **Scoring pace**: `ScoreManager.BankWindow` (2.35 s, `ScoreManager.cs:33`) and `BaseDriftScorePerSecond` (78, `ScoreManager.cs:37`) — shorter window = more frantic banking; lower rate = calmer numbers.
2. **Drift feel**: `Car.DriftDrag` (2.2, `Car.cs:42`) and `DriftGripRate` (3.2, `Car.cs:43`) — lower drag/grip = longer, looser slides; raise them for tighter control.
3. **Camera punch**: `CameraManager.MaxShakeOffset` (0.42, `CameraManager.cs:38`), `TraumaDecayPerSecond` (1.35, `CameraManager.cs:40`) and `Car.ObstacleHitStop` (0.05, `Car.cs:48`) — tune by eye first, then by other players (P-20).

## 2026-12-29 — Road coin pickup

`ArcadeRoad.Collect` awards one coin immediately, then plays a pooled gold impact with eight particles and a 0.26 s hop. The hop uses a 1.15 unit lateral offset, 0.85 unit lift and a 1.45 scale pulse. `Sfx.PlayCoin` uses volume 0.48 and a pitch step of 0.08 for pickups within 0.55 s, capped at four steps. Reduce Motion skips the hop and burst. Sound and Haptics use existing settings. To disable the effect while retaining rewards, hide the sprite on collection and remove the feedback calls after the award. Verified in an isolated Unity Play Mode run. Phone haptics and audio balance remain untested.
