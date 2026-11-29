# Nguồn tài nguyên (asset bên ngoài)

Bảng này dùng cho **Phụ lục báo cáo** (GDD mục 10). Mỗi asset bên ngoài đưa vào project phải được ghi lại ở đây.

Quy ước lưu trữ: asset tải về nằm trong `DoAnTotNghiep_Source/Assets/ThirdParty/`, giữ nguyên, không sửa trực tiếp. Bản đã chỉnh sửa (đổi màu palette, gộp mesh) lưu vào `Assets/_Project/Art/`, còn file Blender lưu vào `art/`.

| # | Tên gói | Tác giả | Giấy phép | Nguồn | Vị trí trong project | Dùng cho |
|---|---|---|---|---|---|---|
| 1 | KayKit Adventurers Character Pack 2.0 (FREE) | Kay Lousberg | CC0 1.0 | https://kaylousberg.itch.io | `ThirdParty/KayKit/KayKit_Adventurers_2.0_FREE` | Nhân vật người chơi tạm thời (Knight, Ranger, Mage), vũ khí |
| 2 | KayKit Character Animations 1.1 | Kay Lousberg | CC0 1.0 | https://kaylousberg.itch.io | `ThirdParty/KayKit/KayKit_Character_Animations_1.1` | Animation cho rig Medium (di chuyển, cận chiến, tầm xa) |
| 3 | KayKit Skeletons 1.1 (FREE) | Kay Lousberg | CC0 1.0 | https://kaylousberg.itch.io | `ThirdParty/KayKit/KayKit_Skeletons_1.1_FREE` | Quái tạm thời, hình nộm tập đánh |
| 4 | KayKit Dungeon Pack 1.1 (FREE) | Kay Lousberg | CC0 1.0 | https://kaylousberg.itch.io | `ThirdParty/KayKit/KayKit_Dungeon_Pack_1.1_FREE` | Tường, sàn, đồ vật hầm ngục (Tầng 2–3) |
| 5 | KayKit Forest Nature Pack 1.0 (FREE) | Kay Lousberg | CC0 1.0 | https://kaylousberg.itch.io | `ThirdParty/KayKit/KayKit_Forest_Nature_Pack_1.0_FREE` | Cây, bụi, đá (Tầng 1 Rừng Nấm, làng) |
| 6 | TextMesh Pro Essential Resources (LiberationSans SDF) | Unity Technologies | Unity Companion License (font: SIL OFL 1.1) | Package `com.unity.ugui` | `Assets/TextMesh Pro` | Font tạm cho số sát thương |
| 7 | Model quái Slime Mốc, Nấm Phun Bào Tử (tự dựng) | Sinh viên thực hiện (dựng bằng Blender qua Blender MCP) | Thuộc đồ án | — | `art/Enemy_SlimeMold.blend`, `art/Enemy_SporeShooter.blend` → `Assets/_Project/Art/Models/Enemies/*.fbx` | Quái Tầng 1 (low-poly tạm, chưa có xương; hoạt ảnh bằng code `EnemyVisual`) |
| 8 | Model Vua Slime Mốc, Bọ Cánh Cứng (tự dựng) | Sinh viên thực hiện (Blender qua Blender MCP) | Thuộc đồ án | — | `art/Boss_SlimeKing.blend`, `art/Enemy_Beetle.blend` → `Assets/_Project/Art/Models/Enemies/*.fbx` | Boss 1 và quái Tank Tầng 1 (low-poly tạm, hoạt ảnh bằng code) |
| 9 | Bảng màu chung `T_MH_Palette` + 14 model KayKit đã đổi màu (T11) | Sinh viên thực hiện; model gốc của Kay Lousberg | Bảng màu thuộc đồ án; model vẫn CC0 1.0 | — | `art/tools/mh_palette.py`, `art/Palette/` → `Assets/_Project/Art/Textures/T_MH_Palette.png`, `Assets/_Project/Art/Models/Environment/SM_F2_*.fbx`, `SM_F3_*.fbx` | Đá, cột, đổ nát Tầng 2; cây trơ cành, cây lớn, bụi, cỏ Tầng 3. Bản gốc trong `ThirdParty/KayKit` giữ nguyên |
| 10 | Model Dơi Đêm, Pháp Sư Pha Lê, Golem Đá Nhỏ, Nhện Pha Lê, pha lê nổ / trang trí / mảnh rơi (tự dựng, T12) | Sinh viên thực hiện (Blender qua Blender MCP, script `art/tools/mh_models_floor2.py`) | Thuộc đồ án | — | `art/Enemy_Bat.blend`, `Enemy_CrystalMage.blend`, `Enemy_Golem.blend`, `Boss_CrystalSpider.blend`, `Prop_Crystal*.blend` → `Assets/_Project/Art/Models/Enemies/`, `Environment/SM_F2_Crystal_*.fbx` | Quái, boss và mối nguy Tầng 2 (low-poly, bảng màu chung, hoạt ảnh bằng code) |
| 11 | Model Cung Thủ Rễ, Mẹ Đẻ Mốc, Trái Tim Mốc, cụm rễ nhọn (tự dựng, T13) | Sinh viên thực hiện (Blender qua Blender MCP, script `art/tools/mh_models_floor3.py`) | Thuộc đồ án | — | `art/Enemy_RootArcher.blend`, `Enemy_MotherMold.blend`, `Boss_HeartOfMold.blend`, `Prop_RootSpike.blend` → `Assets/_Project/Art/Models/Enemies/`, `Environment/SM_F3_RootSpike.fbx` | Quái, boss cuối và bẫy rễ Tầng 3 |
| 12 | Model làng: 3 nhà mũ nấm, 4 NPC (Bà Già Rêu, Thợ Rèn, Cô Bán Thuốc, Chú Ốc Sên), tượng Cây Mẹ, cổng hầm ngục, đèn (tự dựng, T14) | Sinh viên thực hiện (Blender qua Blender MCP, script `art/tools/mh_models_village.py`) | Thuộc đồ án | — | `art/Village_*.blend`, `art/Npc_*.blend` → `Assets/_Project/Art/Models/Environment/SM_V_*.fbx` | Scene Village |
| 13 | Photon Fusion 2 SDK 2.1.2 (stable 2279) – kèm Photon Realtime | Exit Games GmbH | Photon SDK License (miễn phí cho gói 20 CCU) | https://doc.photonengine.com/fusion/current | `Assets/Photon/` (Fusion, PhotonRealtime, PhotonLibs) | Mạng co-op Shared Mode (T16–T19); App ID riêng không commit |
| 14 | Model Đá Liên Lạc (tự dựng, T16) | Sinh viên thực hiện (Blender qua Blender MCP, hàm `build_comm_stone` trong `art/tools/mh_models_village.py`) | Thuộc đồ án | — | `art/Village_CommStone.blend` → `Assets/_Project/Art/Models/Environment/SM_V_CommStone.fbx` | Đá tạo/vào phòng co-op giữa làng |

## Ghi chú
- CC0: dùng tự do cho cả mục đích học tập lẫn thương mại, không bắt buộc ghi tên. Dự án vẫn ghi công "Kay Lousberg, www.kaylousberg.com".
- Đã bỏ các định dạng trùng lặp (gltf, obj, Samples, và bản fbx thường khi gói đã có bản `fbx(unity)`). Chỉ giữ FBX, texture và License.txt. Bản gốc đầy đủ nằm trong file zip đã tải.
- Phong cách: model KayKit (hiệp sĩ người, bộ xương) chỉ là **tạm thời**. Thiết kế chính thức trong GDD vẫn là tộc nấm. Code không phụ thuộc model, nên khi đổi chỉ cần thay `Visual` và Animator.
