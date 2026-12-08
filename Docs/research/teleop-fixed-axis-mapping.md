# ล็อกแกน Teleop ให้คงที่ต่อห้อง ไม่ขึ้นกับทิศตอน Engage

ข้อมูล ณ 9 ธันวาคม 2026 จากเอกสาร Khronos/Meta/Unity งานวิจัยด้าน registration และ teleop และโค้ด `bdcdb51` บน `restore/239-teleop-hud` (ตรงกับ `origin/main` ในส่วน mapping ที่อ้าง ต่างกันแค่เลขบรรทัด) ยังไม่มีผลวัดจากแขนหรือแว่นจริง โน้ตนี้ต่อจาก [mg400-teleop-command-mode.md](mg400-teleop-command-mode.md) (หัวข้อ "ทิศ") [quest-teleop-alignment-and-gem-detection.md](quest-teleop-alignment-and-gem-detection.md) §1.4 [vr-recenter-and-vr-ar-transitions.md](vr-recenter-and-vr-ar-transitions.md) และ [ar-tracking-stability-scene-switching.md](ar-tracking-stability-scene-switching.md) ซึ่งครอบคลุมกลไก recenter, anchor และ QR ไว้แล้ว ส่วนนี้จึงอ้างถึงแทนการเขียนซ้ำ

**ข้อเสนอ: ใช้ "Arm Yaw" ที่ได้จากการสอบเทียบแทน yaw ที่ Controller ชี้ตอน Engage ให้แตะปลาย Controller ที่ Suction Cup เมื่อแขนอยู่ 3 ท่าที่ห่างกัน (ขั้นต่ำ 2 ท่า และแตะท่าที่ 4 เพื่อตรวจ) แล้วจับคู่กับพิกัดแขนจาก Robot Status ที่ Unity ได้รับอยู่แล้ว จากนั้นแก้หาการหมุนรอบแกนตั้งด้วย least squares แบบ 2D (กรณีพิเศษของ Horn/Umeyama) ผลที่ได้คือมุมเดียว คือทิศ +X ของแขนใน tracking space ทุกครั้งที่ Engage ให้ Unity ส่งมุมนี้ในช่อง `yaw` เดิม จึงไม่ต้องเปลี่ยนโปรโตคอลหรือ Bridge Engage ยังทำหน้าที่ clutch ตามเดิม คือกำหนดจุดเริ่มของมือและแขน และส่ง Scale แต่ไม่กำหนดแกนอีกต่อไป ให้ถือว่าค่าสอบเทียบใช้ไม่ได้ (stale) ทุกครั้งที่ recenter, boundary เปลี่ยน หรือแอปเริ่มใหม่ ซึ่งเป็นเหตุการณ์ที่โค้ดตรวจจับได้อยู่แล้ว เมื่อค่า stale ให้ HUD เตือน และผู้ใช้สอบเทียบใหม่หรือแตะตรวจ 1–2 ครั้ง ส่วนการทำให้ค่ารอดข้าม recenter ด้วย STAGE space หรือ Spatial Anchor ให้ทดลองเป็นขั้นที่สอง** การ snap ไปทิศที่ใกล้ที่สุดไม่ช่วยล็อกแกนจริง เพราะทิศของ tracking space เองหมุนตามหัวตอนเปิดแอปหรือ recenter (ดูหัวข้อทางเลือก) การเปลี่ยนนี้ทับ ADR-0026 ข้อ "Forward is where the right Controller points at Engage" และขยาย ADR-0035 จาก "สำหรับดูอย่างเดียว" ให้ใช้กำหนดทิศของ Teleop ได้ จึงต้องมี ADR ใหม่

## ความหมายของ "ล็อกแกน" ในโน้ตนี้

"ล็อก" ในที่นี้คือ **ล็อกกับห้องหรือกับตัวแขน (robot-centric)**: ขยับมือไปทางหน้าต่างของห้อง ปลายแขนก็ไปทางหน้าต่างเสมอ ไม่ว่าผู้ใช้หันไปทางไหนหรือชี้ Controller ไปทางไหนตอน Engage ถ้าผู้ใช้หมุนตัวไป 180° คำว่า "ขวาของตัวเอง" จะชี้ไปอีกทิศของห้อง แขนจึงไปอีกทาง แต่ยังไปทางเดียวกับมือที่ผู้ใช้เห็นผ่าน passthrough เสมอ แบบนี้คือ mapping ที่ "มือกับแขนอยู่ในห้องเดียวกันและขยับทิศเดียวกัน" ถ้าทีมต้องการ "ขวาของผู้ใช้ = แกนเดียวของแขนเสมอ ไม่ว่าจะหันไปทางไหน" ความต้องการนั้นตรงข้ามกับข้างบน และเป็นทางเลือก (c) ในตาราง ควรยืนยันกับผู้ใช้ก่อนเริ่มทำ (คำถามเปิดข้อ 1)

