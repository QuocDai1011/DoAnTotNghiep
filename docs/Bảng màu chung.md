# Bảng màu chung (T11)

Mọi model low-poly của game dùng **một texture 256×256** (`Assets/_Project/Art/Textures/T_MH_Palette.png`) và **một material** (`Assets/_Project/Art/Materials/M_MH_Palette.mat`, URP Lit). Mỗi mặt của model có UV đặt ở tâm một ô màu, nên đổi màu chỉ cần sửa ảnh.

Lợi ích:
- Màu các asset từ nhiều nguồn (KayKit, tự dựng) đồng bộ với nhau.
- Mọi model dùng chung material, nên SRP Batcher/GPU instancing gộp được draw call (sẽ đo ở T20).

## Bố cục ảnh
- Lưới 16 × 16 ô, mỗi ô 16 px. Hiện dùng **53 ô** (T12–T13 thêm quái, boss, mối nguy Tầng 2–3); còn trống 203 ô cho Tầng 2–3, làng và nhân vật nấm.
- Ô được sắp theo thứ tự: xám → nâu/cam → vàng → xanh lá → xanh dương → tím/hồng.
- Danh sách mã màu hex: `art/Palette/palette.json`.
- Có sẵn 12 **màu chủ đề** cho đồ tự dựng ở Tầng 2–3: pha lê (4 sắc), rễ phát sáng, lõi sáng, rễ tối/rễ, mốc trắng/tím, đỏ nguy hiểm, vàng.
- Thiết lập texture: Point filter, không mipmap, không nén. Mipmap hoặc nén sẽ làm các ô cạnh nhau bị trộn màu.

## Model đã chuyển
| Nhóm | Model | Vị trí |
|---|---|---|
| Quái Tầng 1 (tự dựng) | SM_SlimeMold, SM_SporeShooter, SM_Beetle, SM_SlimeKing | `Art/Models/Enemies/`, ghi đè file cũ nên GUID và prefab không đổi |
| Tầng 2 – Hang Pha Lê | SM_F2_Rock_Small_A/B, Rock_Pebble, Rock_Large_A/B, Pillar, Rubble_Large, Rubble_Half | `Art/Models/Environment/` |
| Tầng 3 – Lõi Cây Mẹ | SM_F3_Tree_Bare_A/B, Tree_Tall, Bush_A/B, Grass | `Art/Models/Environment/` |

Bản gốc trong `ThirdParty/KayKit` giữ nguyên. Tầng 1 (khối sàn/tường + decor KayKit Forest) chưa chuyển, vì đang chạy ổn và tới T20 mới tối ưu.

## Quy trình thêm model mới
1. Thêm một dòng vào `JOBS` trong `art/tools/mh_palette.py`: file `.blend` hoặc FBX, thư mục xuất, tên.
2. Chạy script trong Blender. Có hai cách:
   - Scripting → Run.
   - Qua Blender MCP: `exec(open(r"E:\...\art\tools\mh_palette.py", encoding="utf-8").read())`.

   Script sẽ:
   - lấy màu từng mặt, gộp các màu gần nhau (khoảng cách sRGB < 0,045);
   - vẽ lại bảng màu;
   - đặt UV của từng mặt vào ô màu gần nhất;
   - xuất FBX và lưu `art/Palette/MH_Palette_Conversion.blend` để kiểm tra.
3. Trong Unity chạy *Mushroom Hollow → Art → Apply Palette Material*.
4. Chạy test EditMode `PaletteTests`. Test kiểm tra: texture 256×256 Point; mọi FBX trong Enemies/Environment chỉ dùng `M_MH_Palette`; mọi UV nằm đúng tâm ô.

**Lưu ý:** script chạy lại từ đầu mỗi lần, nên thứ tự ô có thể đổi. Việc này không sao, vì mọi model được xuất lại cùng lúc. Model nào có màu cần giữ cố định thì thêm màu đó vào `THEME`.
