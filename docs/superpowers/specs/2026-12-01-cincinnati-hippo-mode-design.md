# Cincinnati Hippo mode: design

Date: 2026-12-01 · Branch: `cincinnati-hippo-mode`

## Intent

A separate demo mode for a **class presentation**: performers in front of the webcam drive a
rigged hippo instead of the elephant. The hippo breaks out of a Cincinnati zoo enclosure and
roams a few city blocks. The mood is a cartoon zoo-escape caper (inspired by the feel of
*Madagascar*: bright, playful, animals loose in the city). It must look **finished and
polished**: big enough to feel like a complete project, not huge.

## Goals

- A hippo, driven by the existing MediaPipe controls, in its own scene that works from Play.
- A compact, readable course: zoo hippo enclosure → broken gate → a few city blocks → riverfront.
- The hippo feels alive: walking, idling, mouth-open and tail-swish moments happen on their own.
- A short beginning, middle and end so a demo has an arc: title card, goals on screen, a finish.

## Non-goals

- No changes to the elephant scene (`DigiPhant_Team.unity`) or its behaviour.
- MediaPipe body-part controls (legs, head, trunk, ears, tail) are **not** used for the hippo.
- No open-world city, traffic, NPC crowds or physics destruction.

## Anti-goals (would make it a failure even if it "works")

- Anything that copies *Madagascar*: no characters, names, logos, music or recognisable scenes.
  The look is original.
