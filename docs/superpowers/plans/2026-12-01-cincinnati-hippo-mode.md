# Cincinnati Hippo Mode Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A separate Unity scene where webcam performers drive a rigged hippo out of the fictional
Queen City Zoo, through a few Cincinnati-flavoured city blocks, to the riverfront.

**Architecture:** A menu item builds `CincinnatiHippo.unity` from the team scene (keeping its tuned
controller, gesture mapping and chase camera), swaps the elephant for the hippo and the savannah
for a `CincinnatiCourse` component that builds the zoo and city in code at Play. `HippoGoal`
(a `LandmarkAction`) drives goal reactions and reuses `ActionCamera`. `HippoEscapeGame` draws the
title card, checklist and finish screen. `HippoBehaviour` adds yawns and procedural flicks.

**Tech Stack:** Unity 6000.6.10f1, URP, C#, Playables, Unity Test Framework 1.4.6 (EditMode + PlayMode, run in batch mode).

**Spec:** `docs/superpowers/specs/2026-12-01-cincinnati-hippo-mode-design.md`

## Global Constraints

- New code in `Assets/StudentWork/` (scripts under `Scripts/CincinnatiHippo/`, editor under `Editor/`, tests under `Editor/Tests/` and `Tests/PlayMode/`).
- `Assets/DigiPhant/` changes must be backwards-compatible; keep `.meta` GUIDs. Elephant behaviour unchanged.
- Hippo model lives in `Assets/StudentWork/CincinnatiHippo/Model/`, git-ignored (incl. its `.meta`s).
- Fictional names only: "Queen City Zoo". Nothing from *Madagascar*, no real brands.
- Title copy: "Cincinnati Hippo" / "Escape from the Queen City Zoo". Goals, in order: "Break out of the zoo", "Splash in the fountain", "Visit the chili parlor", "Reach the river". Finish: "The hippo is free! Time: m:ss".
- MediaPipe drives only walk/run/backward/steer (team-scene mapping: performer 1 ThumbsGesture forward, Lean steering weight −1); `DigiPhantController.controls` empty.
- Unity must be **closed** for batch-mode test runs (never two editors on the project).

## Review Focus

1. Hippo pushed against a wall at an angle should slide along it, not stick or jitter. → `CincinnatiCourseTests.ClampSlidesAlongWall`.
2. Hippo reaching the river before the other goals: finish still triggers (goals are not a strict order). → `HippoEscapeGameTests.FinishWithoutOtherGoals`.
3. Restart mid-reaction (action playing): hippo returns to start, checklist clears, no stuck action. → `HippoEscapeGameTests.RestartClearsState`.
4. Yawn must never start while a movement command is active, or while a goal reaction plays. → `HippoBehaviourTests.NoYawnWhileMoving`.
5. Model missing on a fresh clone: scene builder fails with a clear message pointing at `restore_starter.sh`, not a null-reference. → `CincinnatiHippoSceneBuilderTests.MissingModelMessage`.

---

### Task 1: Hippo asset import (out of Git)

**Files:**
- Modify: `.gitignore`, `Tools/restore_starter.sh`, `Packages/manifest.json` (add `"com.unity.test-framework": "1.4.6"`)
- Create: `Assets/StudentWork/Editor/HippoModelImporter.cs`

**Interfaces:**
- Produces: `HippoModelImporter.ModelFolder = "Assets/StudentWork/CincinnatiHippo/Model"`, `ModelPath = ModelFolder + "/Hippo.fbx"`; clips named `"walk"`, `"idle"`, `"idle2"` (loop on), Generic rig, no root motion bake issues; material `Hippo.mat` (URP Lit: albedo, normal, metallic-smoothness, occlusion).

