# Quest 3 passthrough as a per-scene feature (ticket #240)

## Question

Can Unity (6000.6.5f1, URP 17.6.0, OpenXR 1.19.0, XRI 3.6.1, Input System 1.20) show Quest 3 passthrough in the "Teleop" scene (AR Mode) only, with no passthrough and no extra rendering cost in the "Storefront" scene (Game Mode)? The demo runs as a Windows Standalone build or Editor Play Mode with the Quest 3 tethered over Quest Link (possibly Air Link). A standalone Android APK is possible but secondary. If passthrough is unavailable, the scene must fall back to a plain background and log why.

## Short answer

- Yes, per-scene passthrough is possible with either stack. Both stacks tie passthrough to a component or layer in the scene, so the Storefront scene simply has none of them.
- Option A, Unity's `com.unity.xr.meta-openxr` (2.x) with AR Foundation, fits the existing OpenXR + XRI stack and adds no second XR stack. Its docs name Quest Link on Windows as a configuration target for the Camera (Passthrough) feature. Over Link it also needs the Link app's "Passthrough over Meta Horizon Link" developer setting.
- Option B, Meta XR Core SDK (`OVRManager` + `OVRPassthroughLayer`), is documented by Meta for Passthrough over Link. It needs `OVRCameraRig`/`OVRManager` in the scene, so it is a second camera and rig stack beside XR Origin and XRI.
- Recommendation: Option A first, verified on the real Link setup. Fall back to Option B only if A fails over Link. Several claims remain UNVERIFIED because no primary source states them. See the last section.

## Findings

### Q1. Unity OpenXR: Meta (`com.unity.xr.meta-openxr`) + AR Foundation

Version fit:
- Minimum Unity is 6000.0 ("Changed minimum Unity Editor version from 2023.3 to 6000.0 as required by AR Foundation 6.0.1", 2.0.0). Source: [changelog 2.7](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/changelog/CHANGELOG.html)
- 2.6.1 moved dependencies to OpenXR Plug-in 1.18.0 and AR Foundation 6.6.0. The 2.7 docs line is the current manual (the `@latest` URL redirects to 2.7). The 2.7.0 notes cover AR Foundation 6.7 deprecations and a fix for Unity 6000.7.0b1 and newer. Same source.
- 2.7 manual says the package "depends on both AR Foundation and the OpenXR Plug-in". Source: [manual index 2.7](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/index.html)
- Our OpenXR 1.19.0 is newer than the 1.18.0 that 2.6.1 required. Whether 2.7.x is the version Package Manager offers for 6000.6, and which AR Foundation (6.6 or 6.7) it resolves to, is UNVERIFIED (not stated in the manual or changelog).