- Using a real organisation's branding: the zoo is the fictional **"Queen City Zoo"**
  (Cincinnati's nickname), not the Cincinnati Zoo's name or logo.
- Visible jank in a live demo: hippo sliding without leg motion, T-pose, pink materials,
  getting stuck in walls, camera inside buildings.

## Constraints

- Unity 6000.6.10f1, URP. New work goes in `Assets/StudentWork/`. `Assets/DigiPhant/` keeps its
  `.meta` GUIDs. Feature branch, PR into `main`.
- Unity is open on the project, so no batch-mode builds. Scene creation runs from an editor
  menu item that the user clicks once.
- Camera, Play mode and visuals cannot be verified headlessly. Those checks are listed for the user.
- **Hippo asset** (CGTrader "3D Hippopotamus model", FBX + textures): rig `rig.001`, clips found in
  the FBX:
  - `rig.001|walk` (4.96 s, full leg cycle)
  - `rig.001|idle` (5.0 s, jaw bone `Bone` + head `DEF-spine.006`: mouth opens)
  - `rig.001|idle2` (4.54 s, tail swish, head shake, front-foot shuffle)
  - `rig.001|rig.001Action.001` (empty, ignored)
  No ear bones; no run/backward/turn clips.

## Approaches considered

- **A. Swap on drink:** elephant drinks → hippo replaces it in a zoo/city version of the river level.
  Keeps the team flow, but the demo would always start with the elephant.
- **B. Separate mode (chosen):** a dedicated Cincinnati Hippo scene; the whole run is the hippo.
  The simplest thing to present, with no elephant-to-hippo detour.
- **C. Both:** most work, no extra value for a demo.

The user picked **B**.

## Design

### 1. Scene and how it's opened

- New scene `Assets/StudentWork/Scenes/CincinnatiHippo.unity`, created by the menu item
  **DigiPhant → Student → Build Cincinnati Hippo Scene**. The item builds it from code
  (controller, locomotion, camera, light, hippo, course root) and saves it. Re-running it
  rebuilds the scene.
- It reuses the same `DigiPhantController` (bridge, calibration, control panel, recording) and
  `DigiPhantLocomotion` as the team scene, so the steps are the same: Camera → Set neutral pose → drive.

### 2. Hippo asset

- Copied to `Assets/StudentWork/CincinnatiHippo/Model/` (FBX + the 5 textures from `Texture.zip`;
  the `.blend` and `.obj` are not needed).
- **Kept out of Git** (user decision: the repo is public and the CGTrader licence forbids
  redistribution). `Model/` is git-ignored, like `Assets/Elephant`. `Tools/restore_starter.sh`
  gets an optional step that copies it in from `HIPPO_SOURCE` (default
  `~/Downloads/3d-hippopotamus-model`), and skips with a note when absent. Teammates get the files
  from the team Drive. Import settings live in code (an `AssetPostprocessor`), so they apply on any
  clone without committing the model's `.meta` files.
- Import: Generic rig, clips split by take name, walk and idles set to loop, root motion off
  (locomotion moves `travelRoot` itself, as for the elephant).
- A URP Lit material built from the albedo, normal, metallic-smoothness and AO maps.
- Scaled so the hippo reads clearly in the chase camera (roughly elephant-sized on screen).

### 3. Controls (MediaPipe: walk and steer only)

Same mapping as the team scene; the body-part `controls` list is empty for the hippo.

| Performer | Hippo |
| --- | --- |
| One thumbs up | Walk |
| Two thumbs up | Run |
| Thumbs down | Walk backward |
| No thumbs / one up one down | Stop |
| Lean sideways | Steer |

Test sliders still work without a camera.

### 4. Animation mapping

`DigiPhantLocomotion` needs idle, walk, run, backward, turnLeft and turnRight clips. The hippo
fills every slot from its three clips, plus playback speed:

| Slot | Clip | Playback |
| --- | --- | --- |
| idle | `idle2` | 1× (calm breathing / tail swish) |
| walk, walkLeft, walkRight | `walk` | 1× |
| run, runLeft, runRight | `walk` | ≈1.7×, with travel speed matched |
| backward | `walk` | reversed |
| turnLeft, turnRight | `walk` | ≈0.6× |

Adding per-slot playback speed is a small, backwards-compatible change to `DigiPhantLocomotion`
(defaults to 1×, so the elephant is unaffected). Travel speeds are tuned to the clip's stride so
the feet don't skate.

### 5. "Alive" moments (triggered automatically)

A new `HippoBehaviour` component on the hippo:

- **Yawn:** standing still for 6–10 s (randomised) plays the mouth-open `idle` once, through the
  existing one-shot action slot (`PlayAction`), then returns to idle.
- **Tail and ear flicks:** a small procedural flick on the tail bones and a quick head shake now
  and then while walking, layered on top of the clip. There are no ear bones, so the head shake
  stands in for an ear flick.
- **Landmark reactions:** a big mouth-open "roar" at certain landmarks (see 6).
- Never fires while a performer is giving a movement command, so it never fights the controls.

### 6. The course: Queen City Zoo → downtown → riverfront

About 70 × 70 units, built in code at Play like `HippoRiverLevel` (procedural meshes and
primitives, shared materials), so there are no third-party environment assets. Bright, saturated,
cartoony palette; soft warm light. Four zones along one loop-shaped route:

1. **Hippo enclosure (start):** a pool with rocks and reeds (reusing `HippoRiverLevel`'s water,
   reed and rock builders), a zoo fence, a **"Queen City Zoo: Hippo Pool"** sign, keeper crates
   and a feed bucket.
2. **Broken gate:** a bent gate standing open, scattered crates, an "ANIMAL LOOSE!" sawhorse and a
   flashing amber light. Walking through it is the "escape" moment.
3. **Downtown blocks:** a street lined with colourful three-storey Italianate rowhouses (an
   Over-the-Rhine nod), awnings and storefronts (generic "Chili Parlor", "Ice Cream",
   "Flowers" signs), lamp posts, a few parked cartoon cars and a small plaza with a tiered fountain.
4. **Riverfront (finish):** a promenade facing the river, with a blue suspension-bridge silhouette
   in the distance and the far-shore skyline as flat cut-outs.

Collision: invisible walls keep the hippo on the route. `stageRadius` is raised (or the boundary
replaced by the walls) so the whole course is reachable. Camera occlusion hiding fades buildings
that block the chase camera.

### 7. Demo arc and on-screen polish

- **Title card** for 3 s at Play: "Cincinnati Hippo: Escape from the Queen City Zoo".
- **Goal checklist** (top-right, small): ☐ Break out of the zoo · ☐ Splash in the fountain ·
  ☐ Visit the chili parlor · ☐ Reach the river. Each ticks when the hippo enters that zone, with
  a short toast and a hippo reaction (roar at the gate, yawn at the fountain, mouth-open "eat" at
  the chili parlor).
- **Finish:** reaching the river plays a final roar, eases the action camera to a side-on shot and
  shows "The hippo is free! Time: m:ss". A **Restart** button resets the hippo and the checklist.
- Chase camera and the existing `ActionCamera` side-on shot for landmark reactions.
- The control panel and **Record performance** stay as they are.

## Left to the builder

- Exact layout coordinates, building heights, colours and prop counts within the zones above.
- Hippo scale, travel speeds and playback multipliers (tuned so the feet don't skate).
- Fine detail of the procedural tail/head flicks.

## Verification

- Automated: the bridge tests still pass, the C# compiles (Unity console clean), and an editor
  validation menu checks the scene wiring (all clip slots set, materials not missing).
- **For the user (manual):** the hippo walks, runs, reverses and steers with gestures and sliders;
  the feet don't skate; yawns happen; all four goals tick; the finish and Restart work; nothing pink;
  the camera doesn't clip into buildings; the elephant team scene is unchanged.