- [ ] Step 1: `.gitignore` adds `/Assets/StudentWork/CincinnatiHippo/Model/` and `/Assets/StudentWork/CincinnatiHippo/Model.meta`.
- [ ] Step 2: `restore_starter.sh` step `[6/6]`: if `Model/Hippo.fbx` absent and `${HIPPO_SOURCE:-$HOME/Downloads/3d-hippopotamus-model}` has `3DHippopotamus(Fbx).fbx`, copy it as `Hippo.fbx` and unzip `Texture.zip` textures into `Model/Textures/`; else print a skip note naming the Drive. Never overwrite.
- [ ] Step 3: `AssetPostprocessor` (path-filtered to `ModelFolder`): `OnPreprocessModel` → Generic, `importAnimation`, clip split from takes with names stripped of `rig.001|`, drop `rig.001Action.001`, loop on all three. `OnPostprocessAllAssets` → create/refresh `Hippo.mat` and remap the FBX material to it.
- [ ] Step 4: run the restore script; verify files copied and git status clean of model files.
- [ ] Step 5: Commit.

### Task 2: Per-slot clip playback in `DigiPhantLocomotion`

**Files:** Modify `Assets/DigiPhant/Runtime/DigiPhantLocomotion.cs`; Test `Assets/StudentWork/Tests/PlayMode/LocomotionClipRateTests.cs` (+ asmdef).

**Interfaces:**
- Produces: `public float runClipRate = 1, turnClipRate = 1; public bool reverseBackwardClip;` Run slots multiply cycle advance by `runClipRate`, turn slots by `turnClipRate`; when `reverseBackwardClip`, slot 3 samples `(1 - cycle) * length`. Defaults leave the elephant identical.

- [ ] Step 1: test `ReverseBackwardSamplesClipBackwards` and `RunClipRateSpeedsCycle` (build a minimal rig + 2-key clips, drive `testForward`, `Evaluate`, assert bone value direction / phase advance ratio ≈ `runClipRate`).
- [ ] Step 2: run, expect fail (fields missing). Step 3: implement. Step 4: pass. Step 5: commit.

### Task 3: `CincinnatiCourse` — zoo, city, riverfront, walls

**Files:** Create `Assets/StudentWork/Scripts/CincinnatiHippo/CincinnatiCourse.cs`, `CourseMeshes.cs` (shared procedural helpers: `Rings`, `Box`, `Mat`, `Part`, `Combine`); Test `Assets/StudentWork/Tests/PlayMode/CincinnatiCourseTests.cs`.

**Interfaces:**
- Produces: `CincinnatiCourse : MonoBehaviour` with `Transform Build()` (idempotent, at `Awake`), `IReadOnlyList<Transform> Occluders`, `Transform Landmark(string name)` for `"Broken gate"`, `"Fountain"`, `"Chili parlor"`, `"River railing"`; `Vector3 StartPosition`, `Quaternion StartRotation`; `Vector3 Clamp(Vector3 from, Vector3 to)` keeping the hippo inside the walkable polygon, sliding along edges.
- Layout (course-local, units): enclosure x∈[−12,12], z∈[−34,−18] with pool centred (0,−28) r=6, hippo start (0,−22) facing +z; gate gap at z=−18, x∈[−3,3]; Main street x∈[−5,5], z∈[−18,18], rowhouses both sides; plaza at (0,4) r=8 with fountain; chili parlor storefront on east side at (5.5,12); cross street to riverfront z∈[18,28], promenade railing at z=28 x∈[−20,20]; river beyond z=28; bridge silhouette at z≈60.

- [ ] Step 1: tests `BuildsAllLandmarks`, `StartIsInsideEnclosure`, `ClampKeepsInside`, `ClampSlidesAlongWall` (moving diagonally into the east street wall changes z but not x past the wall).
- [ ] Step 2: fail. Step 3: implement (palette: saturated cartoon; rowhouses 3 storeys, 4–5 per side, colours from a fixed list, cornices, windows, awnings; lamp posts; parked cars; zoo fence posts + rails; "Queen City Zoo · Hippo Pool" sign via TextMesh; "ANIMAL LOOSE!" sawhorse with blinking amber light; sky gradient via camera background + fog). Step 4: pass. Step 5: commit.

### Task 4: Wall clamp in locomotion

**Files:** Modify `DigiPhantLocomotion.cs` (add `public System.Func<Vector3, Vector3, Vector3> constrainTravel;` applied to `destination` after the stage-radius clamp; null keeps behaviour). Test: extend `LocomotionClipRateTests` with `ConstrainTravelIsApplied`.

- [ ] Steps: test → fail → implement → pass → commit.

### Task 5: `HippoGoal` + `HippoEscapeGame`

