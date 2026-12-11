# RiseOn Bootstrapper

Orchestrate application startup with steps that have type, dependencies, readable state at any time, and error recovery decisions. Dev configured at **Project Settings > RiseOn > Bootstrapper**; The boot session lives on the application and does not depend on scene loading.

Package `com.riseon.bootstrapper`, namespace `RiseOn.Bootstrapper`.
Dev usage orchestration on Android, iOS, desktop and WebGL; Validator checks configuration, not blocking based on platform. Native decision dialog supports Android/iOS; The dev issues a Decision View Prefab on desktop/WebGL if the error thread needs to ask the player. Editor uses UI Toolkit emulator.

## Table of contents

- [Request](#request)
- [Settings](#installation)
- [Overview](#overview)
- [Quick Guide](#quick-guide)
- [Activate once according to profile](#activate-once-according to profile)
- [Ingredients](#ingredients)
- [Change history](#change-history)
- [License](#license)

## Request

| Depends | Version | How to have | Used for |
|---|---|---|---|
| Unity | 6000.3 | Install Unity Hub | Editor and PlayerLoop |
| Odin Inspector | Licensed SDK | Handset from Asset Store | RiseOn packs all require Odin; Odin missing indicates error Requirements |
| `com.riseon.utils` | 6.1.3 | Self-installed by `package.json`, RiseOn registry | Controls settings, Undo and deferred save |
| `com.unity.ugui` | 2.0.0 | Self-installed by `package.json`, Unity Registry | Loading prefab drawing only |
| `com.annulusgames.lit-motion` | 2.0.2 | Self-installed by `package.json`, OpenUPM | Fade loading and dialog Editor |
| `com.unity.modules.androidjni` | 1.0.0 | Unity's available modules | Android AlertDialog |
| `com.unity.modules.imgui` | 1.0.0 | Unity's available modules | Settings UI |
| `com.unity.modules.uielements` | 1.0.0 | Unity's available modules | UIDocument for dialog Editor and decision prefab |
| `com.unity.addressables` | 2.7.6+ | Optional, Unity Registry | The Addressables step appears automatically via versionDefines |

“Auto-install” means Package Manager automatically gets the version in the dependency from the project registry, even when installing using Git URL. Dev installs licensed Odin before compiling the pack.

## Setting

Dev adds registry to `Packages/manifest.json`:

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.annulusgames", "com.cysharp"] }
  ],
  "dependencies": { "com.riseon.bootstrapper": "4.0.2" }
}
```
<!-- /riseon:self-install -->

Dev installed using registry according to the above configuration. Git address of the package: `https://github.com/riseongamestudio/Bootstrapper.git`, or local `"com.riseon.bootstrapper": "file:D:/Unity/Projects/Bootstrapper"`. The publisher reads [CONTRIBUTING](https://github.com/riseongamestudio/Bootstrapper/blob/v4.0.0/CONTRIBUTING.md).

## Overview

`BootSdk.Snapshot` is a `Version` immutable status image; `BootSdk.Report` includes attempts and times, including unfinished runs. After activation, `await BootSdk.Completed` waits for the blocking steps to have a valid outcome; Background steps continue to be monitored. Dev reads outcome/capability after `await SomeSdk.Boot.WhenReady()`.

The default dependency only opens after `Succeeded`. The step owner can assert a post-condition of `Skipped`, `NotApplicable` or `Degraded`. Unhandled error keeps boot blocked. Retry redo the dependent branch; Retry after entering the game only redo the background branch.

The default Dialog uses Android AlertDialog/iOS UIAlertController according to light/dark platform. Editor emulated using UI Toolkit in Game view, follows Editor skin and updates when skin changes; do not create EventSystem. Devs choose **Decision View Prefab** to inherit `BootDecisionView` (with `UIDocument`) if they want to change the view players see in the real build; Leave it blank and use native. Pack creates/destroys instances for each request/revision, clones PanelSettings and passes original `BootDecisionRequest` + cancellation token via `IBootDecisionWindow.ShowAsync`. The view author returns the action of the request, stops when the token is destroyed, and completes the animation itself before returning the result. Base updates the `boot-light`/`boot-dark` class according to Android/iOS, Windows app theme or Editor skin; The author writes USS for these classes or overrides `ApplyTheme(bool)`. On macOS/Linux/WebGL, the base retains the style owned by the prefab. View author override `ReadTheme()` returns `bool?` to provide own theme: `true` is dark, `false` is light, `null` keeps the style; base Update uses this reader directly. Dev only reads `IsDark` when the view provides the theme; The getter reports an explicit error if the reader returns `null`. Bridge mobile error or Windows registry reading error still reported, no change to light theme.

Dev sets UXML/USS/PanelSettings in root prefab on; root has a `BootDecisionView` and a UIDocument, no Canvas/EventSystem. Pack does not modify the PanelSettings asset. Private view errors still log errors and move to Native; Native error keeps requests, not self-selecting action. Editor stand-in does not have its own prefab picker.

Dev fixes **Decision sorting order** (default **32760**) and **Loading sorting order** (default **10000**) on settings page. PanelSettings determines panel order; native dialog uses OS ordering. According to [Unity](https://docs.unity.com/en-us/engine/6000.3/manual/uitoolkits/uielements/uie-support-for-runtime-ui/uie-render-runtime-ui/uie-runtime-event-system), UITK runs on its own without the EventSystem component; When the game mixes uGUI/UITK, the dev configures modules/actions to match the backend. The game automatically gates raw gameplay input when the modal appears.

## Quick guide

1. Dev opens the Bootstrapper page, click **Create Bootstrapper settings** to create `Assets/RiseOn/Bootstrapper/Resources/RiseOnBootstrapperSettings.asset` in one operation. The tool keeps existing assets intact, does not open the save picker.
2. Devs use **RiseOn Scene** when they need to transition scenes or load → gameplay. `RiseOn.Scene.SceneSdk` owns the entire scene API and the `SceneSdk.Boot.Load` / `.Activate` pair; Bootstrapper only coordinates steps, does not have a scene API or separate Load/Activate pair. Dev places [prefab loading](Runtime/Loading/BootLoading.prefab) in the loading scene if progress UI is needed; `BootLoadingView` only draws, the game replaces art and assigns Image/Text.
3. Dev creates/selects profile and selects block/background, predecessor, weight, text and action for each read-only registration step. Required edge is read-only. Default weight 1 represents plan, no ETA. Loading does not print % when there is an uncertainty period.
4. Dev creates steps using **Assets > Create > RiseOn > Boot Step** to create step scripts with business settings, then deploy real work and declare `CreateDefaults()` to return new configuration; The template turns off by default and keeps the NotImplementedException error until the dev implements it and then turns it on in the profile. Holds a static step object in the SDK; declare dependency with `declaration.Requires(OtherSdk.Boot)` and stage with enum. The author of the gameplay handover step calls additional `declaration.RequiresBlockingSteps()` so that the graph automatically waits for every step that is on and not in the background; dev see Required lines and dependency loop errors on the settings page.
5. The author steps to provide error-safe domain/code/phase, content, and actions. Only declare Retry when the old attempt settles/cleanup or runs safely again. Continue/Skip must verify the post-condition in `RecoverAsync`.

The Bootstrapper page directly adjusts the calendar of the selected profile, with Undo. Apply profile keys records the API with type; Preview renames → Refactor callers and apply keys using CodeRename; Revert last keys and callers recover the most recent Apply if the file has not been modified again. Dev chooses to emulate Normal/Failure/Slow on the computer; theme preview according to skin Editor. Dev configures loading/destination in the Scene owner section, enables scene step pairs in each profile on the Bootstrapper page; Scene checks build list and loading binding.

Dev plays gameplay directly to run service boot; Scene's step pair returns `Skipped(NotStartedFromLoadingScene)` with postcondition. When integrating Ads, the developer places Ads launch between `RiseOn.Scene.SceneSdk.Boot.Load` and `.Activate`; Ads owns privacy/eligibility/claim/show/closed laws.

By default there is no minimum loading, boot-wide timeout or automatic Retry. The 10 second delay flag is the UI response milestone according to [Nielsen](https://www.nngroup.com/articles/response-times-3-important-limits/), not the SDK deadline. Fade .2 seconds is the pack's presentation preset, using unscaled time. The Boot clock stops when the app is in the background/waiting for players. Canceling the waiter does not destroy the session.

## Activate once according to profile

Auto is on by default. Dev assigns first scene → profile at **Scene profiles**; Unassigned scenes use **Unassigned scenes**, default **Default**. Without the settings asset, there is still Default in memory and the default steps of the pack. The default Scene pair is off because the developer must select Loading/Home first.

Profiles are stored in `Assets/RiseOn/Bootstrapper/Resources/RiseOnBootstrapperSettings.asset`. If the asset does not exist, the developer's first editing operation creates a standard asset before writing Undo/deferred save; Just open the page, don't write the file. Each profile has a persistent GUID and unique C# name. Dev clicks **Apply profile keys** to generate `BootProfiles` at `Assets/RiseOn/Bootstrapper/Generated`; Changed name to Preview/Refactor, keeping GUID intact. Delete the profile and scene binding or caller will be blocked. Calendar freezes when activated; Editing assets does not change the running session. The newly installed step uses the default pack if the profile does not have an override.

```csharp
using RiseOn.Bootstrapper;

BootRun run = BootSdk.Start(BootProfiles.Gameplay);
await BootSdk.Completed;
var report = BootSdk.Report;
// Default is available even before generating custom profile keys.
// BootSdk.Start(BootProfileId.Default);
```

Dev turns off **Auto start** when the game selects a profile by code. Synchronous `Start` only fires and returns `BootRun`; The job runs through PlayerLoop. Dev calls from Awake/Start or code on Unity thread after catalog registration, not in constructor/factory step or SubsystemRegistration/AfterAssembliesLoaded callback. Manual in Awake can select profile before Auto callback; When Auto sees it's activated, keep running. Manual after Auto must use the same profile.

`BootSdk.Snapshot`/`Report` returns null before activation, then has Profile and Session; `Completed` before trigger throws InvalidOperationException. `XSdk.Boot.WhenReady()` before activation or when step is disabled also throws InvalidOperationException; Wrong profile causes Completed and readiness fault with configuration error. Step SDK error returns BootResult.Failed so the game can read/recover according to policy. Completed just waits for the blocking step; background continues.

Editor opens multiple scenes and selects the GUID of the active scene at ExitingEditMode; if dev has set `EditorSceneManager.playModeStartScene`, select that scene's GUID. Bootstrapper only reads, does not change this property; Awake changes the active scene without changing the selected profile. Switching/reloading the scene later does not trigger again. Off domain reload still resets run/readiness/PlayerLoop every time you play.

Scene binding holds the GUID. BuildPlayerProcessor converts GUID to index on actual scene list (including custom builds); IProcessSceneWithReport adds mapping only to the first scene's build. Awake sets the mapping before Auto AfterSceneLoad and then destroys the object; Do not edit settings or source scene. Scene move/reorder keeps the correct GUID; Scene binding missing from actual build is explicitly blocked. Bootstrapper does not change the scene list or select the scene at the beginning of the game.

## Ingredient

| Ingredients | For |
|---|---|
| [Steps and results](Runtime/Steps/README.md) | Author steps and readiness |
| [Runner](Runtime/Runner/README.md) | Lifecycle and recovery maintainer |
| [Settings](Editor/README.md) | Dev configuration and inline editor |
| [Loading](Runtime/Loading/README.md) | Dev assigns UI and text |
| [Shared Steps](Runtime/CommonSteps/README.md) | Dev selects shaders/Addressables |
| [Generator](https://github.com/riseongamestudio/Bootstrapper/blob/v4.0.0/Generator~/README.md) | DLL and CI maintainer |
| [Harness](Testing/README.md) | Pack author checks isolation step |

## Change history

Dev reads [CHANGELOG.md](CHANGELOG.md).

Dev leaving the page when adding, deleting or renaming a profile without Apply will be asked **Apply keys and callers** or **Discard key edits**. Apply uses the same page preview/transaction. Discard restores the list of GUIDs/Applied names, keeping the profile's calendar alive; deleted profile returns to the default calendar. Dev removes default/scene binding of new profile before Discard. This does not edit scripts or scene bindings; Schedules and bindings are still saved immediately with Undo.

## License

[MIT](LICENSE.md), RiseOn Game Studio.