Link / Windows support:
- 2.1.0-pre.1: "Added support for running scenes in the editor via Quest Link." Source: [changelog](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/changelog/CHANGELOG.html)
- 2.6.1: runtime assembly "included for WindowsStandalone64 and macOSStandalone". 1.0.0 had limited it to Android and Editor. Same source. A Windows Standalone build is therefore supported by the package code. Passthrough in a Windows Standalone build is not explicitly confirmed (UNVERIFIED).
- The Passthrough enable steps: "Select either the Windows, Mac, Linux settings tab to configure Quest Link on Windows, or the Android settings tab to configure builds" under XR Plug-in Management > OpenXR, then the Meta Quest feature group, then the "Meta Quest: Camera (Passthrough)" feature. Source: [Configure Passthrough 2.7](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/features/camera/passthrough.html)
- Link page: "Meta Horizon Link is only supported on Windows." "Some Link features (including Passthrough) are available as developer features." Enable "Pass-through over Meta Horizon Link" in the Link app under Settings > Developer, after turning on "Developer runtime features". Passthrough video does not render in the Editor Game view. Source: [Link page, 2.5](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.5/manual/get-started/link.html) (content summarised by the fetch tool, not quoted).
- Link setup in the same page: disable XR Simulation, enable OpenXR on the Windows tab, add the Oculus Touch Controller profile, enable the Meta Quest feature group.
- Conflicting evidence: the older Mixed Reality Template guide says there is no Link support and passthrough only works after an Android build. It comes from an older package version ([Unity template](https://docs.unity3d.com/Packages/com.unity.template.mixed-reality@1.1/manual/index.html), seen only via a search snippet). The 2.1.0-pre.1 changelog entry and the Configure Passthrough page supersede it. A Unity forum thread also disputes Link passthrough ([thread](https://discussions.unity.com/t/passthrough-with-meta-quest-and-openxr/943444), community source, not read in full). Treat Link passthrough through Unity's package as likely, not proven. Test it.
- Known bugs: passthrough shows black instead of transparent on Quest 3/3S with Meta OpenXR 2.2.0 and 2.3.0-pre.2 ([issue tracker](https://issuetracker.unity.com/issues/1264/passthrough-does-not-work-with-meta-openxr-220-and-higher-on-quest-devices), seen via search snippet). 2.6.1 fixed "Passthrough pixels are no longer tinted by non-black Camera background colors" ([changelog](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/changelog/CHANGELOG.html)).

### Q2. Meta XR Core SDK (`com.meta.xr.sdk.core`)

- Passthrough over Link is documented and developer-only. Requirements: Meta Quest build v37.0+, Link PC app v37.0+, Unity 2020.3 LTS+, Meta XR Core SDK v37+, "Developer Runtime Features" and "Passthrough over Meta Quest Link" toggles, restart Unity. Source: [Use Passthrough Over Link](https://developers.meta.com/horizon/documentation/unity/unity-passthrough-use-over-link/) (the page says Settings > Beta; Unity's and Meta's Link pages say Settings > Developer, so check the installed Link app).
- Same page: Quest 3 supported; color passthrough over USB needs about 2 Gbps effective bandwidth (test in Link app, Devices > USB Test); camera images are sent to the host PC; screenshots during Link may show a dark background.
- Meta's Link page: "Link is currently only supported on Windows"; you "can run your project as a standalone PC app over Link"; set Meta Horizon Link as the active OpenXR runtime in the Link app (Settings > General); developer features are not available to apps released on the Horizon Store. Source: [Use Link for App Development](https://developers.meta.com/horizon/documentation/unity/unity-link/)
- Coexistence with Unity OpenXR + XRI: Meta recommends the Unity OpenXR Plugin ("All new projects should install the Unity OpenXR Plugin"; requires Unity 6+, Meta XR SDK v74+). Source: [XR Plugin Management for Meta VR](https://developers.meta.com/vr/documentation/unity/unity-xr-plugin/). Meta's setup guide says to enable the Meta XR feature group under XR Plug-in Management > OpenXR for both Standalone and Android (via search summary of [Set up Unity for VR development](https://developers.meta.com/vr/documentation/unity/unity-project-setup/), page not read directly).
- Passthrough requires `OVRCameraRig`/`OVRManager`: "Features like passthrough with `OVRPassthroughLayer` and the Mixed Reality Utility Kit still require `OVRCameraRig` or `OVRManager`." The same page says the Interaction SDK works without them. Source: [Unity and OpenXR Compatibility](https://developers.meta.com/vr/documentation/unity/unity-and-openxr-compatibility/). So Option B puts an `OVRCameraRig` next to or instead of the XR Origin in Teleop. Whether OVRCameraRig and XR Origin/XRI coexist cleanly in one scene is UNVERIFIED.
- Version constraints: Core SDK 203.0 raised the minimum Unity to 6000.0.66f2; 209.0 (Nov 2026) is the latest and fixed a Unity 6.4 incompatibility ([release notes](https://developers.meta.com/vr/release-notes/), via search summary; [download page](https://developers.meta.com/vr/downloads/package/meta-xr-core-sdk/) shows 209.0 and says nothing about Unity 6.5/6.6). Compatibility of any Core SDK version with Unity 6000.6 and URP 17.6 is UNVERIFIED. Two Meta investigations report problems: a Unity Editor crash on startup with Core SDK 83.0.3 in a URP project ([report](https://developers.meta.com/horizon/support/investigations/4351161795199716/)) and a 6000.4.4f1 export failure with Interaction SDK + OVRPlugin on OpenXR ([report](https://developers.meta.com/horizon/feedback/vr/investigations/945485838088356/)). Both seen only as search titles.
- Known issue: the 203.0 notes list `PassthroughLayerResumed` not firing over Link (fix planned for 204). Source: [Core SDK 203.0](https://developers.meta.com/horizon/downloads/package/meta-xr-core-sdk/203.0/?view=full_width), via search summary. Current status UNVERIFIED.

### Q3. Per-scene passthrough and camera requirements

Option A (AR Foundation):
- "Enable the AR Camera Manager component to enable Passthrough, and disable it to disable Passthrough." Source: [Configure Passthrough 2.7](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/features/camera/passthrough.html). Teleop gets an `ARCameraManager` on the XR camera; Storefront has none. The AR Camera Background component "will have no effect on Meta Quest devices" and is not required (same page).
- `ARSession` does not gate passthrough on Quest: "On OpenXR platforms (Meta Quest and Android XR), AR Foundation can't create or destroy the AR session. On these platforms, enabling or disabling the ARSession has no effect on enabling or disabling AR." Source: [ARSession 6.1](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/features/session/arsession.html). The 6.6 manual says "Your scene should contain at most one of each of these components enabled at a time" ([camera components 6.6](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.6/manual/features/camera/camera-components.html)).
- Camera: "Meta Passthrough requires that your camera has a transparent background. The Passthrough video is layered behind the image rendered by the scene camera." Set Background Type (URP) to Solid Color with alpha 0. Source: [Set up your scene 2.7](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/get-started/scene-setup.html). The camera's Tracked Pose Driver must include `centerEyePosition [XR HMD]` (same page). The scene is "Unity OpenXR: Meta" 2.2.0+ based on the XR Composition Layers package: "Re-implemented the Meta Quest Camera (Passthrough) feature using the XR Composition Layers package" ([changelog](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/changelog/CHANGELOG.html)), so that package is an extra dependency.
- URP: "ensure your URP settings are correctly configured, as described in Optimize graphics settings" (Configure Passthrough page). That target page returned 404 at the URL I guessed, so the exact URP/HDR/post-processing requirements are UNVERIFIED. Meta's troubleshooting page says passthrough needs alpha below 1 in framebuffer regions and the XR compositor discards fragments with alpha 0 ([Passthrough troubleshooting](https://developers.meta.com/horizon/documentation/unity/unity-pt-troubleshooting/)). Practical consequence (inference, not a quote): skybox, HDR color buffer, and post-processing that rewrites alpha can defeat transparency, so Teleop should avoid them.
- Environment blend mode: not mentioned on the Unity Meta pages I read. Unity OpenXR exposes `XrEnvironmentBlendMode` (Opaque, Additive, AlphaBlend) and `OpenXRFeature.SetEnvironmentBlendMode` ([enum 1.15](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.15/api/UnityEngine.XR.OpenXR.NativeTypes.XrEnvironmentBlendMode.html), via search). Whether the Meta feature sets it automatically is UNVERIFIED.
- Zero cost in Storefront: nothing in the docs confirms zero cost when the feature stays enabled in OpenXR settings but no `ARCameraManager` exists. The feature toggle is project-wide (per platform tab), not per scene. Inference: no `ARCameraManager` means no passthrough layer is submitted. Measure with the Quest/OVR metrics or the Link performance overlay (UNVERIFIED).

Option B (Meta XR Core SDK):
- Quest Features > General > Passthrough Support must be Required or Supported (build-time component); "Enable Passthrough" under Insight Passthrough starts it at launch, or set `OVRManager.isInsightPassthroughEnabled` in script. Add `OVRPassthroughLayer` to an empty GameObject, Skybox Material None. The tutorial also sets the CenterEyeAnchor background to a solid colour with alpha 0 (`centerCamera.clearFlags = SolidColor; backgroundColor = Color.clear`). Sources: [Get Started with Passthrough](https://developers.meta.com/horizon/documentation/unity/unity-passthrough-gs/), [Passthrough basic tutorial](https://developers.meta.com/horizon/documentation/unity/unity-passthrough-tutorial/).
- Per scene: `OVRManager` setting `isInsightPassthroughEnabled` plus the layer in Teleop only; Storefront has neither. `OVRManager` settings live on a scene object, which suggests per-scene scope, but whether the passthrough build-time component (Passthrough Support: Supported) costs anything when unused is UNVERIFIED.
- The tutorial does not address URP, HDR or post-processing, and does not describe Link.

### Q4. Detecting unavailability at runtime

Option A:
- `ARSession.state` has an `Unsupported` value ("The device does not support AR."), plus `None`, `CheckingAvailability`, and `SessionTracking`. Source: [ARSession 6.1](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/features/session/arsession.html). Because the session cannot be created or destroyed on OpenXR (quote above), use state only as a hint.
- The `ARSession` subsystem on Meta OpenXR is `MetaOpenXRSessionSubsystem` ([Session page 2.7](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/features/session.html)). Checking `ARCameraManager.subsystem == null` or `descriptor` is the standard pattern, but I found no primary source describing the null behaviour: UNVERIFIED.
- For the real reason, also log: whether the OpenXR loader started (`XRGeneralSettings.Instance.Manager.activeLoader == null`), whether the Meta Quest Camera (Passthrough) feature is enabled in `OpenXRSettings`, and the runtime name. These are standard Unity APIs not re-verified in this pass.

Option B:
- `OVRManager.IsInsightPassthroughSupported()` ("Checks whether Passthrough is supported by the system", call only after the XR Plug-in is initialised), `IsInsightPassthroughInitialized()`, `IsInsightPassthroughInitPending()`, `HasInsightPassthroughInitFailed()`, and the event `OnPassthroughInitializedStateChange(bool)`. Source: [OVRManager reference v205](https://developers.meta.com/vr/reference/unity/v205/class_o_v_r_manager/).

### Q5. Bottom line

- Passthrough "as a scene" is feasible: put the passthrough trigger (ARCameraManager, or OVRManager + OVRPassthroughLayer) only in Teleop; Storefront has none, and Storefront's camera uses an opaque solid or skybox background. With scenes loaded separately (Teleop replaces Storefront), there is no overlap of the two cameras.
- Over Link in Editor or a Windows build: Option A is claimed by Unity's docs (Windows tab + Link page); Option B is claimed by Meta's docs (Passthrough over Link). Neither is verified on this project.
- Android APK: both work on device (Option A's Android tab, Option B's tutorial flow). The APK needs Android build support, the Meta Quest feature group on the Android tab, and Android permission handling for scene features (`com.oculus.permission.USE_SCENE`, needed only for planes/meshes, not passthrough alone, per the [scene setup page](https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/get-started/scene-setup.html)).
- Air Link: not mentioned in any Meta or Unity page I read. UNVERIFIED.

## Recommendation

1. Try Option A first: add `com.unity.xr.meta-openxr` (2.7.x if offered), AR Foundation, and XR Composition Layers (pulled in as a dependency). It stays on the OpenXR + XRI stack already in the project, adds no second rig, and its docs name Quest Link on Windows. Teleop XR camera: background solid colour alpha 0, `ARCameraManager` present, no `ARCameraBackground` needed. Storefront: none of these.
2. Wrap this in a small seam, for example `IPassthroughProvider` with a `Try Enable(out string reason)`, so the Teleop scene calls it on load and falls back to an opaque background plus a log line when it returns false. Keep the provider swappable.
3. If Option A fails over Link on the demo PC, evaluate Option B behind the same seam. Costs: Core SDK (large package), `OVRCameraRig` beside XR Origin, possible conflicts with XRI and URP 17.6 that Meta's docs do not address, and a Core SDK release that must support Unity 6000.6 (UNVERIFIED).
4. Do not enable both at once.

## Setup checklist

Editor (human, Editor pen):
- Install `com.unity.xr.meta-openxr` and AR Foundation; confirm the version resolved in Package Manager.
- Project Settings > XR Plug-in Management > OpenXR on the Windows, Mac, Linux tab: enable OpenXR, add Oculus Touch Controller Profile, enable the Meta Quest feature group, enable "Meta Quest: Camera (Passthrough)". Disable XR Simulation. Repeat on the Android tab if an APK is planned.
- Teleop scene: XR Origin camera Background Type = Solid Color, alpha 0; add `ARCameraManager` to the camera; check the Tracked Pose Driver includes `centerEyePosition [XR HMD]`; no skybox; review URP asset (HDR, post-processing) per Unity's "Optimize graphics settings" page.
- Storefront scene: no `ARCameraManager`, normal opaque background.

Link app and PC (human):
- Set Meta Horizon Link as the active OpenXR runtime (Link app Settings > General).
- Settings > Developer (or Beta, depending on version): turn on "Developer Runtime Features", then "Passthrough over Meta Horizon Link"; accept the consent dialog; restart Unity.
- Use a USB cable with at least 2 Gbps effective bandwidth (Devices > USB Test > Test Connection).
- Remember: the Editor Game view does not show passthrough; look in the headset.

## Open / unverified points

- Which `com.unity.xr.meta-openxr` and AR Foundation versions resolve on Unity 6000.6.5f1: UNVERIFIED.
- Whether Unity's Camera (Passthrough) feature works in a Windows Standalone build (not just Editor Play Mode) over Link: UNVERIFIED. The package's assembly includes WindowsStandalone64 since 2.6.1, but no passthrough statement exists for it.
- Air Link passthrough: UNVERIFIED.
- Exact URP, HDR, post-processing and environment-blend-mode requirements: UNVERIFIED (the "Optimize graphics settings" page was not retrieved).
- Zero rendering cost in the other scene when the OpenXR feature stays project-enabled: UNVERIFIED.
- `ARCameraManager.subsystem` null behaviour and the exact `ARSession.state` seen on Quest: UNVERIFIED.
- Meta XR Core SDK compatibility with Unity 6000.6 and URP 17.6, and OVRCameraRig + XR Origin coexistence: UNVERIFIED.
- Link app menu name for the passthrough toggle differs between Meta pages (Beta vs Developer).
- Several claims were read via search-result summaries, not full-page reads; those are marked "via search".

## Sources

- https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/index.html
- https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/changelog/CHANGELOG.html
- https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/features/camera/passthrough.html
- https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/get-started/scene-setup.html
- https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.7/manual/features/session.html
- https://docs.unity3d.com/Packages/com.unity.xr.meta-openxr@2.5/manual/get-started/link.html
- https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/features/session/arsession.html
- https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.6/manual/features/camera/camera-components.html
- https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.6/manual/index.html
- https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.15/api/UnityEngine.XR.OpenXR.NativeTypes.XrEnvironmentBlendMode.html
- https://docs.unity3d.com/Packages/com.unity.template.mixed-reality@1.1/manual/index.html
- https://issuetracker.unity.com/issues/1264/passthrough-does-not-work-with-meta-openxr-220-and-higher-on-quest-devices
- https://discussions.unity.com/t/passthrough-with-meta-quest-and-openxr/943444
- https://developers.meta.com/horizon/documentation/unity/unity-passthrough-use-over-link/
- https://developers.meta.com/horizon/documentation/unity/unity-link/
- https://developers.meta.com/horizon/documentation/unity/unity-passthrough-gs/
- https://developers.meta.com/horizon/documentation/unity/unity-passthrough-tutorial/
- https://developers.meta.com/horizon/documentation/unity/unity-pt-troubleshooting/
- https://developers.meta.com/vr/documentation/unity/unity-and-openxr-compatibility/
- https://developers.meta.com/vr/documentation/unity/unity-xr-plugin/
- https://developers.meta.com/vr/documentation/unity/unity-project-setup/
- https://developers.meta.com/vr/reference/unity/v205/class_o_v_r_manager/
- https://developers.meta.com/vr/downloads/package/meta-xr-core-sdk/
- https://developers.meta.com/vr/release-notes/
- https://developers.meta.com/horizon/downloads/package/meta-xr-core-sdk/203.0/?view=full_width
- https://developers.meta.com/horizon/support/investigations/4351161795199716/
- https://developers.meta.com/horizon/feedback/vr/investigations/945485838088356/