**Files:** Create `Scripts/CincinnatiHippo/HippoGoal.cs`, `HippoEscapeGame.cs`; Test `Tests/PlayMode/HippoEscapeGameTests.cs`.

**Interfaces:**
- `HippoGoal : LandmarkAction` with serialized `string goalLabel`, `string reaction` (action label shown), `override DefaultLandmarkName => landmarkName`; finds its landmark via `CincinnatiCourse.Landmark` when unset. `LandmarkAction.FindLandmark` gets a `protected virtual` hook so the subclass can resolve outside the savannah.
- `HippoEscapeGame : MonoBehaviour` — `IReadOnlyList<HippoGoal> Goals`, `bool IsDone(HippoGoal)`, `bool Finished`, `float ElapsedSeconds`, `void Restart()`; marks a goal on its `ActionStarted`; finishing goal = "Reach the river" regardless of others; OnGUI title card 3 s, checklist top-right, toast 2 s, finish panel with Restart. Timer starts at the first non-zero `CurrentSpeed`.

- [ ] Step 1: tests `GoalTicksOnAction`, `FinishWithoutOtherGoals`, `RestartClearsState`, `TimerStartsOnFirstMove`.
- [ ] Steps 2–5: fail → implement → pass → commit.

### Task 6: `HippoBehaviour` (yawn, tail/head flicks)

**Files:** Create `Scripts/CincinnatiHippo/HippoBehaviour.cs`; Test `Tests/PlayMode/HippoBehaviourTests.cs`.

**Interfaces:** `HippoBehaviour : MonoBehaviour` (needs `DigiPhantLocomotion`): `AnimationClip yawn` (= `idle`), `Vector2 yawnDelay = (6, 10)`, `Transform[] tailBones` (`DEF-tail.001..004`), `Transform head` (`DEF-spine.006`); LateUpdate adds flick rotations after the graph evaluates (`[DefaultExecutionOrder(50)]`).
- Yawn only when `CurrentSpeed == 0`, `CurrentAction == "Idle"`, `!ActionPlaying`, and the game isn't finished.

- [ ] Steps: tests `YawnsAfterStandingStill`, `NoYawnWhileMoving` → fail → implement → pass → commit.

### Task 7: Scene builder + validation

**Files:** Create `Assets/StudentWork/Editor/CincinnatiHippoSceneBuilder.cs`; Test `Assets/StudentWork/Editor/Tests/CincinnatiHippoSceneBuilderTests.cs`.

**Interfaces:** `[MenuItem("DigiPhant/Student/Build Cincinnati Hippo Scene")] public static string Build()` → returns `ScenePath = "Assets/StudentWork/Scenes/CincinnatiHippo.unity"`; throws `InvalidOperationException` with "Hippo model missing — run Tools/restore_starter.sh" when the FBX is absent. Steps: open team scene additively-copied → remove `Savannah Course*`, `Stage distance grid*`, elephant under `Elephant Travel`, river/drink/eat components; rename travel root "Hippo Travel"; instantiate hippo, ground it, scale so length ≈ 4.5 units; wire locomotion (clips per spec table, `runClipRate = 1.7`, `turnClipRate = .6`, `reverseBackwardClip`, walk 1.6 / run 3.6 / backward 1.0 tuned for stride, `stageRadius = 0`, chase camera); empty `controls`; add `CincinnatiCourse`, four `HippoGoal`s (gate→`idle` roar, fountain→`idle2`, chili→`idle`, river→`idle`), `HippoEscapeGame`, `HippoBehaviour`; light warm, ambient bright, camera far plane 400; save.
`[MenuItem("DigiPhant/Student/Validate Cincinnati Hippo Scene")]` logs `CINCINNATI_HIPPO_OK` or each problem.

- [ ] Steps: tests `BuildCreatesSceneWithWiring`, `MissingModelMessage` → fail → implement → pass → commit.

### Task 8: Visual pass + docs

- [ ] Batch-mode PlayMode capture script renders the chase camera at the start, gate, plaza, chili parlor and river to PNGs in the scratchpad; review and tune colours, scale, camera clipping.
- [ ] README: "Cincinnati Hippo mode" section (setup step for the model, menu item, scene, controls). Commit.
