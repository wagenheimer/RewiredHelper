# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.93.2] - 2026-12-31

### Fixed
- builds compile again, the controller hints no longer use an Editor-only field

## [0.93.1] - 2026-12-30

### Fixed
- keep the I2 device texts in IL2CPP and stripped builds

## [0.93.0] - 2026-12-30

### Added
- on-screen Controller Hints Panel as the standard gamepad help

## [0.92.5] - 2026-12-29

### Fixed
- republish 0.92.4: the `v0.92.4` tag points at a commit whose `package.json` still says 0.92.3, so consumers never saw the update

## [0.92.4] - 2026-12-28

### Fixed
- do not ignore PC mouse/keyboard input in Editor when build target is mobile

## [0.92.3] - 2026-12-28

## [0.92.1] - 2026-12-28

### Changed
- docs: mark I2LocalizationIntegration sample README as legacy fallback

## [0.92.0] - 2026-12-28

### Added
- add com.unity.pipeline CLI commands (v0.91.0)

## [0.91.0] - 2026-12-28

### Added
- **Unity CLI (`com.unity.pipeline`) commands** in the optional `Wagenheimer.RewiredHelper.Editor.Cli` assembly (`versionDefines`-gated on `com.unity.pipeline` 1.0.0+): `unity command rewired audit`, `status`, `force-input`, and `check-i2-terms`.

## [0.90.0] - 2026-12-28

### Added
- Built-in automatic I2 Localization specialization assembly (`Wagenheimer.RewiredHelper.I2Integration`), gated by `versionDefines` on `com.wagenheimer.i2localization` (`WAGENHEIMER_I2_LOCALIZATION`). Installs `AutoRewiredSpecializationManager` automatically and refreshes all localized labels via `LocalizationManager.LocalizeAll(true)` whenever `OnInputSpecializationChanged` fires — no manual sample import required.

### Fixed
- Clear `_isUsingTouch` and `lastInputWasTouch` when switching back to `Keyboard` or `Mouse` in `OnLastActiveControllerChangedCallback`.
- Read `CurrentControllerType` instead of `LastActiveController` in `RewiredSpecializationManager` sample so Editor overrides and fallback states resolve consistently.

## [0.89.2] - 2026-12-26

### Fixed
- open the controller help only once a gamepad is used, not just connected

## [0.89.1] - 2026-12-22

### Fixed
- Back and Start no longer close the form while typing on the on-screen keyboard

## [0.89.0] - 2026-12-17

### Added
- drive both gamepad motors in Vibrate

## [0.88.1] - 2026-12-15

### Fixed
- make legacy input migration idempotent and align audit tests

## [0.88.0] - 2026-12-13

### Added
- Editor-only opt-in for the app-background pause

## [0.87.5] - 2026-12-13

### Fixed
- skip the automatic app-background pause in the Editor

## [0.87.4] - 2026-12-13

### Changed
- docs: point Buy Me a Coffee link to profile

## [0.87.3] - 2026-12-12

### Changed
- docs: add Buy Me a Coffee link

## [0.87.2] - 2026-12-11

### Changed
- ci: skip tilde folders such as Samples~ in the .meta check

## [0.87.1] - 2026-12-11

### Fixed
- dialog buttons could fire twice during the close animation

## [0.87.0] - 2026-12-11

### Added
- complete the modal dialog API and adapt dialogs on legacy migration

## [0.86.2] - 2026-12-10

### Fixed
- change cursor visibility only when it differs, avoiding an Android crash

## [0.86.1] - 2026-12-09

### Fixed
- show the controller help only when a joystick is actually connected

## [0.86.0] - 2026-12-07

### Added
- keep the on-screen keyboard docked inside the screen

## [0.85.0] - 2026-12-06

### Added
- audit flags a hidden mouse pointer and project cursor scripts

### Fixed
- keep the gamepad cursor visible above every dialog and let Escape close dialogs by default

## [0.84.0] - 2026-12-01

### Added
- suggest and auto-fix each legacy Input line, ignore a whole file

## [0.83.0] - 2026-12-01

### Added
- review code findings line by line with a compact layout

## [0.82.0] - 2026-12-01

### Added
- scope code checks to the shared Wagenheimer scan scope

## [0.81.0] - 2026-11-30

### Added
- easier-to-verify audit, Set Up Everything preview and persistence check

### Fixed
- legacy component migration no longer touches the destroyed component

## [0.80.0] - 2026-11-29

### Added
- keep legacy CheckScapeButtons() as an obsolete no-op

## [0.79.4] - 2026-11-28

### Changed
- chore: re-slot menu under Tools/Wagenheimer

## [Unreleased]

### Added
- `RewiredInputManager.CheckScapeButtons()` (obsolete, no-op): code migrated from the in-game RewiredHelper that still calls `RewiredHelper.instance.CheckScapeButtons()` compiles; the manager already routes Escape/Return in its own Update, so the call would fire Escape twice

### Changed
- menu: the package's items now sit on a fixed alphabetical slot under **Tools ▸ Wagenheimer** (Package Hub first, Check for Updates last); internal order unchanged

## [0.79.3] - 2026-11-22

### Fixed
- respect DISABLESTEAMWORKS in the Steamworks guards

## [0.79.2] - 2026-11-13

### Changed
- test: target each Rewired module guard in the layout-anomaly tests

## [0.79.1] - 2026-11-13

### Added
- guard against premature missing Input Manager error on deferred init

### Fixed
- resolve obsolete FindObject APIs, UAC0005 and unused field