## โค้ดปัจจุบันทำอะไร (`bdcdb51`)

| จุด | พฤติกรรม |
|---|---|
| Unity: yaw | ตอน Engage `Start()` คำนวณ `_yawDeg = YawDegrees(ForwardX, ForwardZ)` จากทิศที่ aim ของ Controller ขวาชี้ แล้วส่งใน `engage` [TeleopSession.cs#L362-L371](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Unity/JewelryShop/Assets/Scripts/JewelryShop/Core/TeleopSession.cs#L362-L371) · [YawDegrees `atan2(x, z)`](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Unity/JewelryShop/Assets/Scripts/JewelryShop/Core/TeleopSession.cs#L206-L207) · [Forward() จาก `RightControllerAim.localRotation`](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Unity/JewelryShop/Assets/Scripts/JewelryShop/Teleop/MG400Teleop.cs#L425-L432) · [ข้อความ Engage](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Unity/JewelryShop/Assets/Scripts/JewelryShop/Core/TeleopMessages.cs#L32-L34) |
| Unity: recenter | subscribe `trackingOriginUpdated` และ `boundaryChanged` แล้วจบ Engage และไม่รับ A ช่วง settle 0.5 s [MG400Teleop.cs#L153-L185](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Unity/JewelryShop/Assets/Scripts/JewelryShop/Teleop/MG400Teleop.cs#L153-L185) · [EndOnLostConditions](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Unity/JewelryShop/Assets/Scripts/JewelryShop/Core/TeleopSession.cs#L317-L325) · [settle](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Unity/JewelryShop/Assets/Scripts/JewelryShop/Core/TeleopSession.cs#L217-L218) |
| Bridge: mapping | `_map_controller_to_robot` หมุน delta บนระนาบพื้นด้วย −yaw (forward = dz cosθ + dx sinθ, left = dz sinθ − dx cosθ) แกนขึ้นไม่หมุน [core.py#L1379-L1394](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Dobot/src/hub/teleop/core.py#L1379-L1394) yaw ถูกเก็บไว้ตอน Engage จนจบ [core.py#L1242-L1259](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Dobot/src/hub/teleop/core.py#L1242-L1259) โน้ตเดิมตรวจแล้วว่าสูตรนี้ถูกต้อง |
| Bridge: `calibrate` | **ไม่ใช่ Arm Calibration** มันคือ Engage ที่ใช้ `DEFAULT_ROBOT_POSE` (300, 0, 50) เป็นจุดเริ่มของแขน ไม่ได้หาแกนใด ๆ [core.py#L1276-L1279](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Dobot/src/hub/teleop/core.py#L1276-L1279) · [ค่า default](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Dobot/src/hub/teleop/core.py#L129-L130) และ GLOSSARY ก็ระบุให้เลี่ยงคำนี้ ("calibrate (that is the MG400's test message)") ส่วน Arm Calibration และ Room Map ของ [ADR-0035](../adr/0035-controller-room-map-for-layout-planning.md) ยังไม่มีในโค้ด (grep ไม่พบ `mark` หรือ room map ใน `Dobot/src` และ `Assets/Scripts`) |
| Bridge → Unity | Robot Status ส่ง `x, y, z, r` ของแขนกลับมาอยู่แล้ว [core.py#L682-L689](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Dobot/src/hub/teleop/core.py#L682-L689) Unity จึงจับคู่การแตะกับพิกัดแขนได้เอง |
| Tracking origin | ใน Storefront ตั้ง `m_RequestedTrackingOriginMode: 1` (Device) [Storefront.unity#L2909-L2911](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Unity/JewelryShop/Assets/Scenes/Storefront.unity#L2909-L2911) แต่ Teleop.unity ไม่ override ค่านี้ จึงใช้ค่าจาก prefab คือ `0` [XR Origin prefab#L927](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Unity/JewelryShop/Assets/Samples/XR%20Interaction%20Toolkit/3.6.1/Starter%20Assets/Prefabs/XR%20Origin%20(XR%20Rig).prefab#L927) ซึ่งน่าจะเป็น `NotSpecified` ("Uses the default Tracking Origin Mode of the input device", [XROrigin.TrackingOriginMode](https://docs.unity3d.com/Packages/com.unity.xr.core-utils@2.6/api/Unity.XR.CoreUtils.XROrigin.TrackingOriginMode.html)) การตีความว่า 0 = NotSpecified ยังไม่ได้ตรวจกับ source ของ enum |

สรุป: ทิศของแกนตอนนี้มาจาก **aim ของมือ ณ วินาทีที่กด A** ใน tracking space ที่ตัวมันเองก็หมุนตามหัวตอนเปิดแอปหรือ recenter

## แหล่งข้อมูลหลัก: tracking space คงที่แค่ไหน

| ประเด็น | แหล่ง | ผลต่อการล็อกแกน |
|---|---|---|
| LOCAL (Unity: Device) เป็น "world-locked origin, gravity-aligned to exclude pitch and roll" และจุดศูนย์อาจเป็น "the initial position at application launch" | [XrReferenceSpaceType (OpenXR 1.1)](https://registry.khronos.org/OpenXR/specs/1.1/man/html/XrReferenceSpaceType.html) | แกนตั้งของ tracking ตรงกับแรงโน้มถ่วง จึงพอที่จะหาแค่ yaw (+ ตำแหน่ง) เป็น 4-DoF ไม่ต้องหา 6-DoF แต่ yaw ของ LOCAL ขึ้นกับตอนเปิดแอป ค่าที่สอบเทียบไว้จึงไม่ข้ามการเปิดแอปใหม่ |
| Recenter LOCAL ทำให้ "the current leveled head space to become the new LOCAL space" และ runtime ต้องส่ง `XrEventDataReferenceSpaceChangePending` | [XR_REFERENCE_SPACE_TYPE_LOCAL](https://registry.khronos.org/OpenXR/specs/1.1/man/html/XR_REFERENCE_SPACE_TYPE_LOCAL.html) | Reset View หมุน yaw ของ tracking space ตามทิศหัว ค่า Arm Yaw จึง stale ทันที |
| event มี `poseInPreviousSpace`/`poseValid` | [XrEventDataReferenceSpaceChangePending](https://registry.khronos.org/OpenXR/specs/1.1/man/html/XrEventDataReferenceSpaceChangePending.html) (อ้างในโน้ตเดิม) | ในทางทฤษฎีชดเชยได้ แต่ดูแถวถัดไป |
| Unity `trackingOriginUpdated` เป็น `Action<XRInputSubsystem>` ไม่ส่ง delta | [trackingOriginUpdated](https://docs.unity.com/en-us/engine/current/script-reference/unityengine/xr/xrinputsubsystem/trackingoriginupdated) | ฝั่ง Unity ไม่ได้ `poseInPreviousSpace` จาก event นี้ จึงรู้แค่ว่า "เปลี่ยนแล้ว" ไม่รู้ว่าเปลี่ยนไปเท่าไร |
| Unity OpenXR: Device → LOCAL, Floor → LOCAL_FLOOR เมื่ออนุญาต recenter และ **"With recentering disallowed, Floor uses STAGE"** ตั้งได้ด้วย `OpenXRSettings.SetAllowRecentering` หนึ่ง recenter อาจยิงหลาย event | [Unity OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.17/manual/input.html) · [SetAllowRecentering](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.9/api/UnityEngine.XR.OpenXR.OpenXRSettings.SetAllowRecentering.html) | มีทางให้ได้ space ที่อิง boundary (STAGE) |
| Meta: "On Quest, the Stage tracking origin will not directly respond to user recentering." และ "Using Stage tracking origin is not recommended for any application." ส่วน Floor/Eye Level เมื่อ recenter จะรีเซ็ตตำแหน่งและ y rotation เป็น 0 | [OVRCameraRig](https://developers.meta.com/horizon/documentation/unity/unity-ovrcamerarig/) (OVR SDK ไม่ใช่ stack ของเรา) | STAGE น่าจะรอด Reset View บน Quest แต่ Meta ไม่แนะนำ และหน้านี้พูดถึง OVR path ไม่ใช่ Unity OpenXR |
| Unity Oculus plugin: "When the Tracking Origin Mode is set to Floor, the tracking origin won't change with a system recenter." | [EnableTrackingOriginStageMode](https://docs.unity3d.com/Packages/com.unity.xr.oculus@4.1/api/Unity.XR.Oculus.OculusSettings.EnableTrackingOriginStageMode.html) | ยืนยันพฤติกรรมเดียวกัน แต่เป็น plugin Oculus XR ไม่ใช่ OpenXR |
| ผู้ใช้ฟอรัมรายงานว่า runtime ของ Rift/Link/PC "incorrectly allow system-level recentering for the STAGE space" | [Unity forum](https://discussions.unity.com/t/how-to-recenter-in-openxr/935209) (trust ต่ำ) | เราใช้ Link ([ADR-0027](../adr/0027-three-pcs-quest-staff-robot.md)) จึงอาจไม่ได้ประโยชน์จาก STAGE ต้องทดสอบบนแว่น |
| Spatial anchor: ควรอยู่ห่างวัตถุไม่เกิน 3 m, "Drift occurs when the user moves away from the anchor", เก็บ UUID ข้าม session ได้ และแนะนำ Floor Level | [Spatial anchors best practices](https://developers.meta.com/horizon/documentation/unity/unity-spatial-anchors-best-practices/) · Save/Load ใน `meta-openxr` 2.7 และ anchor บน Link ยัง UNVERIFIED (ดู [โน้ต AR tracking §Q4](ar-tracking-stability-scene-switching.md)) | เก็บค่าสอบเทียบโดยอิงกับ anchor แล้วคำนวณใหม่หลัง recenter ได้ แต่ต้องเปิด feature และยังไม่รู้ว่าใช้ผ่าน Link ได้หรือไม่ |

## แหล่งข้อมูลหลัก: การสอบเทียบด้วยการแตะจุด

- **Point-pair registration แบบ closed form:** Horn 1987 ใช้ unit quaternion ให้คำตอบ least squares สำหรับ 3 จุดขึ้นไปในขั้นเดียวโดยไม่ต้องวนซ้ำ [doi:10.1364/JOSAA.4.000629](https://doi.org/10.1364/JOSAA.4.000629) · [สำเนาที่ MIT](https://people.csail.mit.edu/bkph/papers/Absolute_Orientation) ส่วน Umeyama 1991 ใช้ SVD และแก้กรณีที่ได้ reflection แทน rotation [doi:10.1109/34.88573](https://doi.org/10.1109/34.88573) (อ่านแค่ข้อมูลบรรณานุกรม ยังไม่ได้อ่านเนื้อหาเต็ม)
- **4-DoF พอสำหรับ MG400:** LOCAL ถูกจัดแนวกับแรงโน้มถ่วงแล้ว (แหล่งข้างบน) ส่วน MG400 ก็มีแกน Z ตั้งฉากกับฐาน ถ้าโต๊ะได้ระดับ การหมุนที่เหลือมีแค่รอบแกนตั้ง ปัญหาจึงลดเหลือ rotation 2D บวก translation ข้อนี้อนุมานเอง ถ้าโต๊ะเอียง α การขยับขึ้นจะรั่วไปแนวราบประมาณ sin α ส่วนการล็อกแกนใช้แค่ yaw ตัวเดียว translation ไม่ได้ใช้ขับแขน เพราะ Engage ยังเป็น clutch แต่ควรแก้หาไว้ด้วยเพื่อใช้ตรวจว่าค่ายังใช้ได้ (หัวข้อ recenter)
- **อย่าเชื่อ residual อย่างเดียว:** Fitzpatrick, West & Maurer 1998 แสดงว่า FRE (residual ของจุดที่ใช้ fit) "is in fact an unreliable indicator of registration accuracy" และให้ประเมิน TRE ที่จุดเป้าหมายแทน [doi:10.1109/42.736021](https://doi.org/10.1109/42.736021) (อ่านแค่บทคัดย่อ) จึงต้องแตะ **จุดตรวจที่ไม่ได้ใช้ fit** อย่างน้อยหนึ่งจุด
- **ความแม่นยำโดยประมาณ (คำนวณเอง):** ถ้าการแตะแต่ละครั้งคลาดเคลื่อน ε และสองจุดห่างกัน L มุม yaw จะคลาดประมาณ √2·ε/L เรเดียน ถ้า ε = 5 mm และ L = 250 mm ได้ราว 1.6° (ส่วนที่รั่วไปด้านข้าง ≈ 3%) ถ้า ε = 10 mm ได้ราว 3.2° (≈ 6%) เทียบกับการชี้ด้วยมือที่เพี้ยน 15° ซึ่งรั่ว ≈ 26% ตามโน้ตเดิม ตัวเลข ε มาจาก ADR-0035 ("a few millimetres up to about a centimetre") ซึ่ง **ไม่มีแหล่งอ้างอิงจาก Meta** ให้เลือกท่าที่อยู่คนละฝั่งของแขนเพื่อให้ L ยาวที่สุดภายใน Workspace Map เช่น y ≈ ±200 mm ที่ x ≈ 300 mm และใช้ 3 จุดที่ไม่อยู่บนเส้นเดียวกัน
- **จุดที่แตะบน Controller:** ADR-0035 ให้ใช้ปลายล่างของด้ามถือ โดยถือ Controller ตั้งตรง ส่วน Unity อ่านตำแหน่ง grip ([TryGetGripPosition](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Unity/JewelryShop/Assets/Scripts/JewelryShop/Teleop/MG400Teleop.cs#L390)) ถ้าทุกครั้งถือในทิศเดียวกัน offset คงที่จะหักล้างกันเอง แต่ถ้าหมุนด้ามรอบแกนตั้งต่างกัน offset แนวราบจะกลายเป็น error ให้แปลงด้วย pose ของ Controller × offset ใน local frame (วัดครั้งเดียว) ค่า offset นี้สำหรับ Touch Plus ยังหาแหล่งไม่ได้

สูตรที่เสนอ เขียนให้ตรงกับข้อตกลงของ Bridge (อนุมานจาก [core.py#L1390-L1392](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Dobot/src/hub/teleop/core.py#L1390-L1392)): ถ้าแขนขยับ (f, l) = (ΔX, ΔY) มม. tracking จะเห็น (Δx, Δz) = (f sinθ − l cosθ, f cosθ + l sinθ) ให้เอาจุดที่จับคู่ i มาลบจุดศูนย์กลาง (centroid) ของแต่ละฝั่ง แล้ว

`θ = atan2( Σ(xᵢ fᵢ + zᵢ lᵢ), Σ(zᵢ fᵢ − xᵢ lᵢ) )`

ค่านี้คือ least squares ของการหมุนรอบแกนตั้ง (กรณี 2D ของ Horn/Umeyama) และส่งเป็น `yaw` ได้ตรง ๆ เพราะเป็นมุมของทิศ +X ของแขนตามนิยามเดียวกับ `YawDegrees` ถ้าแปลงแกนผิดด้าน (mirror) residual จะสูงมาก ใช้เป็นตัวจับข้อผิดพลาดนี้ได้ ส่วน translation = centroid ของ tracking − M_θ(centroid ของแขน)

## ทางเลือก

| ทางเลือก | ทำอย่างไร | แกนคงที่จริงไหม | หลัง recenter/เปิดแอปใหม่ | งาน | ข้อสรุป |
|---|---|---|---|---|---|
| ปัจจุบัน: aim ตอน Engage ([ADR-0026](../adr/0026-teleop-controls-engage-toggle-pump-hand-menus.md)) | yaw จากทิศที่ชี้ | ไม่ ขึ้นกับมือทุกครั้ง (15° → รั่ว 26%) | ไม่กระทบ เพราะวัดใหม่ทุกครั้ง | ไม่มี | ตรงกับปัญหาที่ผู้ใช้เจอ |
| **(a) Arm Yaw จากการแตะ 3 ท่า + LOCAL** | ทำตามสูตรข้างบน Unity ส่งค่านี้เป็น `yaw` | ใช่ ภายใน session เดียว (ε 5–10 mm → 1.6–3.2°) | stale ทุกครั้ง ตรวจจับได้จาก event ที่มีอยู่ ต้องแตะใหม่ ~1 นาที | Unity อย่างเดียว ไม่เปลี่ยนโปรโตคอล | **แนะนำ** |
| (a′) (a) + Floor และปิด recenter → STAGE | ตั้ง Teleop XR Origin เป็น Floor แล้ว `SetAllowRecentering(false)` | ใช่ และอาจรอด Reset View หรือข้ามการเปิดแอปใหม่ ถ้า boundary เดิม | Meta OVR บอกว่า Stage ไม่ตอบ recenter แต่ Link อาจยอม (trust ต่ำ) และ Meta ไม่แนะนำ Stage | ตั้งค่าที่มีผลทั้งโปรเจกต์ origin ต่างจาก Storefront (Device ตาม [ADR-0015](../adr/0015-storefront-headset-locomotion.md)) | ทดลองขั้นสอง |
| (a″) (a) + Spatial Anchor | เก็บ Arm Yaw เทียบกับ anchor ที่วางใกล้แขน (≤3 m) แล้วคำนวณใหม่จาก pose ของ anchor หลัง recenter/เปิดแอป | ใช่ ถ้า localize ได้ | anchor drift ได้ และ Link ยัง UNVERIFIED | เปิด anchor feature, permission และเก็บ UUID | ทดลองขั้นสาม ถ้า (a′) ใช้ไม่ได้ |
| (b) snap aim yaw ไป N ทิศ (เช่น ทุก 90°) | ปัด yaw ที่ชี้ไปทิศใกล้สุด | **ไม่** เพราะทิศ "0°" ของ LOCAL มาจากหัวตอนเปิดแอปหรือ recenter ถ้าห้องกับ tracking ต่างกัน 20° ทุกทิศที่ snap ก็ผิด 20° และถ้าชี้เพี้ยนเกิน 45° จะได้แกนผิดทั้งแกน | snap ได้ผลแค่หลังสอบเทียบแล้ว ซึ่งตอนนั้นไม่ต้อง snap อีก | เล็ก | ไม่แนะนำเป็นทางหลัก |
| (c) operator-view: yaw ของหัวตอน Engage | ทิศหน้าของผู้ใช้ = หน้าแขน | ไม่ แกนแขนเปลี่ยนตามตัวผู้ใช้ (เป็นสิ่งที่ผู้ใช้ไม่ต้องการ) | ไม่กระทบ | เล็ก (ADR-0026 เคยใช้แบบนี้) | ไม่ตรงความต้องการ |

ด้านปัจจัยมนุษย์ DeJong, Colgate & Peshkin 2004 วางกรอบ "mental transformations" ระหว่างมุมมองผู้ใช้ อุปกรณ์ master และหุ่น และเสนอให้ลดการหมุนในใจเพื่อลดเวลาฝึกและเพิ่มประสิทธิภาพ [doi:10.1109/ROBOT.2004.1308838](https://doi.org/10.1109/ROBOT.2004.1308838) (อ่านได้แค่บทคัดย่อ PDF ของผู้เขียนที่ [northwestern.edu](https://peshkin.mech.northwestern.edu/publications/2004_Dejong_ImprovingTeleop.pdf) fetch ไม่ได้เพราะ certificate หมดอายุ) กรณีของเราผู้ใช้เห็นแขนจริงผ่าน passthrough ในห้องเดียวกับมือ ทิศเดียวที่ไม่ต้องหมุนในใจจากทุกมุมคือ "มือไปทางไหนในห้อง แขนไปทางนั้น" ซึ่งคือ (a) ข้อนี้อนุมานเองจากกรอบของบทความ ไม่ได้มาจากผลทดลองในบทความ

## สิ่งที่ต้องเปลี่ยน

| ส่วน | เปลี่ยนอะไร |
|---|---|
| Unity (หลัก) | (1) โหมด Arm Calibration: ใช้ปุ่มบน Controller ซ้าย (ADR-0035 เสนอ X) บันทึกตำแหน่งปลาย Controller คู่กับ `x, y` ล่าสุดจาก Robot Status เมื่อแขนหยุดนิ่ง (2) แก้หา θ, translation และ residual แล้วแตะจุดตรวจ ถ้า error > เกณฑ์ (ADR-0035 ใช้ 10 mm) ให้ปฏิเสธ (3) เก็บค่าไว้ใน holder ที่อยู่ตลอดอายุแอป (ไม่ผูกกับฉาก Teleop ที่โหลดใหม่ทุกครั้งที่เข้า AR Mode) พร้อมเลข epoch ที่เพิ่มขึ้นทุกครั้งที่มี `trackingOriginUpdated`/`boundaryChanged` **แม้ตอนอยู่ใน Game Mode** เพราะตอนนี้ MG400Teleop subscribe เฉพาะตอนอยู่ในฉาก Teleop (4) `TeleopSession.Start` ส่ง Arm Yaw แทน `YawDegrees(aim)` ถ้ามีค่าที่ยังไม่ stale (5) HUD แสดง "AXES LOCKED" หรือ "AXES NOT LOCKED" |
| Bridge | ไม่ต้องเปลี่ยน เพราะสูตร `yaw` เดิมใช้ได้ตรง ๆ ทางเลือกอื่นคือให้ Bridge เก็บค่าสอบเทียบตาม ADR-0035 (ส่ง `mark` ไป Robot PC) แต่ Bridge ไม่รู้ว่าเกิด recenter จึงต้องเพิ่ม epoch ในทุก `engage`/`mark` ซึ่งเป็นการเปลี่ยนโปรโตคอล แนะนำให้ทำฝั่ง Unity ก่อน แล้วค่อยส่ง transform ที่แก้ได้ไปให้ Room Map ทีหลัง |
| โปรโตคอล | ไม่เปลี่ยน (`engage.yaw` เดิม) อาจเพิ่มฟิลด์ `yaw_source: "aim" / "calibrated"` ไว้ log ได้ แต่ไม่จำเป็น |
| ค่า stale | ให้ผู้ใช้ตัดสินว่าจะ **(i)** ปฏิเสธ A จนกว่าจะสอบเทียบใหม่ (แกนล็อกจริงเสมอ) หรือ **(ii)** fallback ไปใช้ aim yaw พร้อม HUD เตือนและ Engage Arrow (เดโมไม่ติด) ข้อเสนอคือ (ii) ตอนเดโม และ (i) เมื่อใช้งานจริง |
| ฉาก | Teleop.unity ใช้ tracking origin `0` จาก prefab ส่วน Storefront ใช้ Device ควรตั้ง Teleop ให้ชัดเจน (Device หรือ Floor ถ้าทำ (a′)) เป็นงาน Editor pen ต้องถามก่อนว่าใครทำ |
| ADR/GLOSSARY | ADR ใหม่ที่ amend ADR-0026 (forward ไม่มาจาก aim ตอนมีค่าสอบเทียบ) และ ADR-0035 (Arm Calibration ใช้กับทิศของ Teleop ได้ แต่ยังไม่ใช้กับความปลอดภัย เพราะ Workspace Map ใน Bridge ยังเป็นตัว clamp) รวมถึงอาจเพิ่มคำว่า "Arm Yaw" |

**Engage ยังทำอะไร:** กำหนดตำแหน่งเริ่มของมือ = ตำแหน่งปัจจุบันของแขน (clutch ตาม [ADR-0017](../adr/0017-teleop-udp-bridge-relative-mapping.md)) ส่ง Scale และ (ตอนไม่มีค่าสอบเทียบ) ส่ง aim yaw เป็น fallback ทุกกลไก auto-end เดิมยังจำเป็น เพราะ recenter ทำให้ตำแหน่งกระโดด ไม่ใช่แค่ทิศ ([TeleopSession.cs#L317-L325](https://github.com/LoveRobot-CPE494/JewelryShopCPE494_LoveRobot/blob/bdcdb51/Unity/JewelryShop/Assets/Scripts/JewelryShop/Core/TeleopSession.cs#L317-L325))

## Recenter, tracking หาย และ boundary reset

| เหตุการณ์ | ผลต่อ Arm Yaw | ตรวจจับ | ทำอย่างไร |
|---|---|---|---|
| Reset View (LOCAL) | yaw และ origin เปลี่ยน → stale | `trackingOriginUpdated` (อาจหลายครั้ง) มีอยู่แล้ว | mark stale, จบ Engage (มีอยู่แล้ว) และให้สอบเทียบใหม่หรือแตะตรวจ |
| Boundary เปลี่ยน | อาจเปลี่ยน (เต็มที่สำหรับ STAGE) | `boundaryChanged` มีอยู่แล้ว | เหมือนข้างบน |
| เปิดแอปใหม่ | LOCAL ใหม่ → stale เสมอ | เริ่มต้นแอป | ไม่เก็บลงดิสก์ในแบบ (a) |
| สลับฉาก Game ↔ AR | ยังไม่รู้ว่า origin เปลี่ยนหรือไม่ ([โน้ต AR tracking §Q3](ar-tracking-stability-scene-switching.md)) และตอนนี้ mode ของสองฉากต่างกัน | ไม่มี event ที่รับประกัน | ตอนเข้า AR Mode ให้แตะตรวจ 1 จุด หรือถือว่า stale จนกว่าจะทดสอบบนแว่นแล้วว่าปลอดภัย |
| tracking หาย/relocalize | พฤติกรรมของ Quest ไม่มีเอกสาร (UNVERIFIED ตามโน้ตเดิม) | `IsTracked`, PoseJump (มีอยู่แล้ว) | หลัง tracking กลับมา ให้แตะตรวจถ้ามีข้อสงสัย |

**แตะตรวจแบบเร็ว:** ตอนแขนนิ่ง ให้แตะ Suction Cup หนึ่งครั้ง แล้วทำนายตำแหน่งใน tracking จาก `x, y, z` ของแขนด้วย transform เต็ม ถ้า error เกิน ~15 mm แสดงว่า stale การแตะจุดเดียวจับการหมุนได้ไม่ดีเมื่อแขนอยู่ใกล้ origin ของ tracking (การหมุน δθ ทำให้จุดที่ห่าง d เลื่อนแค่ ≈ d·δθ) ถ้าอยากตรวจ yaw ให้แน่นอน ให้แตะ 2 ท่าที่ห่างกันแล้วเทียบมุมให้ต่างไม่เกิน ~3° Engage Arrow (#587) ช่วยตรวจด้วยตาได้อีกทาง

**ชดเชย recenter อัตโนมัติ (ยังไม่ได้ตรวจสอบ ไม่แนะนำตอนนี้):** หัวผู้ใช้แทบไม่ขยับในเฟรมที่ origin เปลี่ยน ดังนั้นการกระโดดของ pose หัวใน tracking space จะเท่ากับ inverse ของการเปลี่ยน origin จึงอาจใช้ปรับ Arm Yaw ได้ วิธีนี้อนุมานเอง ไม่มีแหล่งไหนรับรอง มีปัญหาจากหลาย event ต่อหนึ่ง recenter และไม่รู้ว่า pose ที่เลื่อนแล้วมาก่อนหรือหลัง event ([โน้ต AR tracking §Q2](ar-tracking-stability-scene-switching.md)) จึงควรใช้แตะตรวจแทน

## ผลต่อ Engage Arrow (#586 / #587)

- #587 แสดง "yaw ที่ส่งไปจริง" ไว้ใน HUD state จึง **ไม่ต้องแก้ seam** เมื่อล็อกแกนแล้ว ลูกศรจะชี้ตาม Arm Yaw เอง แต่ความหมายเปลี่ยนจาก "ทิศที่คุณชี้" เป็น "ทิศหน้าของแขนตามค่าสอบเทียบ" จึงใช้ตรวจค่าสอบเทียบด้วยตาได้ ถ้าลูกศรไม่ขนานกับแขนจริง แสดงว่าค่า stale
- ข้อความใน #586 ที่จะไม่ตรงแล้ว ได้แก่ Out of Scope ข้อ "Calibrating the arm's front direction" และ human check ของ #587 ที่ว่า "pointing where the Controller pointed" ซึ่งจะไม่จริงเมื่อใช้ค่าสอบเทียบ ควรแก้เป็น "pointing along the yaw sent" ส่วนคำแนะนำใน HUD/ADR-0026 ให้ "ชี้ไปทางที่แขนยื่น" ก็ใช้แค่ตอน fallback
- ถ้าจะทำต่อ ลูกศรอาจแสดงสถานะ locked/fallback (สีหรือป้าย) และเลข "off by N°" ที่ #586 ตัดออกไปเพราะ "needs the arm's real front in tracking space" จะทำได้เมื่อมี Arm Yaw แล้ว

## การทดสอบโดยคน (Robot pen: คนเท่านั้น, มีคนถือ E-stop จริงทุกครั้ง, Speed 10%, Scale 0.25)

1. **สอบเทียบ:** ใช้ Preset หรือ jog ไป 3 ท่าที่ห่างกันมากที่สุดใน Workspace Map แตะ Suction Cup ทุกท่า แล้วจด residual และมุม θ
2. **จุดตรวจ:** แตะท่าที่ 4 ที่ไม่ได้ใช้ fit จด error และทำซ้ำการสอบเทียบ 3 รอบเพื่อดูว่า θ ต่างกันกี่องศา
3. **แกนล็อกจริง:** ติดเทปทิศ "หน้าต่าง" บนพื้น Engage ตอนหันตัว 0°/90°/180°/270° และชี้ Controller มั่ว ๆ ทุกครั้ง แล้วขยับมือ 10 cm ตามเทป แขนต้องไปทางเดียวกันทุกครั้ง วัดมุมจากกล้องด้านบนให้ต่าง < 3°
4. **Recenter:** กด Reset View ระหว่าง Engage ต้องจบ Engage และ HUD ขึ้น "NOT LOCKED" A ต้องทำตามนโยบาย (i) หรือ (ii) แล้วสอบเทียบใหม่และทำข้อ 3 ซ้ำ
5. **สลับฉาก:** AR → Game → AR แล้วแตะตรวจ 1 จุด จด error เพื่อตอบคำถามว่าฉากโหลดใหม่เปลี่ยน origin หรือไม่
6. **Recenter ตอนอยู่ Game Mode:** เข้า Game Mode กด Reset View แล้วกลับ AR ค่าต้องถูก mark stale
7. **ทำซ้ำข้อ 1–6 บน Link และบน Android build** (ถ้ามี) และถ้าทดลอง (a′) ให้ทดสอบข้อ 4 ซ้ำเพื่อดูว่า STAGE รอด Reset View บน Link จริงหรือไม่

## คำถามเปิด / แหล่งที่ขาด

1. ผู้ใช้ต้องการล็อก "กับห้อง/แขน" (ข้อเสนอนี้) หรือ "กับตัวผู้ใช้" (ทางเลือก c) ควรถามใน grill
2. ความแม่นยำของ Touch Plus ในการวัดตำแหน่งสัมบูรณ์: ไม่พบตัวเลขจาก Meta ค่า 5–10 mm มาจาก ADR-0035 ต้องวัดเองในข้อทดสอบ 2
3. Offset ของปลายด้ามจากจุด grip pose ของ Touch Plus: ไม่พบเอกสาร
4. Teleop.unity ใช้ tracking origin ค่า 0 (น่าจะเป็น NotSpecified) ตอนรันจริงได้ LOCAL หรือ LOCAL_FLOOR ต้องอ่าน `GetTrackingOriginMode` บนแว่น
5. STAGE บน Unity OpenXR + Quest Link รอด Reset View หรือไม่: Meta ยืนยันเฉพาะ OVR path และฟอรัม (trust ต่ำ) บอกว่า Link ยอมให้ recenter STAGE ส่วนหน้า `SetAllowRecentering` ไม่ได้บอกว่าปิดแล้วเกิดอะไร
6. Spatial Anchor (save/load) บน Link: ยัง UNVERIFIED เหมือนโน้ตเดิม
7. Unity OpenXR ไม่ส่ง `poseInPreviousSpace` ผ่าน `trackingOriginUpdated` (ยืนยันจากหน้า API) ส่วนจะมีช่องทางอื่นใน `meta-openxr` หรือไม่ ยังไม่ได้ค้น
8. โต๊ะและฐาน MG400 ได้ระดับหรือไม่: ถ้าเอียง 4-DoF ไม่พอ ให้ดูจาก residual ของแกน Z
9. แหล่งที่อ่านได้ไม่เต็ม: PDF ของ DeJong et al. 2004 (certificate ของเว็บหมดอายุ), เนื้อหาเต็มของ Umeyama 1991 และ Fitzpatrick 1998 (อ่านแค่บรรณานุกรมหรือบทคัดย่อ) และ OpenXR spec ฉบับเต็ม (หน้าเกิน 10 MB จึงอ่านได้แค่ man page ของ `XrReferenceSpaceType`/`XR_REFERENCE_SPACE_TYPE_LOCAL` ซึ่งไม่ได้พูดถึงพฤติกรรม STAGE ตอน recenter)
