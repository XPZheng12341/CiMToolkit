# Cognition-informed Meditation: A VR Intervention for Adolescents with Anxiety Disorders Toolkit User Guide

## Overview

This resource package contains the core content extracted for the CiM project. The main entry point is:

`Assets/TaiChiMeditationToolkit_Export_Rebuilt/Prefabs/TaiChiMeditationSystem.prefab`

The prefab preserves the following key objects and their internal references:

- `Directional Light (1)`: Uses `DayToDuskTransition` for light transitions.
- `xianglu`: The incense burner, burning-incense particle effects, and related control components.
- `character` and `Ch41_nonPBR`: Virtual instructor models, Animators, and TaiChi animation references.
- `Particle System (1)`: The breathing sphere, with the `BubblePulse` periodic scaling effect.
- `ModeSwitcher`: Controls the transition from TaiChi practice to the meditation stage. Adjust the relevant duration settings in the Inspector to change the TaiChi practice time.
- `character controller`: Uses `VRCharacterAnimation` to start the instructor’s animations.
- `DynamicCurve_left`, `DynamicCurve_right`, `LeftHandGuidance`, and `RightHandGuidance`: Dual-hand motion guidance lines, Bezier paths, and visual particle effects.
- `XR Origin (XR Rig)` and `XR Interaction Manager`: XR interaction infrastructure. `ControllerDrawLine` and `ControllerDrawLine2` on the left and right controllers handle trigger-based drawing.
- `bgmcontroller` and `Canvas-cheers`: Helper objects for audio and prompt flows.

Relevant core scripts are also included.

## Importing the Toolkit

### Recommended: Import the UnityPackage

1. Open the target project with Unity `2022.3.62f1` or a compatible version.
2. Install the required UPM packages listed in `Dependencies_list.md`.
3. Double-click `TaiChiMeditationToolkit.unitypackage`, or select `Assets > Import Package > Custom Package...` in Unity.
4. In the Project window, locate `Assets/TaiChiMeditationToolkit_Export_Rebuilt/Prefabs/TaiChiMeditationSystem.prefab` and drag it into the target scene.
5. Add your own ground, environment, and UI to the new scene. Avoid keeping duplicate XR Origins or XR Interaction Managers.

### Using the Organized Assets Folder Directly

Merge the contents of this package’s `Assets` folder into the target Unity project’s `Assets` folder. Make sure to copy all `.meta` files as well, so that resource GUIDs and prefab references remain intact. Then run `Assets > Refresh` in Unity.

## Usage and Configuration

- Adjust the TaiChi-stage duration settings in `ModeSwitcher` to control when the experience transitions from movement practice to mindfulness meditation.
- The two incense sticks under `xianglu` visualize the passage of time. Keep their child objects, particle systems, and materials intact.
- Ensure that the left and right controllers under the XR Origin retain `ControllerDrawLine` and `ControllerDrawLine2`, and that they are bound to the correct Input Actions.
- To use hand-motion guidance, retain `DynamicCurve_left`, `DynamicCurve_right`, `LeftHandGuidance`, `RightHandGuidance`, and all their child objects. The project also supports practice without guidance lines.
- TaiChi animations are located in `Assets/Animo/AA_taichi/Animations`. To generate hand trajectories for a new character, add `TaiChiHandTrajectoryExtractor`, assign a Humanoid Animator, and run trajectory extraction from the component menu.
- To score the similarity between user-drawn trajectories and the guidance lines, add `TaiChiTrajectoryGuideScorer`. Configure the left and right controllers, Input Actions, guidance LineRenderers, and separate recording LineRenderers. Call `FinishSessionAndScore()` when the session ends.

## Notes

This package intentionally excludes non-core content from the original large scene, including the environment, mirror cameras, Cinemachine tracks, and Kinect-related objects. After import, reposition the children of `TaiChiMeditationSystem` as needed for the layout of the new scene.

The paths in this document refer to the locations used when the resource package was exported and can be adjusted later if needed.