### Changed
- test: update RewiredInputModulePatch tests for deferred init guard

## [0.79.0] - 2026-11-12

### Added
- add GameCursor, the software cursor that follows the mouse and yields to the gamepad pointer

## [0.78.0] - 2026-11-12

### Added
- add GamepadScroll (right stick and triggers scroll a ScrollRect)

## [0.77.0] - 2026-11-12

### Added
- detect and replace project copies of ReturnEscapeEvent, EscapeButton and InputVisibilityController

## [0.76.2] - 2026-11-12

### Fixed
- guarda o input module da Rewired quando ReInput ainda nao inicializou

## [0.76.1] - 2026-11-02

### Fixed
- show version and live update status in the header

## [0.76.0] - 2026-11-02

### Added
- flag legacy input a gamepad cannot reach

## [0.75.2] - 2026-11-02

### Fixed
- centerOnPointer moved the cursor a whole image away

## [0.75.1] - 2026-11-02

### Fixed
- keep forms on screen when the keyboard is on another canvas

## [0.75.0] - 2026-11-02

### Added
- adicionar migrador automatico e prompt de IA para input legado do MainBase
- declare scripting defines for the Build Pipeline 2.0 registry

## [0.74.5] - 2026-10-30

### Fixed
- keep the OS pointer visible in Play Mode

### Changed
- chore: add issue and pull request templates [skip ci]
- chore: add issue/PR templates and ecosystem footer [skip ci]
- docs: use a version placeholder for the install pin [skip ci]

## [0.74.4] - 2026-10-29

### Changed
- docs: update install pin and version badge to the current release

## [0.74.3] - 2026-10-27

### Fixed
- gamepad leaves touch mode so the virtual cursor and world clicks work

## [0.74.2] - 2026-10-27

### Fixed
- never inject the using into third-party plugins or comment-only matches

## [0.74.1] - 2026-10-27

### Changed
- chore(dialog): add a prompt-free MigrateSilent entry point

## [0.74.0] - 2026-10-27

### Added
- flag the legacy project Dialog.cs and offer the migration

## [0.73.0] - 2026-10-27

### Added
- flag project scripts that read Escape/Return/Submit directly

## [0.72.3] - 2026-10-27

### Fixed
- keep the submit bridge out of UI Toolkit panels

## [0.72.3] - 2026-10-27

