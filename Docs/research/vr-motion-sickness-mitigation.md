# Reducing motion sickness in the Storefront (Q-10, issue #187)

## Question

How do shipped VR apps (VRChat and others) and platform vendors reduce motion sickness, and what should the Storefront scene change? Stack: Unity 6000.6.5f1, URP 17.6.0, XRI 3.6.1, OpenXR 1.19.0, meta-openxr 2.7.0, Quest 3 over Quest Link to a Windows PC (D3D11, Multi Pass). The Customer is often a first-time VR user, seated or standing, in the small Storefront. Issue #187 asks about (1) walk speed and vignette strength, (2) teleport fade, vignette or blink, (3) snap turn, (4) a stick acceleration ramp and the fixed 1.6 m eye height.

**Evidence marks used below**

- **[R]** page, patch note or paper fetched and read. Web pages were read through a summarising fetch tool, so short quotes are as that tool returned them. Papers: **[R full]** relevant sections of the extracted PDF text, **[R abs]** abstract only.
- **[S]** seen only as a search snippet, or reported inside another paper. Not confirmed at its owner.
- **[C]** read in our own files (package source, scene or settings YAML).
- **[J]** our judgement, to test on the headset.

`XRI/` below means `Unity/JewelryShop/Library/PackageCache/com.unity.xr.interaction.toolkit@530ce2e6c59e/Runtime/Locomotion/`. `Library/` is not in git; line numbers are for 3.6.1. Scene values are cited by property name, checked on `origin/main` (060c81a) on 2026-12-03; line numbers drift.

## Short answer

