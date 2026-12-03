# ปุ่มหยิบอัญมณีใน Storefront บน Quest 3

ถ้าต้องการย้ายการหยิบอัญมณีมาใช้ปุ่มด้านหน้า ให้ทดลองใช้ **Trigger ที่กดด้วยนิ้วชี้** เฉพาะการหยิบอัญมณีทั้งสองมือ คู่มือออกแบบของ Meta ยก Trigger เป็นตัวอย่างสำหรับหยิบของชิ้นเล็ก ส่วนค่าเริ่มต้นของ VRChat ใช้ Grip หยิบของและ Trigger สำหรับโต้ตอบ บันทึกนี้ตรวจเอกสารและไฟล์โปรเจกต์เมื่อ 2026-12-03 การทดสอบพฤติกรรมบนแว่นยังค้างอยู่ [Meta Grab specs](https://developers.meta.com/vr/design/grab_specs/#direct-controllers), [คู่มือ Oculus Touch ของ VRChat](https://docs.vrchat.com/docs/touch#button-assignments).

## เกม VR ใช้ปุ่มไหน

| เกมหรือแพลตฟอร์ม | หยิบหรือจับ | หน้าที่ของปุ่มอื่น |
| --- | --- | --- |
| VRChat บน Touch | บีบ Grip ด้วยนิ้วกลาง | ดึง Trigger ด้วยนิ้วชี้เพื่อเลือกหรือโต้ตอบ ปุ่ม A ขวากระโดด ปุ่ม X ซ้ายเปิดหรือปิดไมค์ กด B/Y เปิด Quick Menu โยกก้านซ้ายเพื่อเดินและก้านขวาเพื่อหันตัว คู่มือ Oculus Touch ระบุว่ากดก้านอนาล็อกเพื่อเปิด Action Menu ส่วนวิกิควบคุม VR ระบุว่ากด B/Y ค้างเพื่อเปิดเมนูนี้ [VRChat Controls](https://wiki.vrchat.com/wiki/Controls/en#Controller_buttons), [คู่มือ Oculus Touch ของ VRChat](https://docs.vrchat.com/docs/touch#button-assignments). |
| Job Simulator บน SteamVR | ดึง Trigger เพื่อหยิบ | ปุ่ม Menu เรียก Exit Burrito ตามคำอธิบายของ Owlchemy Labs เมื่อมกราคม 2019 [คำตอบของผู้พัฒนา Job Simulator](https://steamcommunity.com/app/448280/discussions/0/1741106440026828415/). |
| Meta Quest Touch Plus | บีบ Grip ด้านข้างเพื่อหยิบหรือกำมือ | Trigger ด้านหน้าและปุ่ม A/X ใช้เลือกได้ การใช้ Grip หยิบของเป็นข้อแนะนำทั่วไปสำหรับแอป immersive และคู่มือออกแบบระบุว่า Trigger ใช้จำลองการหยิบของชิ้นเล็กได้ [Meta Touch Plus](https://www.meta.com/en-gb/help/quest/163579713458590/), [Meta VRC.Quest.Input.2](https://developers.meta.com/vr/resources/vrc-quest-input-2/), [Meta Grab specs](https://developers.meta.com/vr/design/grab_specs/#direct-controllers). |

## ปุ่มที่ Storefront ใช้อยู่

- Near-Far Interactor ของมือซ้ายและขวาอ้างถึง `Shortcuts.inputactions` ซึ่งผูก `Select` กับ Grip และผูก `Activate` กับ `UI Press` ไว้ที่ Trigger ส่วน `GemModel` รับเหตุการณ์ `selectEntered` และ `selectExited` จาก `XRGrabInteractable` [ฉาก Storefront](../../Unity/JewelryShop/Assets/Scenes/Storefront.unity), [Shortcuts input actions](../../Unity/JewelryShop/Assets/Input/Shortcuts.inputactions), [GemModel](../../Unity/JewelryShop/Assets/Scripts/JewelryShop/Storefront/GemModel.cs).
- A ที่กดด้วยนิ้วโป้งขวาเปิด Gem Details ขณะถืออัญมณี การนำ A มาเป็นปุ่มหยิบด้วยจะทำให้ปุ่มเดียวมีสองหน้าที่ในจังหวะที่หยิบและตรวจอัญมณี [Shortcuts input actions](../../Unity/JewelryShop/Assets/Input/Shortcuts.inputactions), [GemDetailsBehaviour](../../Unity/JewelryShop/Assets/Scripts/JewelryShop/Storefront/GemDetailsBehaviour.cs).
- โยกก้านซ้ายเพื่อเดิน ดันก้านขวาไปข้างหน้าเพื่อเล็งจุดเทเลพอร์ตแล้วปล่อยเพื่อย้ายตำแหน่ง หันตัวจริงเพื่อเปลี่ยนทิศ กดก้านขวาลงเพื่อเปิดหรือปิด Hand Menu และกดก้านซ้ายลงเพื่อกลับจุดเริ่มต้น [ADR-0021](../adr/0021-two-controllers-in-the-storefront.md), [Shortcuts input actions](../../Unity/JewelryShop/Assets/Input/Shortcuts.inputactions), [WarpToStartBehaviour](../../Unity/JewelryShop/Assets/Scripts/JewelryShop/Storefront/WarpToStartBehaviour.cs).

## พฤติกรรมที่เสนอให้ทดลอง

เมื่อมือเอื้อมถึงอัญมณีหรือเล็งอัญมณีได้ ให้กด Trigger ค้างเพื่อหยิบและปล่อย Trigger เพื่อวาง ใช้ได้ทั้งมือซ้ายและขวา เมื่อเล็ง UI ให้ Trigger กด UI การผูก Trigger เข้ากับ `Select` ของ Near-Far Interactor โดยตรงจะมีผลกับวัตถุอื่นที่ Interactor ตัวเดียวกันเลือกได้ จึงควรกำหนดขอบเขตการทดลองไว้ที่อัญมณี แล้วลองบน Quest 3 ทั้งหยิบใกล้ ชี้หยิบไกล ปล่อย เปิดรายละเอียดด้วย A และกด UI ในบริเวณที่มีอัญมณี เพื่อดูว่าการกดหนึ่งครั้งทำเฉพาะสิ่งที่ผู้เล่นตั้งใจ [ฉาก Storefront](../../Unity/JewelryShop/Assets/Scenes/Storefront.unity), [Unity Near-Far Interactor](https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.6/manual/near-far-interactor.html).