### Fixed
- **Submit was clicking whatever sits in the bottom-left corner** (the debug overlays' floating buttons).
  A UI Toolkit runtime panel makes its own GameObject the Event System selection when you click inside
  it. The submit-to-pointer bridge then dispatched `PointerDown`/`PointerClick` to that GameObject with
  the default `PointerEventData.position` of `(0,0)`, which the panel resolved as a click in the
  bottom-left corner — so every `UISubmit`/`Return`/`A` reopened a debug overlay, even with the cursor
  somewhere else. The bridge now ignores UI Toolkit panel raycasters (the panel resolves its own hit
  target) and uses the real pointer position instead of `(0,0)`.

## [0.72.2] - 2026-10-27

### Fixed
- add the missing meta for the cursor scanner script

## [0.72.1] - 2026-10-27

### Fixed
- allow intentional cursor fallbacks with an ignore marker

## [0.72.0] - 2026-10-27

## [0.71.8] - 2026-10-27

### Added
- **`UseProjectCustomCursor` + `RefreshCursor()`** on `RewiredInputManager`. Games that draw their own
  desktop cursor (a UI hand, for example) can hand the preference to the helper instead of toggling
  `Cursor.visible` themselves. On PC the OS pointer then stays hidden while the project cursor is on;
  gamepads keep using the helper's `GameCursor`. `IsUsingJoystickCursor` is exposed so the project
  cursor can hide itself while a gamepad is the active device.
- Audit item **"Project code changes the OS cursor directly"**: scans every script under `Assets/` for
  `Cursor.visible =` / `Cursor.SetCursor(` and explains the two-cursor side effect, with the code
  shape to use instead.

## [0.71.7] - 2026-10-27

## [0.71.6] - 2026-10-27

### Fixed
- **UI clicks did not follow the on-screen cursor.** `RewiredStandaloneInputModule` was left with an
  empty `PlayerMice` list, so `RewiredPointerInputModule` fell back to `Input.mousePosition`: the
  cursor moved with the stick, but hover/clicks happened wherever the hardware pointer was. The setup
  wizard (and the "Fix Wiring" action) now register the scene's Player Mouse with the input module,
  and the audit reports it with a one-click fix.

## [0.71.5] - 2026-10-27

## [0.71.4] - 2026-10-27

### Fixed
- **Game cursor landed in the wrong place on scaled canvases.** `GameCursorPositioner` resolved its
  Canvas with `GetComponentInParent<Canvas>()`, which returns the cursor's **own** nested sorting
  Canvas. The screen point was therefore converted into a 32×32 rect and then applied as a local
  position on the real canvas, so with `Scale With Screen Size` (almost every project) the cursor
  drifted away from the pointer. It now walks up from the parent, converts through the cursor's
  parent RectTransform (which is what `localPosition` expects), centres the image on the pointer
  whatever its pivot, and clamps it to the canvas.
- `RewiredInputManager.UpdateCursorPosition` uses the positioner conversion and the root Canvas
  instead of the nested one, so `RewiredMousePosition` is correct too.
- New cursors created by the setup wizard use a centred pivot (hot spot in the middle of the image).

## [0.71.3] - 2026-10-12

### Fixed
- stay in touch mode on phones; ignore car-kit media keys and touch-as-mouse

## [0.71.2] - 2026-10-09

### Fixed
- never show the on-screen keyboard where it is not allowed, and always be able to hide it

## [0.71.1] - 2026-10-09

### Fixed
- do not reference the Editor-only DebugForceControllerType from runtime code

## [0.71.0] - 2026-10-09

### Added
- every finding explains itself - Details (what it is + code with Copy), Ping button, and a Done-so-far history

## [0.70.0] - 2026-10-09

### Added
- easy adoption - Set Up Everything, zero-setup form lifting, keyboard hides when its form closes

## [0.69.3] - 2026-10-09

### Fixed
- take the gamepad selection back to the keys when game code re-selects the input field

## [0.69.2] - 2026-10-09

### Fixed
- rounded corners independent of the Canvas Reference Pixels Per Unit

## [0.69.1] - 2026-10-09

### Fixed
- select the first key a couple of frames after opening, so the input field cannot steal the selection back

## [0.69.0] - 2026-10-09

### Added
- hide the joystick cursor and pause PlayerMouse while the on-screen keyboard is open

## [0.68.3] - 2026-10-09

### Fixed
- single-press CAPS (double-tap locks), baked rounded sprite asset, click/key event tracing log

## [0.68.2] - 2026-10-09

### Fixed
- write the action category map as bytes when creating the Rewired UI actions

## [0.68.1] - 2026-10-09

### Fixed
- stop double activation of keys, flag and upgrade outdated generated keyboards

## [0.68.0] - 2026-10-09

### Added
- redesigned keyboard (rounded keys, colours), working CAPS/Shift, reopen with A, no stray text selection

## [0.67.1] - 2026-10-08

### Fixed
- always allow the on-screen keyboard in the Unity Editor so it can be tested with a gamepad

## [0.67.0] - 2026-10-08

### Added
- on-screen keyboard only on Steam Deck by default; add RewiredKeyboardAvoider to keep forms above the soft keyboard

## [0.66.1] - 2026-10-08

### Fixed
- keep Rewired's Event System active when a UI Toolkit overlay auto-creates a default one

## [0.66.0] - 2026-10-08

### Added
- one-click creation of the Rewired UI actions (navigation, submit, cancel) with gamepad and keyboard maps

## [0.65.1] - 2026-10-08

### Fixed
- stop spamming Rewired warnings for missing UISubmit/Submit; audit the Event System's UI actions

## [0.65.0] - 2026-10-08

### Added
- cache the audit between Dashboard tabs and add a per-category AI prompt button

## [0.64.0] - 2026-10-08

### Added
- QWERTY layout with real key widths, gamepad navigation that keeps the keyboard open, themed keys

## [0.63.2] - 2026-10-08

### Fixed
- dashboard content uses the full window width

## [0.63.1] - 2026-10-08

### Fixed
- add missing .meta for RewiredPauseOverridePanel

## [0.63.0] - 2026-10-08

### Added
- off-screen-safe dashboard, grouped menu, shared On-Screen Keyboard and pause panels

## [0.62.7] - 2026-10-08

### Fixed
- dashboard error message literal did not compile in 0.62.5/0.62.6

## [0.62.6] - 2026-10-08

## [0.62.5] - 2026-10-08

### Fixed
- fix(editor): the Dashboard window never applied the `.rh-root` class, so it had no background, text colour or padding. It now does, and header, tabs and content sit in a centered column capped at 960 px.
- fix(editor): a tab (or the header) that throws while building no longer leaves the window empty/invisible; the error is shown in the window and logged.
- fix(editor): tab buttons use `ApplyIconText` so the leading emoji no longer overlaps the label on Windows.
- fix(editor): the selected Dashboard tab survives script recompiles.

## [0.62.4] - 2026-10-06

### Changed
- docs: document the UI Toolkit leading-icon convention

## [0.62.3] - 2026-10-06

### Fixed
- register on-screen keyboards automatically and expose OSK in the inspector

## [0.62.2] - 2026-10-03

### Fixed
- Steam/Steam Deck code is now excluded from Android and iOS builds (Steamworks.NET ships no mobile assembly), preventing CS0246 "The type or namespace name 'Steamworks' could not be found" on those targets.

## [0.62.1] - 2026-09-29

### Fixed
- CS0103 TextAnchor missing 'using UnityEngine' in RewiredHelperMobileView

## [0.62.0] - 2026-09-29

### Added
- Editor-only gamepad simulation, wire on-screen keyboard OK to Dialog

## [0.61.1] - 2026-09-28

### Fixed
- Steam Deck detection via a direct API call, gated on a verified minimum version

## [0.61.0] - 2026-09-28

### Added
- on-screen keyboard for gamepad/Steam Deck text input, shown automatically

## [0.60.0] - 2026-09-28

### Added
- detect and migrate the legacy RewiredHelper component; fix its Inspector

## [0.59.1] - 2026-09-27

### Fixed
- surface CreateInspectorGUI exceptions instead of silently falling back

## [0.59.0] - 2026-09-27

### Added
- fail the setup audit when there is no pause screen; scanner warns on desktop builds
- reframe Mobile & Pause as an Automatic tab with manual controls under Advanced

## [0.58.4] - 2026-09-27

### Added
- UI Toolkit inspector, Android TV detection, automatic-only pause UI and expanded tests
- automatic per-platform pause policy, build preprocessor and Steam auto-detection

### Fixed
- review findings - safe Steam probe, editor undo/staleness, prefab context and override detection

## [0.58.3] - 2026-09-27

### Added
- UI Toolkit dashboard, setup audit with one-click fixes and pause policy tooling
- mobile-safe pause policy with PauseController, IPauseGate and system-UI scopes

### Changed
- docs: pause behavior and mobile best practices, dashboard, review checklist

## [0.58.2] - 2026-09-21

### Changed
- chore(deps): bump PackageHub bootstrap to v1.0.5

## [0.58.1] - 2026-09-21

### Changed
- chore: remove stray bash stackdump file from the package

## [0.58.0] - 2026-09-21

### Added
- legacy dialog compatibility layer, migration helper and controller alias

## [0.57.1] - 2026-09-19

### Changed
- ci: skip past existing tags in bump-version workflow

## [0.57.0] - 2026-09-19

## [0.56.0] - 2026-09-19

### Added
- Auto-installs `com.wagenheimer.packagehub` via git if missing, using a zero-dependency Editor bootstrap assembly (`PackageHubBootstrap`). Installing this package now pulls in PackageHub automatically, with no manual manifest edits or scoped registry required.

### Changed
- Reverted the `com.wagenheimer.packagehub` OpenUPM registry dependency added in 0.55.2: it required every consumer to configure a scoped registry manually, which defeats the "install one package, get everything" goal. The git-based auto-bootstrap replaces it.

## [0.55.2] - 2026-09-19

### Changed
- Re-added `com.wagenheimer.packagehub` as a proper semver dependency (`1.0.4`) now that it is published on the [OpenUPM registry](https://openupm.com/packages/com.wagenheimer.packagehub/). Consumers need the `com.wagenheimer` scope added to their `scopedRegistries`.

## [0.55.1] - 2026-09-18

### Fixed
- Removed `com.wagenheimer.packagehub` from `dependencies` in package.json: UPM does not support a git URL as a dependency version, which made this package fail to resolve/update in any consuming project. PackageHub must still be added directly to the consumer's manifest.json.

## [0.55.0] - 2026-09-18

## [0.54.1] - 2026-09-18

### Changed
- Standardized menu item priorities under `Tools > Wagenheimer > Rewired Helper` (base priority 140) for cohesive editor grouping and ordering.
- Updated `com.wagenheimer.packagehub` dependency to `v1.0.4`.

## [0.54.0] - 2026-09-18

## [0.53.3] - 2026-09-18

### Changed
- **Centralized Update Management**: Replaced standalone update checker with dependency on `com.wagenheimer.packagehub` (`UnityPackageHub`). Updates, changelogs, and package management are now handled centrally through the unified Wagenheimer Package Hub.

## [0.53.2] - 2026-09-06

### Fixed
- make Instance setter protected for RewiredHelper

## [0.53.1] - 2026-09-06

### Fixed
- restore original GUID for RewiredHelper.cs, add lazy Player getter and safe singleton handling (v0.53.0)

## [0.53.0] - 2026-09-06

### Added
- add SetGlobalConfiguration to configure hooks statically

## [0.52.1] - 2026-09-06

## [0.52.0] - 2026-09-06

### Added
- add backwards-compatibility EscapePressed/OkPressed and global alias for ReturnEscapeEvent

## [0.51.1] - 2026-09-06

## [0.51.0] - 2026-09-06

### Added
- RewiredHelper: added backward-compatibility wrapper class in the global namespace inheriting from RewiredInputManager, exposing instance, nyButton, CanShowCustomCursor, and RewiredMousePosition so existing games upgrading from the legacy submodule can transition to UPM package with zero code changes.

## [0.50.1] - 2026-08-22

### Fixed
- resolve collection modified exception and fix elements not reappearing when switching back from Joystick to Mouse (feat: add RewiredHelper backward compatibility wrapper and bump v0.51.0)
## [0.50.0] - 2026-08-22

### Fixed
- `InputVisibilityController`: fixed elements not reappearing when switching back from Joystick to Mouse by keeping controllers registered in `Awake`/`OnDestroy` instead of unregistering on `OnDisable` (which happened when `SetActive(false)` was called).
- `RewiredInputManager`: resolved `InvalidOperationException: Collection was modified` during `UpdateUIForInputType()` by iterating on a snapshot copy of registered controllers and cleanly pruning destroyed references.

## [0.49.0] - 2026-08-22

### Fixed
- `RewiredInputManager`: fixed active controller type switching between Keyboard and Joystick not triggering UI updates immediately during open windows. Added `Keyboard` handling to `HandleControllerType` and ensured `_lastKnownControllerType` and `UpdateUIForInputType()` execute instantly when controller input changes.

## [0.48.0] - 2026-08-22

### Fixed
- `AutoBridgeSubmitToPointerDown`: expanded event dispatching to handle Toggle/Checkbox hierarchies (supporting `UISubmit`, `Submit`, Return, Enter, and JoystickButton0), triggering `PointerDown`, `PointerUp`, and `PointerClick` on both parent selectable and any child game objects (such as EventSounds components on Checkmark/Label children).

## [0.47.0] - 2026-08-22

### Fixed
- `InputVisibilityController`: added `OnEnable`/`OnDisable` lifecycle registration so dynamic panels and popups immediately evaluate visibility when opened, rather than waiting for first input event or failing if activated after start.
- `RewiredInputManager`: fixed hybrid input polling switching back from Joystick to PC on `Input.anyKeyDown` (which was erroneously triggered by gamepad buttons and UI navigation events when opening/closing panels). Now only switches back on physical mouse motion (`Mouse X`/`Mouse Y`) or mouse button clicks.

## [0.46.0] - 2026-08-22

### Added
- `AutoBridgeSubmitToPointerDown` feature on `RewiredInputManager` (enabled by default): automatically dispatches `IPointerDownHandler` and `IPointerUpHandler` to the currently selected UI element when confirming via gamepad (Button A / `UISubmit`) or keyboard Return, fixing third-party audio listeners (e.g. MasterAudio `EventSounds` configured with PointerDown) globally without modifying their source code or prefabs.

## [0.45.0] - 2026-08-22

### Added
- `InputVisibilityController`: full support for controller/mouse/joystick/touch visibility modes (`ShowOnMouseOrKeyboardHideOnJoystickOrTouch`, `ShowOnJoystickOnly`, `HideOnJoystickOnly`, `ShowOnMouseOnly`, `HideOnMouseOnly`, etc.).
- `InputVisibilityController`: added `TargetAction` property allowing not just GameObject activation/deactivation, but also toggling `Selectable.interactable` (keeping buttons/toggles visible but disabled) or controlling `CanvasGroup` alpha and raycasts.
- `InputVisibilityControllerEditor`: rich custom Inspector with color-coded cards, live active input status, and interactive explanations for each visibility mode.
- Documented Custom Cursor integration and Options UI binding in README and Setup Checker.
- Auto-sized fix buttons with full hover tooltips + I2 Terms check now lists each required term individually.

## [0.44.0] - 2026-08-22

### Added
- RewiredInputManager inspector now detects missing Android Remote glyph set and offers one-click setup

## [0.43.2] - 2026-08-22

### Fixed
- restore missing closing braces in RewiredInputManager.Start

## [0.43.1] - 2026-08-22

### Fixed
- hide joystick GameCursor on desktop startup until real joystick input is detected

## [0.43.0] - 2026-08-22

### Added
- expose ControllerHelpBlockedScenes in the custom RewiredInputManager inspector (Controller Help section)

## [0.42.1] - 2026-08-22

### Fixed
- I2 term setup no longer scans scenes/prefabs guessing terms - only the curated package baseline is ensured

## [0.42.0] - 2026-08-22

### Added
- ControllerHelpRowBuilder is now editor-only - rows are generated/personalized in edit mode, no runtime rebuilds or title rewriting

## [0.41.0] - 2026-08-22

### Added
- ControllerHelpBlockedScenes list and always wait while UI is blocked before showing controller help

## [0.40.2] - 2026-08-22

### Fixed
- scope ControllerHelpRowBuilder.UpdateTitle strictly to its own Dialog hierarchy to stop overwriting unrelated I2 Localize terms

## [0.40.1] - 2026-08-22

### Fixed
- rewrite UIBlockerOverlay with proper namespace/class structure

## [0.40.0] - 2026-08-22

### Added
- add UIBlockerOverlay (fullscreen transparent raycast blocker) and document it

## [0.39.0] - 2026-08-22

### Added
- remove AndroidRemote Custom Controller from player on non-mobile platforms so its bindings never pollute glyph lookups

## [0.38.0] - 2026-08-22

### Added
- guard Dialog against duplicate Show while visible/animating and Hide during show animation

## [0.37.2] - 2026-08-22

### Fixed
- add missing docs folder meta

## [0.37.1] - 2026-08-22

### Fixed
- add missing meta files for docs folder

## [0.37.0] - 2026-08-22

### Added
- inspector HelpBox docs on EscapeButton and ReturnEscapeEvent

## [0.36.1] - 2026-08-22

### Changed
- docs: document ReturnEscapeEvent Priority system and full resolution order

## [0.36.0] - 2026-08-22

### Added
- add Priority to ReturnEscapeEvent - only the highest-priority active instance is triggered

## [0.35.4] - 2026-08-22

### Changed
- docs: add input system migration plan

## [0.35.3] - 2026-08-21

### Fixed
- qualify UnityEditor.Editor.CreateEditor to avoid namespace ambiguity

## [0.35.2] - 2026-08-21

### Fixed
- MenuItem attribute requires a constant string

## [0.35.1] - 2026-08-21

### Fixed
- add missing meta file for AndroidRemoteGlyphSetup

## [0.35.0] - 2026-08-21

### Added
- prioritize keyboard/mouse glyphs over Custom Controllers; add Android Remote glyph auto-setup tool

## [0.33.1] - 2026-08-20

## [0.32.3] - 2026-08-19

### Fixed
- guard I2 Localize.OnLocalize reflection call against NullReferenceException

## [0.32.2] - 2026-08-19

### Fixed
- nicify action row labels when Rewired has no descriptiveName set

## [0.32.1] - 2026-08-19

### Fixed
- write English translations when adding I2 terms, and scan for terms dynamically

## [0.32.0] - 2026-08-19

### Added
- verify and auto-add required I2 Localization terms

## [0.31.3] - 2026-08-19

### Fixed
- verify RewiredStandaloneInputModule specifically in Event System checks

## [0.31.2] - 2026-08-19

### Fixed
- resolve Player Mouse action ids from scene data instead of ReInput.mapping

## [0.31.1] - 2026-08-19

### Fixed
- resolve Player Mouse's MouseX/MouseY action ids from the scene InputManager's serialized data instead of `ReInput.mapping`, which is never initialized in the editor and always failed with "Rewired is not initialized" â€” the generated Movement elements were being added unbound (`_actionId = -1`)

## [0.31.0] - 2026-08-19

### Added
- make Steamworks.NET optional via versionDefines

## [0.30.3] - 2026-07-17

### Fixed
- re-assert Mouse-named row tags every LateUpdate to beat Rewired's own refresh

## [0.30.2] - 2026-07-17

### Fixed
- use isRewiredElementAllowedHandler instead of a fake controllerType attribute

## [0.30.1] - 2026-07-17

### Fixed
- render Mouse-forced rows as a static label instead of a live Rewired tag

## [0.30.0] - 2026-07-17

### Added
- implement dynamic title in ControllerHelpRowBuilder switching between Gamepad and Keyboard & Mouse based on input type and localization

## [0.29.6] - 2026-07-17

### Changed
- diag: log row-by-row before/after tags in UpdateExistingRows

## [0.29.5] - 2026-07-17

### Fixed
- run the tag refresh from OnEnable instead of Awake

## [0.29.4] - 2026-07-17

### Fixed
- update the glyph helper's own text field, not just TextMeshProUGUI.text

## [0.29.3] - 2026-07-17

### Fixed
- enable Player0's default keyboard map so BackButton actually resolves to Escape

## [0.29.2] - 2026-07-16

### Fixed
- pass Keyboard Controller object to GetMaps instead of ControllerType enum (CS1503)

## [0.29.1] - 2026-07-16

### Fixed
- correct BackButton always showing joystick glyph on PC â€” default to Keyboard, restore mouse polling fallback, delay 1 frame on popup open, and verify keyboard binding before forcing controllerType

## [0.29.0] - 2026-07-16

### Added
- support design-time custom layouts by updating existing tags in children instead of rebuilding when rebuildOnAwake is false

## [0.28.0] - 2026-07-16

### Added
- listen to input specialization change event and dynamically update row tags to correct controllerType

## [0.27.2] - 2026-07-16

### Fixed
- adjust OnLastActiveControllerChangedCallback signature to match ActiveControllerChangedDelegate

## [0.27.1] - 2026-07-16

### Fixed
- merge duplicate OnDestroy definitions in RewiredInputManager

## [0.27.0] - 2026-07-16

### Added
- migrate to native Rewired active controller delegate to support Switch and builds cleanly

## [0.26.5] - 2026-07-16

### Fixed
- default to PC input on boot, and use native Unity mouse axes to fix active controller detection

## [0.26.4] - 2026-07-16

### Changed
- debug: add debug logs to track active controller switches

## [0.26.3] - 2026-07-16

### Fixed
- resolve CS1061 compilation errors for Controller axis and keyboard properties

## [0.26.2] - 2026-07-16

### Fixed
- make mouse/joystick detection sticky to prevent flickering, and force controllerType=Mouse for mouse actions

## [0.26.1] - 2026-07-16

### Fixed
- set active controller to Keyboard on mouse activity to unify PC glyphs, and prevent duplicate text set in row builder

## [0.26.0] - 2026-07-16

### Added
- add I2 detection, partial class validation, and auto-import to RewiredInputManagerEditor

## [0.25.0] - 2026-07-16

### Added
- detect I2 Localization and add automatic integration import button to Setup Checker window

## [0.24.2] - 2026-07-16

### Fixed
- switch to Mouse controller on mouse input, and map Keyboard to PC specialization

## [0.24.1] - 2026-07-16

### Changed
- revert: remove gamepad forcing logic to let Rewired resolve active controller type dynamically

## [0.24.0] - 2026-07-16

### Added
- add exclusion list for gamepadOnly glyph tags and expand icon width

## [0.23.0] - 2026-07-16

### Added
- add gamepadOnly option to prevent keyboard keys, and fix escape/ok modal button click invocation

## [0.22.2] - 2026-07-16

### Fixed
- remove duplicate MenuItem attribute for Setup Checker

## [0.22.1] - 2026-07-16

### Fixed
- dynamically load Player when ready and guard Player references to ensure BackButton works correctly

## [0.22.0] - 2026-07-16

### Added
- enforce high-sorting Canvas on GameCursor so it always stays on top of all UI

## [0.21.0] - 2026-07-16

### Added
- group X and Y suffix actions, increase icon font sizes, and layout in 2 columns

## [0.20.2] - 2026-07-16

### Fixed
- read actions from _userData.actions serialized property in design-time

## [0.20.1] - 2026-07-16

### Fixed
- check ReInput.isReady before accessing mapping in design-time

## [0.20.0] - 2026-07-16

### Added
- add design-time row building support for ControllerHelpRowBuilder

## [0.19.1] - 2026-07-16

### Fixed
- switch ControllerHelpForm viewport to RectMask2D and auto-wire Glyph Provider

## [0.19.0] - 2026-07-16

### Added
- build ControllerHelpForm rows at runtime from the live action map

## [0.18.17] - 2026-07-16

### Fixed
- stop ControllerHelpForm's transparent Mask from clipping out all rows

## [0.18.16] - 2026-07-16

### Fixed
- stop fallback controller-help rows from binding nonexistent actions

## [0.18.15] - 2026-07-16

### Fixed
- set text property of UnityUITextMeshProGlyphHelper during generation

## [0.18.13] - 2026-07-16

### Fixed
- stop controller help form rows collapsing to zero height

## [0.18.12] - 2026-07-16

### Fixed
- add missing .meta file for GameCursorPositioner.cs

## [0.18.11] - 2026-07-16

### Fixed
- convert PlayerMouse screen position through the Canvas instead of anchoredPosition

## [0.18.10] - 2026-07-16

### Changed
- editor: rewrite Wire Events to use SerializedObject instead of UnityEventTools to bypass Rewired's internal event subclass type constraints

## [0.18.9] - 2026-07-16

### Changed
- editor: fix CS1503 by calling UnityEventTools.AddPersistentListener via reflection to avoid compile-time type constraint on UnityEventBase

## [0.18.8] - 2026-07-16

### Changed
- editor: fix duplicate listener additions on Wire Events and use generic UnityEventBase with Delegate.CreateDelegate for GameObject.SetActive

## [0.18.7] - 2026-07-16

### Changed
- editor: refactor Player Mouse event auto-wiring to use official UnityEventTools API and reflection, resolving missing methods

## [0.18.6] - 2026-07-16

### Changed
- editor: improve IsEventWired validation to verify non-null target and non-empty method name

## [0.18.5] - 2026-07-16

### Changed
- editor: fix serialized property names for Player Mouse events by using leading underscores

## [0.18.4] - 2026-07-16

### Changed
- editor: add diagnostics check and one-click quick-fix to wire Player Mouse events to Game Cursor
- editor: regroup configuration vs runtime status and hide generator button when already wired
- docs: update README with setup checker, code-free options and custom inspectors
- chore: translate UI, docs and comments to English

## [0.18.3] - 2026-07-15

### Changed
- editor: regroup configuration vs runtime status and hide generator button when already wired

## [0.18.2] - 2026-07-15

### Changed
- docs: update README with setup checker, code-free options and custom inspectors

## [0.18.1] - 2026-07-15

### Changed
- chore: translate UI, docs and comments to English

## [0.18.0] - 2026-07-15

### Added
- diagnose and auto-configure Rewired's Player Mouse for joystick cursor movement

## [0.17.4] - 2026-07-15

### Fixed
- stop blank Controller Help descriptions when action has no Descriptive Name

## [0.17.3] - 2026-07-15

### Fixed
- make standalone cursor path testable in Editor regardless of active Build Target

## [0.17.2] - 2026-07-15

### Fixed
- expose CustomCursorEnabled/CursorTexture in Inspector, render rich text in status boxes

## [0.17.1] - 2026-07-13

### Fixed
- keep overlay hidden during Move/Scale show animation, fade in fast after

## [0.17.0] - 2026-07-13

### Added
- add custom inspector for Dialog with grouped, color-coded sections

## [0.16.1] - 2026-07-13

### Changed
- refactor: rename ModalDialog component to Dialog

## [0.16.0] - 2026-07-13

### Changed
- rename `ModalDialog` component to `Dialog`, matching the original Storm Tale 2 naming

## [0.15.0] - 2026-07-13

### Added
- add Dialogs legacy alias for ModalDialogStack

## [0.14.0] - 2026-07-10

### Added
- make GameCursor a required check in diagnostics and add automatic generation and linking shortcut

## [0.13.0] - 2026-07-10

### Added
- add AutoConfigureOnStart and UseDefaultModalStack properties to RewiredInputManager for code-free setup

## [0.12.1] - 2026-07-10

### Fixed
- restore missing script reference for RewiredCustomController_AndroidRemote on PlayerMouse child in Event System prefab

## [0.12.0] - 2026-07-10

### Added
- copy and enhance RewiredCustomController_AndroidRemote component to package

## [0.11.0] - 2026-07-10

### Added
- add automatic GUI generation buttons with auto-wiring for Pause Screen and Controller Help Form directly in Inspector

## [0.10.1] - 2026-07-10

### Changed
- design: custom inspector property grouping with detailed tooltips and premium headers

## [0.10.0] - 2026-07-10

### Added
- translate custom inspector in RewiredInputManagerEditor to English and improve layout with premium card designs

## [0.9.1] - 2026-07-10

### Changed
- docs: translate RewiredHelperSetupWindow UI to English and add detailed help for Modal Dialog System in README and Setup Window

## [0.9.0] - 2026-07-10

### Added
- add public Show/Hide methods in ModalDialog, expand to 5 transition effects, slide directions, and anchored RectTransform animations

## [0.8.0] - 2026-07-10

### Added
- attach ModalDialog component to generated ControllerHelpForm and structure it as full-screen overlay backdrop

## [0.7.1] - 2026-07-10

### Changed
- design: enhance ControllerHelpForm aesthetics with premium dark panel, accent bars, and grid alignment

## [0.7.0] - 2026-07-10

### Added
- rewrite CreateControllerHelpForm to generate structured scrollable rows for each mapped action

## [0.6.2] - 2026-07-10

### Fixed
- add missing GlyphHelperTypeName field in RewiredHelperSetupWindow

## [0.6.1] - 2026-07-10

### Fixed
- add missing using namespace Wagenheimer.RewiredHelper in EditorWindow

## [0.6.0] - 2026-07-10

### Added
- add dedicated Setup Checker & Help EditorWindow matching CloudSaveAudit design style

## [0.5.8] - 2026-07-10

### Fixed
- add missing meta files for new script and prefabs folder

## [0.5.7] - 2026-07-10

### Changed
- refactor: resolve compile error in editor using string-based Unity API instead of reflection

## [0.5.6] - 2026-07-09

### Fixed
- resolve compilation errors by loading Rewired.InputManager dynamically via reflection

## [0.5.5] - 2026-07-09

### Changed
- refactor: improve setup, fix modal stack bug, add diagnostics and integrated help GUI

## [0.5.4] - 2026-07-09

### Fixed
- disambiguate Object.FindObjectOfType calls with UnityEngine prefix

## [0.5.3] - 2026-07-09

### Fixed
- add missing .meta for DefaultSetupGenerator.cs

## [0.5.2] - 2026-07-09

### Changed
- docs: point to Rewired's Window > Rewired > Extras > Glyphs > Install menu

## [0.5.1] - 2026-07-09

### Changed
- refactor: use Rewired's official glyph addon instead of a hand-rolled reader

## [0.5.0] - 2026-07-09

### Added
- add ControllerHelpPanel + scene generator for a standard input-manager/UI setup

### Fixed
- declare samples in package.json so Package Manager shows the Samples tab

## [0.4.0] - 2026-07-09

### Added
- show dialog on manual check (up to date / errors), redesign update popup

## [0.3.5] - 2026-07-09

### Fixed
- remove dead CursorUIPointer field referencing Rewired's Demos namespace

## [0.3.4] - 2026-07-09

### Fixed
- log update-check failures instead of returning silently

## [0.3.3] - 2026-07-09

### Fixed
- restore package asmdef â€” Rewired core ships as precompiled DLLs, not loose scripts

## [0.3.2] - 2026-07-09

### Fixed
- remove package asmdef â€” breaks compilation against loose-script Rewired installs

## [0.3.1] - 2026-07-09

### Fixed

- Removed the package's own `Runtime`/`Editor` assembly definitions. Most Rewired installs ship
  the core `Rewired` namespace (`Player`, `Controller`, `ControllerType`, `ReInput`, etc.) as loose
  scripts with no `.asmdef` of their own, compiling into the default `Assembly-CSharp`. A package
  with its own separate asmdef can never reference types that only exist in `Assembly-CSharp` â€”
  so `RewiredInputManager.cs` failed to compile with `CS0246` errors for every Rewired type,
  regardless of whether Rewired was actually installed. The package now compiles as loose scripts
  too, alongside Rewired, exactly like the `Samples~/I2LocalizationIntegration` files already did
  and the `ModalDialog`/DOTween override pattern already assumed for optional dependencies â€”
  except here it applies to the package's core, unconditional dependency on Rewired itself.

## [0.3.0] - 2026-07-09

### Added
- add generic modal dialog stack, [MovedFrom] compatibility for renamed types
- restructure as a UPM package, decouple from game-specific singletons

### Changed
- Optimize controller change event: replace LocalizeAll with ForceUpdateSpecialization and reduce redundancy
- Use platform switch in IsConsolePlatform
- Refactor: Replace ReturnEscapeEvent script and fix RewiredHelper
- Improve controller handling for consoles and input detection
- Refactor input handling in RewiredHelper.cs
- Add mouse/touch movement tracking functionality
- Update RewiredHelper.cs
- Enhance null safety for input properties
- Enhance input handling in RewiredHelper.cs
- Update RewiredHelper.cs
- Improve input handling and add specialization detection
- Update RewiredHelper.cs
- Refactor RewiredHelper methods and add overlay handling
- Update RewiredHelper.cs
- Adiciona suporte para visibilidade e localizaÃ§Ã£o de UI
- Verifica se o GO estÃ¡ ativo
- Ajustes DetecÃ§Ã£o do Steam Overlay
- Atualizado GitIgnore
- Add escape and return button handling in Unity project
- Update RewiredHelper.cs
- Primeira VersÃ£o
- Initial commit

## [0.2.0] - 2026-07-08

### Added

- `ModalDialog`/`ModalDialogStack` (`Wagenheimer.RewiredHelper.UI`): a generic modal dialog
  stack â€” overlay, fade/move show-hide animation, Escape/OK button wiring, sprite/TMP fade-out â€”
  generalized from a game's local `Dialogs`/`Dialog` classes. Zero third-party dependency by
  default (built-in coroutine tween); subclass `ModalDialog` and override
  `PlayFadeIn`/`PlayFadeOut`/`PlayMoveIn`/`PlayMoveOut` to swap in DOTween or another tweener
  from your own project (a package assembly cannot reference a loose-script DOTween install
  directly, since those compile into the default Assembly-CSharp).
- `DefaultModalStackProvider`: ready-to-use `IModalStackProvider` backed by `ModalDialogStack`,
  for `RewiredInputManager.Configure(modalStack: new DefaultModalStackProvider())`.
- `[MovedFrom]` attributes on `RewiredInputManager`, `EscapeButton`, `ReturnEscapeEvent`, and
  `InputVisibilityController` so existing scene/prefab references to the pre-0.1.0 flat-script
  versions of these components resolve to the package types automatically.

## [0.1.0] - 2026-07-08

### Added

- Initial UPM package release, ported from the original loose-script `RewiredHelper` repo.
- `RewiredInputManager`: input-type detection (mouse / touch / controller), cursor visibility,
  Escape/Return routing, controller connect/disconnect handling.
- `EscapeButton`, `ReturnEscapeEvent`, `InputVisibilityController` â€” generic UI helper components,
  ported without any third-party inspector dependency.
- Optional integration interfaces: `IUiBlocker`, `IModalStackProvider`, `IControllerHelpGate` â€”
  replace the previous hard dependency on game-specific singletons.
- Editor auto-update checker (`Tools/Wagenheimer/Rewired Helper/Check for Updates...`).
- `Samples~/DefaultSetup` â€” minimal bootstrap example.
- `Samples~/I2LocalizationIntegration` â€” optional I2 Localization + Rewired Glyphs integration,
  only needed by consumers who already use I2 Loc.