1. **Which locomotion the Customer is taught probably matters more than any number.** Meta says to default to teleport and snap turn and let people opt in to sliding ([user preferences](https://developers.meta.com/horizon/design/locomotion-user-preferences/) [R]). Both our sticks are live; teach the **right-stick teleport first**, keep the left-stick walk as the second option. No ADR change.
2. **Walk speed: 1.4 m/s** (source-backed; today 1.5), and A/B test **1.0 m/s** [J].
3. **Vignette strength: keep aperture 0.7, feathering 0.2. It is already strong.** Computed from the shader and mesh, it leaves about 52 degrees fully clear and is black beyond about 66. Published restrictors that helped used 40/60 degrees, or a minimum outer FOV of 80-90. Change the timing only: **ease-in 0.3 s to 0.15 s** [J, between two published values].
4. **Teleport: no vignette needed. Optional blink of 0.1 s out + 0.1 s in** (the value in Valve's SteamVR plugin). The studies found do not show that a fade reduces sickness, so this is polish and orientation, not a fix.
5. **Snap turn: worth testing as an opt-in at 30 degrees.** It helps seated or cabled people, but combining it with a vignette gave no extra benefit in the largest study found (N = 201). Reverses ADR-0015 and ADR-0021, so it is a team decision.
6. **Do not add an acceleration ramp.** XRI has none today, which matches vendor advice: brief acceleration, constant velocity.
7. **1.6 m eye height: keep it for now, fix how it is zeroed.** The zero is where the headset was at startup or at the last recenter. A headset lying on a desk when Play starts gives a wrong height. Add a recenter step before each Customer.
8. **Measure the frame rate before tuning anything else.** PC MSAA is off, and no frame timing for our scene under Multi Pass was found in the repo.
9. **Earlier impressions of the vignette may not count.** Until Multi Pass (2026-12-03) it may have drawn in one eye only (Finding 5.3). The issue and ADRs record no sickness rating taken after the 1.5 m/s + vignette change.

## Findings

### 1. Why it happens (brief)

- **Sensory conflict:** the eyes report self-motion (vection) that the vestibular system does not. Microsoft gives this as the mechanism for virtual locomotion and says unexpected self-motion and non-user-initiated vertical motion should be avoided ([Comfort](https://learn.microsoft.com/en-us/windows/mixed-reality/design/comfort) [R]).
- **Postural instability:** spontaneous sway predicted sickness in a 40-person game study ([Teixeira & Palmisano 2021](https://ro.uow.edu.au/asshpapers/106) [S]). Sway also separated people made sick by teleporting from those made sick by steering ([Clifton & Palmisano 2020](https://doi.org/10.1007/s10055-019-00407-8) [R abs]).
- **Head-pose mismatch:** one 2020 paper argues that HMD sickness comes from differences between the virtual and physical head pose ([Frontiers](https://www.frontiersin.org/articles/10.3389/frvir.2020.587698/full) [S]).
- **Latency:** most latency patterns studied, spikes included, provoke cybersickness ([Stauffert et al. 2020 review](https://doi.org/10.3389/frvir.2020.582204) [R abs]).
- **Vergence-accommodation conflict:** correct focus cues reduced fatigue and discomfort ([Hoffman et al. 2008](https://doi.org/10.1167/8.3.33) [R abs]). This concerns us because a Gem Model and the Loupe View are looked at from close up. Microsoft suggests keeping most content at 1 m or more on immersive headsets, and gives 25 % as an example cap on time spent with near content moving in depth ([Comfort](https://learn.microsoft.com/en-us/windows/mixed-reality/design/comfort) [R]). Meta says objects looked at for long should be at least 0.5 m away and menus about 1 m ([Display](https://developers.meta.com/vr/design/display/) [R]).
- **Who is at risk:** poor IPD fit was the main driver of the sex difference in a rollercoaster study, with motion-sickness history second ([Stanney et al. 2020](https://doi.org/10.3389/frobt.2020.00004) [R abs]). A meta-analysis (55 articles, 3,016 people) found no sex difference, lower scores in samples aged 35+ (thin evidence), and locomotion and exposure time as influences ([Saredakis et al. 2020](https://doi.org/10.3389/fnhum.2020.00096) [R abs]). They disagree on sex; fit and exposure are what we can control.

### 2. Platform guidance

**Meta** (the owner of our headset):

| Topic | What Meta says | Source |
|---|---|---|
| Defaults | "Default to comfort-friendly options (teleport, snap turn)"; slide and smooth turn are opt-in; changeable without a restart | [User preferences](https://developers.meta.com/horizon/design/locomotion-user-preferences/) [R] |
| Speed | Walk about 1.4 m/s (3 mph), run about 2.8 m/s | [Comfort and usability](https://developers.meta.com/horizon/design/locomotion-comfort-usability/) [R] |
| Speed (conflict) | The web SDK page calls 4-6 m/s "reasonable". We follow the design page | [IWSDK slide](https://developers.meta.com/horizon/documentation/iwsdk/concepts/locomotion/slide/) [R] |
| Acceleration | Brief and infrequent; fixed speeds with **instant switching**; instant velocity changes are listed as a technique against vection | [Comfort and usability](https://developers.meta.com/horizon/design/locomotion-comfort-usability/) [R] |
| Steps, axes | Stepped translation (small rapid teleports) and restricted movement axes are alternatives to a free slide | same [R] |
| Vignette | Darken the edges while moving; advanced ones mask only the areas of most motion. No degrees or times | same [R] |
| Vignette level | `comfortAssist` 0-1, with 0.4-0.6 common (web SDK units, not degrees) | [IWSDK slide](https://developers.meta.com/horizon/documentation/iwsdk/concepts/locomotion/slide/) [R] |
| Vignette triggers | Interaction SDK reacts separately to rotation, movement and acceleration, and defines its vignette in degrees | [Locomotion comfort](https://developers.meta.com/vr/documentation/unity/unity-isdk-locomotion-comfort/) [R] |
| Independent visual background (rest frame) | Moves only with the head; needs careful implementation | [Best practices](https://developers.meta.com/horizon/design/locomotion-best-practices/), [Comfort and usability](https://developers.meta.com/horizon/design/locomotion-comfort-usability/) [R] |
| Turning | Snap 30, 45 or 90 degrees, may disorient; smooth is opt-in. Turn assistance is especially useful in a non-rotating chair or when cabled to a PC (our Quest Link case) | [User preferences](https://developers.meta.com/horizon/design/locomotion-user-preferences/) [R] |
| Teleport | "the comfort option"; a dash should be rapid at constant speed; sound, blinks and warps against disorientation | same, and [Comfort and usability](https://developers.meta.com/horizon/design/locomotion-comfort-usability/) [R] |
| Fade length | Not stated on any page read | gap |
| Black edges | A research post argues a black edge gives the brain no stable environment and shows a static periphery as better | [Research blog](https://developers.meta.com/horizon/blog/research-into-comfortable-locomotion/) [R] |
| Head or hand direction | No definitive answer; let users choose. "Initial head-relative" locks the direction when the stick is first pushed | [User preferences](https://developers.meta.com/horizon/design/locomotion-user-preferences/) [R] |
| Seated, height | Support seated; default camera height to the **reported player height**, customisable; not device elevation from the floor alone | [Comfort and usability](https://developers.meta.com/horizon/design/locomotion-comfort-usability/) [R] |
| Camera | Stable elevation; soft collisions (slow down before stopping); no erratic shake | same, and [Content guidelines](https://developers.meta.com/horizon/resources/publish-content-consider/) [R] |
| Comfort rating | "Comfortable" generally avoids camera and player motion; "Moderate" has more; "Intense" usually has first-person camera motion, acceleration or significant movement | [App policies 5.1](https://developers.meta.com/horizon/policy/app-policies/) [R] |
| Frame rate | Quest 72 fps; the Rift-era PC check is 90 fps (Rift S 80) | [Common VRC failures](https://developers.meta.com/horizon/resources/publish-common-vrc-failures/) [R]; another Rift page marks it "should" [S] |
| Health | Stop on discomfort, do not resume until it is gone; example 30 min use then a 15 min break; start with Comfortable content; set the lens wheel | [Quest 3 health and safety](https://www.meta.com/legal/quest/health-and-safety-warnings/quest-3/) [S] (the page did not load in full) |

By these definitions the left-stick walk puts the Storefront at Moderate or above, and teleport only would be nearer Comfortable [J].

**Others**

- **Valve SteamVR plugin:** `teleportFadeTime = 0.1` s: fade to black, move, fade back ([Teleport.cs](https://raw.githubusercontent.com/ValveSoftware/steamvr_unity_plugin/master/Assets/SteamVR/InteractionSystem/Teleport/Scripts/Teleport.cs) [R]). Snap turn: 90 degrees, `fadeTime` 0.1 s, 0.4 s between turns ([SnapTurn.cs](https://raw.githubusercontent.com/ValveSoftware/steamvr_unity_plugin/master/Assets/SteamVR/InteractionSystem/SnapTurn/SnapTurn.cs) [R]).
- **Google:** constant velocity is "far more comfortable than acceleration in VR"; instantaneous turns of about 10-20 degrees feel comfortable; fade the tunnel in and out ([Daydream Labs](https://blog.google/products/google-ar-vr/daydream-labs-locomotion-vr/) [R]). Tunnel narrower for rotation than for translation, over a fixed high-contrast background, at constant velocity ([Tunneling](https://developers.google.com/vr/elements/tunneling) [R]).
- **Microsoft:** "blink" = rapid (100 m/s) move while quickly fading out, then fade in; do not lock a HUD rigidly to the head; at least 60 fps, higher where the device supports it ([Comfort](https://learn.microsoft.com/en-us/windows/mixed-reality/design/comfort) [R]).
- **OpenXR:** LOCAL is world-locked and gravity-aligned, its origin "either the initial position at application launch or some other calibrated zero position"; LOCAL_FLOOR puts it on the estimated floor ([XrReferenceSpaceType](https://registry.khronos.org/OpenXR/specs/1.1/man/html/XrReferenceSpaceType.html) [R]). No comfort rules found there.
- **Unity:** offers the vignette, snap turn and delay fields (Finding 5). No numeric comfort guidance found.
- **Sony, Pico:** no first-party developer comfort numbers found in one search.

### 3. What shipped apps do

"not found" means not found in a first-party source, not that the app lacks it.

| App | Movement | Turning | Comfort effect | Other | Source |
|---|---|---|---|---|---|
| **VRChat** | Stick walk; **Holoport** option (third-person locomotion). World defaults: walk 2, strafe 2, run 4 | **Comfort Turning** (snap) on/off; Third Person Rotation option | **Locomotion Tunneling None / Low / High** (added in 2022.1.1 as Light / Strong) | Personal Space hides near avatars, off by default for new users since 2026.4.1. User real height setting; Measure Height not usable seated | [Settings wiki](https://wiki.vrchat.com/wiki/Settings) [R, community-edited]; [2022.1.1](https://docs.vrchat.com/docs/vrchat-202211), [player forces](https://creators.vrchat.com/worlds/udon/players/player-forces), [2026.4.1](https://docs.vrchat.com/docs/vrchat-202641) [R] |
| **Half-Life: Alyx** | Blink (screen goes black, move, fade up), Shift (rapid move, no black), Continuous | Snap, Continuous with speed, or controller turning off (Update 1.1) | Body and footstep audio after a teleport | Keeps each player's real height; Height Adjust options (1.2) | [Locomotion Deep-Dive](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/2978509755361315575), [1.1](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/2984138620239499327), [1.2](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/2984138620253310030) [R via Steam's news API] |
| **Rec Room** | Teleport (slide or fade to black); thumbstick walk is a setting that warns about sickness | not found | Comfort Options: blinders; a Teleport slider | Pages about 3 years old | [VR movement options](https://recroom.zendesk.com/hc/en-us/articles/4533103771927-VR-Movement-Options) [S] |
| **Horizon Worlds** | Toggle Teleport / Slide | Rotation angle setting | not found | | [Move my avatar](https://www.meta.com/help/quest/articles/horizon/explore-horizon-worlds/move-my-avatar-horizon/) [S] |
| **Resident Evil 4 (Quest)** | Smooth stick **default**, strafing added; teleport with quick fade out and in | not found | "a wide array of comfort options for first-time players" | Stand or sit [S]; camera-cut puzzles made real time | [Developer post](https://developers.meta.com/vr/blog/rebuilding-resident-evil-4-what-it-took-to-bring-capcoms-classic-to-oculus-quest-2/) [R] |
| **Resident Evil Village (PS VR2)** | not found | Smooth Turn carries a discomfort warning | Defaults set to lessen discomfort | Sit or stand; stop at once if uncomfortable | [Capcom manual](https://game.capcom.com/manual/village/en/ps5/page/14/11) [S] |
| **Walking Dead: S&S** | Smooth | Snap or smooth | not found | Seated or standing | Steam forum only [S] |
| **No Man's Sky** | Teleport exists | not found | Vignette **strength** option (4.1) | White flashes can become fades to black [S] | [Fractal update](https://www.nomanssky.com/fractal-update/) [R] |
| **Google Earth VR** | Virtual travel | not found | Comfort Mode: cropped view plus a stable grid in the periphery | | [Daydream Labs](https://blog.google/products/google-ar-vr/daydream-labs-locomotion-vr/) [R for the technique, S for the app name] |
| **Job / Vacation Simulator** | Room-sized layouts, then zone teleport in Vacation Simulator | Avoids spinning [S] | Rule: "Don't make people sick!" | Several room layouts | [Owlchemy case study](https://developers.meta.com/vr/blog/owlchemy-labs-case-study-lessons-learned-from-job-to-vacation/) [R] |
| **Beat Saber** | not found | not found | Store rating Comfortable | | [Store page](https://www.meta.com/experiences/beat-saber/2448060205267927/) [S] |
| **Bigscreen** | UNVERIFIED: no first-party source found | | | | |

Patterns: (a) most sourced apps give a **choice**, not one value; (b) a stepped or sliding vignette setting recurs; (c) teleport fades are common and described as quick; (d) Valve uses body audio deliberately; (e) smooth-by-default has shipped with teleport as an option (RE4), so smooth walking is not wrong in itself. VRChat's defaults for new accounts were **not** found; 2023.2.2 only says locomotion and tunneling went "back to their original defaults" ([notes](https://docs.vrchat.com/docs/vrchat-202322) [R]).

### 4. Evidence from studies

| Topic | Study | Result | For us |
|---|---|---|---|
| FOV restriction | [Fernandes & Feiner 2016](https://doi.org/10.1109/3dui.2016.7460053) ([PDF](http://www.cs.columbia.edu/2016/combating-vr-sickness/images/combating-vr-sickness.pdf)) [R full], N = 30, seated, gamepad, **max 1.5 m/s** (our speed) | Minimum outer FOV 80 or 90 degrees, soft edge (inner/outer 36/80 and 43/90). First session: relative discomfort **not** significant after Bonferroni. Unrestricted first vs restricted second session: p = .003, but order effects. 80 vs 90: no difference. 15 of 30 noticed no FOV change. No presence loss | Weaker than its abstract. Softer than ours |
| FOV restriction | [Teixeira & Palmisano 2021](https://ro.uow.edu.au/asshpapers/106) [S], N = 40, commercial game | Significantly reduced sickness | Supports |
| FOV restriction, sex | [CHI 2019](https://doi.org/10.1145/3290605.3300584) [R abs] | Helped both sexes; no navigation cost found | Supports |
| FOV + snap turn | [TVCG 2024](https://doi.org/10.1109/tvcg.2024.3470214) ([manuscript](https://par.nsf.gov/servlets/purl/10591601)) [R full], **N = 201** between subjects, Quest 2, up to 20 min | Restrictor: horizontal only, clear 40, black beyond 60 degrees, full in about 100 ms, translation only. Snap 22.5 degrees with a brief black, compared with smooth 180 deg/s. Discomfort vs none: FOV p = .013, partial eta squared .058; snap p < .001, .183. **Both together: no better than either; on SSQ not different from none (p = .143)** | Largest controlled study found. Do not stack blindly |
| FOV restriction, null | [Peripheral Teleportation 2025](https://arxiv.org/html/2502.15227) [R], N = 90, up to 3 m/s | Black restrictor (radius 55/60, so 110/120 across) = no restrictor on every measure; a stable rest-frame periphery helped | A very wide black vignette may do nothing; rest frames look promising |
| Ground-visible vignette | [Don't Block the Ground 2021](https://doi.org/10.1145/3485279.3485284) ([PDF](https://par.nsf.gov/servlets/purl/10343217)) [R full], headset owners at home, 1.5 m passages, physical turning | Leaving the floor visible beat no restrictor (p = .04); the **symmetric** one did not. Visibility rating: symmetric median 1, none 6 (of 7). SSQ at floor | XRI's vignette is symmetric |
| Methods compared, null | [Racing game 2021](https://doi.org/10.1145/3451255) [R abs], N = 32 | FOV reduction, blur and rest frame: no significant differences | Effects depend on context |
| Rest frame | [Cao et al. 2018](https://doi.org/10.1109/VR.2018.8446210) [S]: static helped, dynamic did not. [2025 opacity study](https://doi.org/10.1007/s10055-025-01116-1) [R abs], N = 18 and 12: opacity 0.4 and density 0.4 helped | Small samples | Virtual nose: no primary source read, UNVERIFIED |
| Snap vs smooth turn | [Farmani & Teather 2020](https://www.csit.carleton.ca/~rteather/pdfs/VR_2020_cybersickness.pdf) [R full], N = 28, seated, mouse | SSQ down about 40 %. Step 22.5 degrees; larger steps felt disorienting in piloting (both as reported by the N = 201 paper) | Supports small steps |
| Snap vs smooth turn | [Sargunam & Ragan 2018](https://doi.org/10.1145/3191801.3191815) [R abs] | Discrete turning better on sickness than FOV reduction; no orientation difference found | Supports |
| Snap vs smooth, null | 5 min, 30-degree study, reference [23] in the N = 201 paper [S] | No difference | Short exposure |
| Step vs smooth walking | Farmani & Teather 2020 [R full], N = 20 | Translation snapping cut SSQ 47 % (abstract: 50 %) | Changes the feel a lot |
| Teleport vs steering | [Langbehn et al. 2018](https://doi.org/10.1145/3234253.3234291) [R abs]: joystick sicker. [Clifton & Palmisano 2020](https://doi.org/10.1007/s10055-019-00407-8) [R abs], N = 25: steering sicker on average **but 9 of 25 worse when teleporting**. [Mobile VR 2026 preprint](https://arxiv.org/html/2609.30620) [R], N = 28: no difference | Teleport usually better, not always | Keep both |
| Seated vs standing | Clifton & Palmisano [R abs] | Sickness not altered; presence higher standing | Seat for safety |
| Teleport transition | [Rahimi et al. 2018](https://doi.org/10.1109/tvcg.2018.2884468) [R abs]: animated moves best for awareness, worst for sickness. [Dash 2018](https://doi.org/10.20380/gi2018.22) [R abs], N = 16: no sickness difference from teleport, better path integration | Slow animation is the bad option | Finding 7 |
| Speed | [So, Lo & Ho 2001](https://doi.org/10.1518/001872001775898223) [R abs], N = 96 | Nausea and vection ratings rise from 3 to 10 m/s, then level off; among SSQ scores only oculomotor moved | Our range is **below** what was tested |
| Speed near walls | [Chardonnet et al. 2021](https://hal.science/hal-03336919v1/file/LISPEN_VIRE_2021_CHARDONNET.pdf) [R full, parts] | Same speed seemed sicker close to a wall; suggests slowing near obstacles | Small shop: test 1.0 m/s |
| Acceleration ramp, strafing | No controlled study found | gap | Vendor advice only |
| Head vs hand steering | Mobile VR 2026 [R] | No sickness difference; hand steering gave more presence | No change |
| Frame rate | [Wang et al. 2023](https://doi.org/10.1109/tvcg.2023.3247057) ([PDF](https://gwern.net/doc/technology/virtual-reality/2023-wang-6.pdf)) [R full, parts], N = 32; objects fly at the user, no locomotion described | SSQ total median 11.2 at 120 fps vs 31.8 at 60 (p = .005); in the second task 180 vs 60. **No 90 vs 120 difference reported in the parts read** | Avoid 60; 120 over 90 unproven |
| IPD | Stanney et al. 2020 [R abs] | Misfit drove sickness and slow recovery | Set the lens wheel each time |
| Airflow | [D'Amour et al. 2017](https://doi.org/10.1007/s00221-017-5009-1) [R abs], N = 82, 15 min bicycle video | Airflow helped, seat vibration did not | Cheap: a fan |
| Adaptation | [Palmisano & Constable 2022](https://doi.org/10.1007/s10055-022-00634-6) [R abs] | Two 15 min exposures on consecutive days cut sickness in that game only | Our testers adapt; Customers do not |
| Duration | Clifton & Palmisano [R abs], Teixeira & Palmisano [S] | Sickness rose through the session | Keep it short |
| Measures | SSQ ([Kennedy 1993](https://doi.org/10.1207/s15327108ijap0303_3) [R abs]); FMS 0-20 spoken ([Keshavarz & Hecht 2011](https://doi.org/10.1177/0018720811403736) [R abs], N = 126, r = .785 with SSQ); VRSQ, 9 items ([Kim 2018](https://doi.org/10.1016/j.apergo.2017.12.016) [S]) | 0-10 every 4 min used in the N = 201 study [R full] | Use 0-10 |

### 5. XRI 3.6.1: exactly what delivers what

**5.1 Walk.** `ContinuousMoveProvider.ComputeDesiredMove` clamps the stick vector and multiplies it by `m_MoveSpeed * deltaTime` (`XRI/Movement/ContinuousMoveProvider.cs:250`, `:277`, `:302`). On the ground the velocity is the raw input (`:258-259`); the only smoothing is in-air control (`:262`). So **there is no acceleration or deceleration**; partial tilt gives partial speed. [C]

- Speed `m_MoveSpeed` (`:20`, package default 1, rig prefab 2.5, scene 1.5 in `Storefront.unity`). Strafe toggle `m_EnableStrafe` (`:44`).
- Direction: `m_ForwardSource` (`:68`), but the Starter Assets `DynamicMoveProvider` replaces it in Awake (`DynamicMoveProvider.cs:111`) and reads Head Relative or Hand Relative per hand every frame (`:135-149`). Turning the head while walking therefore curves the path. "Initial head-relative" needs custom code.
- A ramp or fixed-speed step needs a subclass overriding `protected virtual ComputeDesiredMove` (`:238`). The deadzone is the Input System `StickDeadzone` processor on the Move binding.
- Walls: stick walking goes through the `CharacterController` (`XRBodyTransformations.cs:61-67`, `CharacterControllerBodyManipulator.cs:60-78`), prefab radius 0.1 m, near clip 0.01 m. A wall stops the walk at once (no soft collision). A real step of the head is not blocked, so the head can enter geometry; no push-back was found.
- Gravity: the walk locks `GravityProvider` on while moving (`:187`); grounded height changes follow the CharacterController. No head bob in this path. Grab Move and Jump are separate sample features, not part of this question.

**5.2 Vignette.** `TunnelingVignetteController` reads each listed provider's state every frame (`Comfort/TunnelingVignetteController.cs:579-592`), eases **linearly in aperture** (`:618-634`), and lets the smallest aperture win (`:728-744`). Defaults 0.7 / 0.2 / 0.3 / 0.3 (`:177-192`), the same as ours. The mask is symmetric; `apertureVerticalPosition` only shifts the mesh up or down by at most 0.2 (`:167-172`, `:773-780`).

- **Gotcha:** the scene sets `m_OverrideParameters` for the walk provider but not `m_OverrideDefaultParameters` (`Storefront.unity`). `vignetteParameters` then returns null (`:383`) and the **Default Parameters** are used (`:604`). Both hold the same values today, so nothing looks wrong, but **editing the per-provider values alone would do nothing.** Tick Override Default Parameters, or edit the defaults. Inferred from YAML; confirm in the Inspector.
- **Aperture in degrees (computed from [C]):** alpha starts at `alphaMin = 0.5 - sqrt(0.25 - 0.25 a^2)` in mesh V and reaches black `feather^2` later (`TunnelingVignette.shader:68-69`). In the hemisphere FBX, V is linear in angle (0.25 = 45 degrees). So clear half-angle = 180 x alphaMin and fade width = 180 x feather^2. Each eye sits about 3 cm off the center of a sphere with a 0.5 m radius, so allow a few degrees.

| Aperture / feathering | Fully clear (degrees across) | Black beyond |
|---|---|---|
| **0.7 / 0.2 (now)** | **52** | **66** |
| 0.7 / 0.3 | 52 | 84 |
| 0.65 / 0.35 | 43 | 87 (close to Fernandes 43/90) |
| 0.75 / 0.2 | 61 | 75 |
| 0.8 / 0.2 | 72 | 86 |
| 0.6 / 0.2 | 36 | 50 |
| N = 201 study (horizontal only) | 40 | 60 |
| Peripheral Teleportation and [Wu 2022](https://par.nsf.gov/servlets/purl/10470533) | 110 | 120 |

- Aperture 0.7 already sits among restrictors that helped. Nothing read supports going smaller, and that costs sight of the Display Cases.
- Ease-in 0.3 s lags an **instant** velocity change. N = 201 closed in about 0.1 s; Wu 2022 used 0.25 s [R full, parts]. Fernandes did the opposite and eased slowly so people would not notice.
- `easeOutDelayTime` (`:97`) stops flicker when the Customer taps the stick.

**5.3 Was the vignette in both eyes?** ADR-0015 (2026-12-03) says that before Multi Pass every shader using `UnityCG.cginc` drew in the **left eye only**. The vignette material uses `TunnelingVignette.shader`, which includes `UnityCG.cginc` [C]. If it behaved like the rest, the vignette was one-eyed from 2026-11-18 to 2026-12-03. This is an inference, not a test. Re-test any conclusion about the vignette from that period.

**5.4 Snap turn.** `SnapTurnProvider`: `m_TurnAmount` 45 (`Turning/SnapTurnProvider.cs:21`), `m_DebounceTime` 0.5 s (`:33`), `m_DelayTime` 0 (`:71`). A held stick repeats after each debounce (`:147-158`). Stick down gives 180 degrees if `m_EnableTurnAround` is on (`:58`, `:203`); the prefab has it **on**, so turn it off. No built-in fade.

- In our scene the Snap Turn and Continuous Turn components are disabled (`m_Enabled` 0 in `Storefront.unity`). The Right Controller has `m_SmoothMotionEnabled` 0, so `ControllerInputActionManager.cs:467` already enables the Snap Turn **action**. Enabling snap turn is a component checkbox plus settings; the bindings exist in `Shortcuts.inputactions` (ADR-0028).
- Teleport Mode uses the stick's north sector, Snap Turn east and west [C]. The right Hand Menu uses the same stick (ADR-0026); its teleport gate would need to cover snap turn too (small code).

**5.5 Teleport.** `TeleportationProvider.m_DelayTime` is 0 (`Teleportation/TeleportationProvider.cs:27`). With a delay the state is Preparing first (`:82-87`), and Preparing counts as active (`LocomotionState.cs:66-68`), so a bound vignette can close **before** the move. With delay 0 the provider is active for about one frame, so the jump shows before the view closes; `Ease In Time Lock` only lets the vignette finish afterwards. The delay is **shared** with the left-stick warp (`WarpToStartBehaviour.cs:16`, `:59`).

- Blink without code: add this provider to the vignette list with its override ticked: aperture 0, feathering 0, ease-in 0.1, ease-in lock on, ease-out 0.1, plus `delayTime` 0.1. This is an iris, not an alpha fade, and it also applies to the warp. A true fade is a small script.
- Orientation: the teleport targets have `m_MatchOrientation` 0 and `m_MatchDirectionalInput` 0 (`Storefront.unity`), so the stick does not steer the arrival heading.

**5.6 Origin.** `m_RequestedTrackingOriginMode` 1 = Device, offset 1.6 (`Storefront.unity`). In Device mode `XROrigin` puts the 1.6 m on the camera offset (`XROrigin.cs:234-236`) and calls `TryRecenter()` when the mode is set up (`:355-358`). Eye height is 1.6 m plus the head's movement since that zero pose, so a headset put on **after** Play started from a desk reads too high. [C, behaviour over Link to confirm]

**5.7 Corrections to [vr-warp-to-start-point.md](vr-warp-to-start-point.md)** (checked against 3.6.1 source; that file is not edited here).

- The package source **is** readable locally in `Library/PackageCache`.
- `QueueTeleportRequest` **always returns true** (`TeleportationProvider.cs:47-52`); a second request replaces the first. Retry-on-false never triggers.
- `XRCameraForwardXZAlignment` is yaw only, about the camera (`XRBodyTransformations.cs:143-151`).
- Teleport writes the origin position directly, not through the `CharacterController` (`:83-87`), so a start point inside geometry is not corrected.
- Prefab line 800 is the Snap Turn delay; 1102 is the Teleportation delay.
- The Meta "fade to black" quote was confirmed on the page, and it concerns the **periphery**, not a full-view teleport blink.

| Mitigation | Field or component | Code? |
|---|---|---|
| Slower walk, no strafe | `DynamicMoveProvider` Move Speed, Enable Strafe | no |
| Vignette shape and timing | `TunnelingVignetteController` | no |
| Teleport iris blink | Teleport `delayTime` + vignette entry | no |
| Teleport or scene alpha fade | none | small |
| Snap turn | `SnapTurnProvider` | small (Hand Menu gate) |
| Ramp or fixed-speed steps | none | small subclass |
| In-app vignette Off / Low / High | none | small |
| Floor-visible or rest-frame periphery | none | larger (shader) |
| Recenter per Customer | Meta button, or `XRInputSubsystem.TryRecenter` | no, or small |

### 6. Technical causes in our stack

| Suspect | What is known | Do |
|---|---|---|
| Dropped frames | Multi Pass costs more CPU and GPU (ADR-0015). Not measured | Measure first |
| Refresh rate | Link app offers 72, 80, 90, 120 Hz ([Link help](https://www.meta.com/help/quest/articles/headsets-and-accessories/oculus-link/link-performance-preferences/) [S]). Our scripts set no target rate; vSync 0 in all quality levels [C] | Highest rate that holds with headroom; a steady 90 beats an unstable 120 [J] |
| ASW | On Rift the runtime drops to half rate and synthesises frames, on by default, better at linear motion ([ASW](https://developers.meta.com/vr/documentation/native/pc/asynchronous-spacewarp/) [R]). Behaviour over Link today UNVERIFIED | Disable while profiling |
| Air Link insurance | Off by default, not supported at 120 Hz in that release ([AFI](https://developers.meta.com/horizon/blog/air-link-framerate-insurance-afi/) [R], old) | Use the cable |
| Application SpaceWarp, foveation | SpaceWarp feature entry is Android only and disabled; foveation disabled on Standalone and Android [C] | Nothing for Link |
| Latency setting | `m_latencyOptimization` 0 = PrioritizeRendering (OpenXR `OpenXRRenderSettings.cs:59-73`) [C] | Leave |
| Aliasing shimmer | PC_RPAsset MSAA off, camera anti-aliasing off; HDR, Depth Texture and Opaque Texture on; 4 shadow cascades [C]. Meta generally recommends **4x** ([best practices](https://developers.meta.com/vr/documentation/unity/unity-best-practices-intro/) [R]). Unity's page for untethered devices says 2x and turns off HDR and both textures ([page](https://docs.unity.com/en-us/engine/6000.6/manual/xr/graphics/untethered-device-optimization) [R]); that is mobile advice | Test 4x on PC with the HUD open. MSAA does not remove specular sparkle on Gem Models. Find what uses the opaque texture before disabling it |
| Android | Mobile asset: MSAA off, HDR on, scale 0.8 [C] | Not the demo path |
| Scene loads | AR / Game Mode switch calls synchronous `SceneManager.LoadScene` (`RightHandMenuBehaviour.cs:135`) [C] | Fade out, load, fade in [J] |
| Head-locked UI | Microsoft advises against rigid head-locking [R] | Keep panels world- or Controller-anchored |
| IPD and fit | Manual lens wheel | Set per Customer |
| Wrong zero height | 5.6 | Recenter |

**How to measure (no code).** Link Performance HUD in the Oculus Debug Tool: Performance Summary shows headroom, motion-to-photon latency and dropped app and compositor frames; Application Render Timing shows missed submits; ASW Stats shows ASW status ([HUD](https://developers.meta.com/horizon/documentation/native/pc/dg-hud/) [R]). Unity Profiler for the cause. OVR Metrics Tool is documented for Android apps on the headset ([docs](https://developers.meta.com/horizon/documentation/native/android/ts-ovrmetricstool/) [S]); use it for a standalone APK. Measure a **build** as well as Play Mode, through: walking, Staff Call with the Staff Avatar, Loupe View, Checkout, mode switch.

### 7. Teleport comfort: the numbers that exist

| Source | Value |
|---|---|
| Valve SteamVR plugin | 0.1 s out, 0.1 s in, black [R] |
| [arXiv 2406.19895](https://arxiv.org/html/2406.19895v1) pre-study, N = 9, self-adjusted | mean 0.31 s, median 0.30, range 0.1-0.7; 3 of 9 preferred **no fade** [R] |
| Rahimi et al., instant vs 1.5 s fade, as reported by [arXiv 2609.32975](https://arxiv.org/html/2609.32975v1) | no difference in sickness or preference [S] |
| Dash vs instant, N = 16 | no sickness difference, better sense of distance [R abs] |
| Microsoft blink | 100 m/s move while fading [R] |
| Alyx blink and shift | described, no times given [R] |
| Meta | no times found |

Instant, short fade and fast dash all look acceptable for sickness; slow animated moves are the poor choice. A blink's value is hiding the hard cut. Keep the Customer's heading, keep the arc Floor-only, and add a soft landing sound [J; Valve and Meta both recommend sound].

### 8. Demo and operational measures

- **Session:** about 5 minutes per Customer [J], well inside Meta's 30 min example [S].
- **Seat:** swivel chair without armrests, so real turning is easy and nobody falls. One study found no sickness difference between seated and standing [R abs], so this is for safety and the cable.
- **Fit:** lens wheel until text is sharp, strap level, spacer for glasses.
- **Recenter** once the headset is on and the Customer is in the final pose (hold the Meta button).
- **Fan** from the front (D'Amour 2017, not an HMD walking study).
- **Briefing:** "Push the right stick and let go to jump. Use your real head to look around. Tell us as soon as you feel odd; you can stop any time."
- **Stop rule:** headset off at the first discomfort, and do not resume until it is gone [S Meta]. Ask about motion-sickness history first; offer the PC screen view instead.
- **Never** move the Customer's view from Staff input or scripts (Microsoft: unexpected self-motion is the problem [R]).

## Answers to issue #187 (candidate values, to tune on the headset)

| Open point | Answer and starting value | Basis |
|---|---|---|
| **Walk speed** | **1.4 m/s** (from 1.5). Test 1.0. Never above 1.5 | 1.4 source-backed (Meta). 1.0 and the cap: judgement |
| **Vignette strength** | Keep **0.7 / 0.2**. Test alternative **0.65 / 0.35** (softer, like Fernandes) | Degrees computed; ranges source-backed. Choice: judgement |
| **Vignette ease time** | Ease-in **0.15 s**, ease-out **0.25 s**, ease-out delay **0.1 s** (now 0.3 / 0.3 / 0). Lock off | Published values 0.1 and 0.25; 0.15 and the delay: judgement |
| **Teleport fade, vignette, blink** | **Instant** by default, no vignette. Optional **0.1 s + 0.1 s black blink** if Customers find the cut harsh. Applies to the warp too | 0.1 source-backed (Valve). "Not needed for sickness": studies, small |
| **Snap turn** | **Off by default for now; test as opt-in**: 30 degrees, debounce 0.4 s, Turn Around off, no extra vignette | 30 source-backed (Meta), 0.4 (Valve plugin). Default-off: judgement |
| **Acceleration ramp** | **None** | Source-backed (Meta, Google); no controlled study found |
| **Fixed 1.6 m height** | **Keep Device 1.6 m**, plus recenter per Customer. Test Floor for standing use | Meta and Valve prefer the player's own height, so this goes against guidance; no study linking it to sickness found. Judgement |

The studies compare snap turn with **smooth stick turning**. Our baseline is real head turning, which none of them test against, so their benefit does not carry over directly.

## Recommendation: ranked changes

| # | What | Current | Proposed | Why and source | Evidence | Effort | Pen |
|---|---|---|---|---|---|---|---|
| 1 | Frames and drops over Link | unmeasured | HUD + Profiler, 5 scenarios | Latency provokes sickness (Stauffert); 90 fps check (Meta) | Strong in general; our state unknown | none | Human (headset) |
| 2 | Recenter and lens wheel per Customer | startup pose | Demo script step | Stanney; OpenXR LOCAL; 5.6 | Moderate | none | Human |
| 3 | Teach teleport first | no default | Briefing | Meta; Langbehn | Moderate; 9 of 25 opposite | none | Human |
| 4 | Vignette check: both eyes, override flag | unknown, unset | Check each eye; tick Override | 5.2, 5.3 | Code fact + inference | Inspector only | Editor |
| 5 | Vignette easing | 0.3 / 0.3 / 0 | 0.15 / 0.25 / 0.1 | N = 201; Wu 2022 | Indirect | Inspector only | Editor |
| 6 | Walk speed | 1.5 | 1.4; test 1.0 | Meta; Chardonnet | Weak for so small a step | Inspector only | Editor |
| 7 | Fan, swivel chair, 5 min, stop rule | none written | Demo script | D'Amour; Meta | Moderate (fan) | none | Human |
| 8 | MSAA on PC | off | 4x, re-measure | Meta | Good for clarity, none read for sickness | Inspector only | Editor |
| 9 | Snap turn opt-in | off | 30 degrees, gated by Hand Menu | Meta; N = 201 | Good vs smooth turn; no gain combined | Inspector + small code | Editor + code |
| 10 | Teleport blink | hard cut | 0.1 + 0.1 s | Valve | Weak for sickness | Inspector only (iris) or small code (fade) | Editor or code |
| 11 | Mode-switch fade | synchronous load | Fade out, load, fade in | Finding 6 | Judgement | small code | Code |
| 12 | Vignette Off / Low / High | fixed | Setting | VRChat, No Man's Sky | Convention | small code | Code |
| 13 | Landing and footstep sound | not checked | Quiet sounds | Valve, Meta | Convention | small code | Code |
| 14 | Floor-visible or rest-frame vignette | symmetric black | Custom shader | Wu 2021; Peripheral Teleportation | Promising, few studies | larger | Code |
| no | Ramp, smooth turn, smaller aperture, translation snapping | | not proposed | no support, or changes the feel | | | |

**ADR conflicts (team decisions):**

- **#9** reverses "no snap turn" in [ADR-0015](../adr/0015-storefront-headset-locomotion.md) and [ADR-0021](../adr/0021-two-controllers-in-the-storefront.md). Meta's point about users cabled to a PC (Quest Link) is the main argument for it. It shares the stick with the Hand Menu ([ADR-0026](../adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md)).
- **#10** as an iris reverses ADR-0021's "Teleport has no Tunneling Vignette". A separate fade does not, but its delay also reaches the warp of ADR-0026.
- **#5 and #6** amend values written in ADR-0015 (ease-in 0.3 s, 1.5 m/s).
- **Floor origin**, if the test favours it, reverses ADR-0015's Device origin. Not proposed now.
- #1-#4, #7, #8, #11 and #13 conflict with none. Any new binding for #12 belongs in the Shortcut Config ([ADR-0028](../adr/0028-single-shortcut-config.md)).

Suggested order: 1-4, then the A/B test, then decide 5, 6, 9 and 10.

## Headset A/B protocol

A small team test to choose values, not a study. With 6-8 people only large effects show. All thresholds here are our judgement.

- **Rating:** 0 (none) to 10 (must stop), spoken every minute (the N = 201 study used every 4; our runs are 2 min). After each run: dizziness 0-10, eye strain 0-10, "would you keep using it?" yes/no. VRSQ before the first and after the last run if time allows; take the scoring from the original paper.
- **People:** at least half first-time VR users, not adapted team members. Ask about motion-sickness history. Do not start above 1. Anyone may stop at any time.
- **Setup:** same PC, cable and Windows build; fixed refresh (90); ASW off; Performance HUD noted; lens wheel and recenter each time. Discard a run with visible frame drops.
- **Route (2 min):** start point, Display Case, round the Storefront, Checkout Counter, back, with two stops and one 180-degree look.

| Condition | Move | Vignette (aperture / feathering; ease in / out / delay) | Turning |
|---|---|---|---|
| A (today) | walk 1.5 | 0.7 / 0.2; 0.3 / 0.3 / 0 | real head |
| B | walk 1.4 | 0.7 / 0.2; 0.15 / 0.25 / 0.1 | real head |
| C | walk 1.0 | as B | real head |
| D | teleport only, instant | none | real head |
| E (later day) | walk 1.4 | 0.65 / 0.35; as B | real head |
| F (later day) | walk 1.4 | as B | real head + snap 30 |

- **Order:** Latin square over people (ABDC, BCAD, CDBA, DACB), two runs per person per day, so a full row takes two days. First-time users do one day only: the first two conditions of their row. At least 15 min rest and back to 0-1 between runs. Compare **first runs** between people as well.
- **B changes two things at once** (speed and easing). That is fine for "is the package better"; run 1.4 with the old easing if you need to know which.
- **Blink:** separate paired preference test, instant vs 0.1 + 0.1, same people.
- **Height:** separate paired test, Device 1.6 vs Floor, standing. Ask "does your height feel right?".
- **Stop rule:** a rating of 4, or a rise of 3, or the person asks: headset off, sit, water, no more that day. Two people stopping pauses that condition.
- **Decide:** lowest mean peak rating; ties go to the simpler setting; ignore mean differences under 1 point.
- **Afterwards:** file a `bug` or `enhancement` + `area:unity` ticket with the chosen values, as #187 asks.
- **Record** person code, order, condition, ratings, drops, seated or standing, in issue #187.

## Unverified and gaps

1. No measured frame rate, latency or drops for our scene. Finding 6 is from settings.
2. Degrees for the vignette are computed, not seen. Check with a marker at a known angle. Quest 3 FOV was not taken from a Meta page.
3. One-eyed vignette (5.3) and override flag (5.2) are inferred; check in the Editor and headset.
4. No study found on a stick ramp, strafing, or fixed eye height against sickness, or on speeds of 1-2.5 m/s. The frame-rate study has no locomotion.
5. Meta: no fade or blink length found. Meta's health page, comfort-rating help, Link help and Horizon Worlds help, plus Rec Room and Capcom pages, were blocked or truncated: snippet only. The Meta VRC list was not read in full; only the common-failures page was.
6. VRChat: defaults for tunneling, Comfort Turning, snap angle, Holoport; seated mode; camera behaviour: not found. The help center blocked fetching.
7. Thin first-party evidence for Walking Dead: S&S, Beat Saber, Bigscreen, Horizon Worlds, RE Village.
8. ASW behaviour in the current Link app, and what a Meta-button recenter does to Device height over Link: test.
9. Read only as snippets: Teixeira & Palmisano, Cao et al., VRSQ, the Frontiers head-pose paper. Virtual nose, steering direction and adaptation deserve fuller reading if they become decisions.
10. Sony and Pico: nothing usable found. The Teleop scene was not studied; frame rate, lens wheel, recenter and scene-load points apply there too.

## Sources

Web sources are linked beside each claim. Project files (read-only), under `Unity/JewelryShop/`: `Assets/Scenes/Storefront.unity`; `Assets/Settings/PC_RPAsset.asset` and `Mobile_RPAsset.asset`; `Assets/XR/Settings/OpenXR Package Settings.asset`; `ProjectSettings/QualitySettings.asset`; `Assets/Input/Shortcuts.inputactions`; XRI 3.6.1 Starter Assets (rig prefab, `DynamicMoveProvider.cs`, `ControllerInputActionManager.cs`, TunnelingVignette shader, material, mesh, prefab); `WarpToStartBehaviour.cs`; `RightHandMenuBehaviour.cs`; `Library/PackageCache` sources for XRI 3.6.1, XR Core Utils and OpenXR. Docs: ADR-0015, 0021, 0026, 0028, `GLOSSARY.md`, [vr-warp-to-start-point.md](vr-warp-to-start-point.md).
