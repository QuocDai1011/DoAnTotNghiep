# Mushroom Hollow – Lộ trình thực hiện

> Phiên bản 1.0 · 21/11/2026
> Tổng hợp từ GDD, TDD, Kế hoạch dự án, Đề cương báo cáo và file trả lời **Câu hỏi cần chốt.docx**.
> Nếu tài liệu này khác PDF gốc thì **tài liệu này được ưu tiên** (xem mục 3).

---

## 1. Cách dùng tài liệu và quy trình duyệt

- Dự án gồm **6 giai đoạn**. Mỗi giai đoạn chia thành các **gói việc**, mỗi gói tương ứng khoảng 1 tuần.
- Mỗi gói việc đi qua 5 bước:
  1. Claude viết code cho gói việc đó, trên nhánh `feature/<tên>`.
  2. Claude báo lại: danh sách file đã thêm/sửa, cách kiểm tra (scene nào, bấm gì, test nào) và những điểm còn hạn chế.
  3. Bạn mở Unity, kiểm tra và duyệt. Nếu chưa ổn thì ghi góp ý, Claude sửa rồi quay lại bước 2.
  4. Khi đã ổn: tick `[x]` vào gói việc, ghi ngày duyệt ở mục 11, gộp nhánh vào `main`.
  5. Chỉ chuyển sang gói tiếp theo sau khi gói hiện tại đã được duyệt.
- Cuối mỗi giai đoạn: kiểm tra **tiêu chí mốc trên bản build** (không kiểm tra trong Editor), gắn tag Git và gửi build cho GVHD.
- Mỗi tính năng mới đều chụp ảnh hoặc quay GIF, lưu vào `docs/devlog/` để dùng cho báo cáo.

---

## 2. Quyết định đã chốt

| # | Chủ đề | Quyết định |
|---|---|---|
| 1 | Đồng bộ di chuyển | Mỗi người chơi giữ quyền (StateAuthority) với nhân vật của mình. Kỹ năng và sát thương được gửi tới máy đang giữ quyền của mục tiêu. `PlayerInputData` chỉ dùng để tách input khỏi logic, **không gửi lên mạng** |
| 2 | Số phòng mỗi tầng | **10–12 phòng**: đường chính 6–7 phòng (tính cả Bắt đầu và Boss), 3 nhánh dài 1–2 phòng. Mọi con số nằm trong `FloorConfig` |
| 3 | Phím Space | Là kỹ năng riêng của từng lớp (Lao Tới / Nhảy Lùi / Dịch Chuyển). Cả ba đều có **0,2 s bất tử**. Nâng cấp "+1 lướt né" ở Thợ Rèn thêm 1 lượt dùng tích trữ (charge) |
| 4 | Phụ thuộc giữa các tầng code | `Data ← Core ← Gameplay ← Network ← UI` (mũi tên đọc là "được dùng bởi"). Mỗi tầng là một Assembly Definition riêng |
| 5 | Playtest | Tuần 10, tuần 19, tuần 23 |
| 6 | Tag Git | `v0.1-prototype`, `v0.2-vslice`, `v0.3-alpha`, `v0.4-coop`, `v0.5-beta`, `v1.0` |
| 7 | Phước lành | Mỗi phước lành có **2 cấp**. Phần thưởng phòng chiến đấu: khoảng **30%** là phước lành, **70%** là vật phẩm |
| 8 | Vua Slime Mốc | Chuyển sang phase 2 khi còn **30% máu**. Ba slime con **dùng chung** thanh máu của boss |
| 9 | Công thức sát thương | Mọi % tăng sát thương (nội tại, vật phẩm, Thợ Rèn) cộng chung vào ΣM. R (giảm sát thương) lấy **giá trị lớn nhất**, không cộng dồn |
| 10 | Khách thoát giữa run | Giữ 60% Bào Tử, giống khi gục ngã. Nhiệm vụ được tính cho mọi người chơi |
| 11 | Hồn ma | Di chuyển tự do, không tấn công được, quái không nhắm vào |
| 12 | Thư viện | **Photon Fusion 2 – Shared Mode** (thay cho NGO + UGS), uGUI + TextMeshPro, Newtonsoft Json, DOTween, Behavior Tree tự viết |
| 13 | Asset | Nguồn chính là **KayKit**; thiếu thì bổ sung từ Quaternius. Tất cả đều dùng chung 1 palette texture |
| 14 | Repo và package | Gốc repo đặt ở `DoAnTotNghiep/` (chứa cả `docs/` và `DoAnTotNghiep_Source/`). Khóa phiên bản unity-mcp. Gỡ Visual Scripting |
| 15 | Lịch | Tuần 1 bắt đầu thứ Hai **23/11/2026**. Nghỉ Tết vào **tuần 11** (01–07/02/2027). Tầng 2 dời sang tuần 12 |
| 16 | Cách làm việc | Claude code từng gói việc, bạn duyệt xong mới làm gói tiếp theo |
| – | Co-op | Phòng chạy trên Photon Cloud. Khi người mở phòng thoát, quyền Master Client tự chuyển sang người khác và game tiếp tục, không bị gián đoạn |

---

## 3. Thay đổi so với tài liệu gốc

Khi viết báo cáo, cần sửa lại các phần sau trong tài liệu gốc.

### 3.1 Mạng: NGO + Relay/Lobby → Photon Fusion 2 Shared Mode
Ảnh hưởng tới TDD mục 1, mục 7, mục 10 và Kế hoạch tuần 16–19.

| Nội dung | Tài liệu gốc (NGO) | Bây giờ (Fusion 2 Shared) |
|---|---|---|
| Ai giữ trạng thái chung | Máy host | **Master Client**: Photon tự chọn, tự chuyển khi người đó thoát |
| Tạo / vào phòng | UGS Lobby + Relay join code | `NetworkRunner.StartGame(GameMode.Shared, SessionName = mã 6 ký tự)` |
| Chơi đơn | NGO host cục bộ | `GameMode.Single`, vẫn dùng chung một đường code với co-op |
| Vị trí người chơi | NetworkTransform owner-authoritative | `NetworkTransform`, StateAuthority là chính người chơi |
| Máu người chơi | Host quyết định | Chính máy người chơi giữ (`[Networked]` trên `NetHealth`) |
| Quái, AI, cửa phòng, đợt quái | Chạy trên host | **Master Client object**: AI chỉ chạy ở Master Client, quyền tự chuyển khi người đó thoát |
| Gây sát thương lên quái | ServerRpc | RPC gửi tới StateAuthority của quái |
| Seed tầng | Host gửi | Biến `[Networked]` trên đối tượng `NetRunState` |
| Bảng chọn phần thưởng | Host sinh, ClientRpc | Master Client sinh theo LootSeed, mỗi máy tự hiển thị bảng của mình |
| Test trên 1 máy | Multiplayer Play Mode | **Multi-Peer Mode** của Fusion |
| Giả lập độ trễ | Network Simulator | Network Conditions trong `NetworkProjectConfig` |

### 3.2 GDD mục 8: xử lý ngắt kết nối
- ~~Host mất mạng → run kết thúc cho cả đội.~~
- **Mới:** người mở phòng (Master Client) thoát thì quyền chuyển sang người khác và game tiếp tục. Nếu chỉ còn 1 người, người đó chơi tiếp như chơi đơn.
- Người thoát giữ 60% Bào Tử. Có thể vào lại nếu phòng vẫn còn mở.
- Tiến độ cốt truyện: tính cho mọi người đang có mặt khi boss bị hạ.

### 3.3 Đề cương báo cáo
- Đóng góp thứ nhất sửa thành: "Kiến trúc dùng chung một đường code cho chơi đơn (`GameMode.Single`) và co-op (`GameMode.Shared`)".
- Chương 2 thêm phần lý thuyết: mô hình Shared Authority / Master Client, so sánh với Host-Client và Dedicated Server.
- Thêm câu hỏi bảo vệ dự kiến: "Tại sao chọn Shared Mode?" → không cần thuê server, người mở phòng thoát thì game vẫn tiếp tục, phù hợp với game co-op giữa bạn bè.
- Dedicated server tự vận hành **vẫn nằm ngoài phạm vi**, vì phòng chạy trên hạ tầng Photon Cloud.

### 3.4 Rủi ro mới
| Rủi ro | Phương án |
|---|---|
| Cần tài khoản Photon và App ID (Fusion) | Tạo ngay ở tuần 1, lưu trong `PhotonAppSettings`, **không commit App ID công khai** nếu repo để public |
| Gói miễn phí giới hạn 20 CCU | Đủ cho phát triển, playtest và buổi bảo vệ |
| Fusion SDK cài qua `.unitypackage`, không qua UPM | Ghi rõ phiên bản trong README, không nâng cấp giữa chừng |
| Shared Mode không chống gian lận | Co-op giữa bạn bè, không có xếp hạng; chống gian lận nằm ngoài phạm vi |

### 3.5 Các sửa đổi khác
- Sơ đồ kiến trúc TDD mục 2: đổi thứ tự các tầng theo quyết định 4.
- Kế hoạch: đổi tuần nghỉ Tết từ 12 sang 11.
- GDD: chỉnh số phòng mỗi tầng, cơ chế Space, phước lành 2 cấp, ngưỡng phase của Vua Slime.
- TDD mục 6 bước 3: vi phạm ràng buộc thì sinh lại với seed con **Hash(seed, lần thử)** thay cho "seed + 1" (seed + 1 làm các seed liền nhau trùng tầng: 100 seed chỉ ra 76 tầng khác nhau). Khoảng 9% seed phải sinh lại, tối đa 3 lần (đo trên 1.000 seed).
- GDD mục 6: cuối nhánh luôn có đúng 1 Cửa hàng, các ô còn lại theo trọng số Rương 45 / Sự kiện 30 / Suối 25; "cạnh nhau" hiểu là kề nhau trên lưới.
- TDD mục 4 (Ability System): đòn thường (chuỗi chém, bắn tên, tia) là component chạy mỗi khung hình (`IPrimaryAttack`), 3 kỹ năng còn lại là `AbilityDefinition` (ScriptableObject); TDD tách AbilityDefinition/AbilityBehaviour, ở đây gộp thành một cây kế thừa SO.
- GDD mục 4: kích thước vùng kỹ năng ("vùng 4 m"…) là **đường kính**; Thân Rễ "+20% giáp" là cộng thẳng (15% → 35%).
- TDD mục 5: Behavior Tree của boss chạy **mỗi khung hình** (chỉ một boss nên rẻ, đòn cần chính xác theo khung hình); FSM quái thường vẫn 10 lần/giây.
- TDD mục 5 (cây Nhện Pha Lê): trong mỗi phase, các chiêu có hồi chiêu đứng **trước** cú cắn và cú cắn có hồi 1 s. Nếu để cắn trước như sơ đồ rút gọn, người chơi đứng sát thì boss cắn liên tục, không bao giờ dùng chiêu khác (test phát hiện). Mỗi đòn đặt cờ "đang bận" nên chỉ chết/choáng/đổi phase được chen ngang.
- GDD mục 5 (Nhện Pha Lê): đổi phase ở 60% và 25% (theo GDD/TDD; Vua Slime giữ 30% theo quyết định 8). Phase 1 "mọc pha lê" dùng chính pha lê nổ của tầng (vật cản NavMeshObstacle Carve, đánh vào sẽ nổ – dụ boss lao vào pha lê được). Phase 3 "pha lê phản chiếu tia sáng": 4 tia quét xoay quanh boss, khe giữa các tia để né.
- GDD mục 5 (Dơi Đêm): "bổ nhào theo nhóm 3 con" làm bằng cách cho Dơi xuất hiện theo nhóm 3 (giá 4 điểm ngân sách cho cả nhóm) với cùng nhịp hồi chiêu; vẫn tuân giới hạn 2 quái cận chiến tấn công cùng lúc một người.
- GDD mục 5 (Pháp Sư Pha Lê): khiên hấp thụ 40 sát thương, tồn tại 6 s, mỗi 8 s một lần, che cho đồng minh mất máu nhiều nhất trong 10 m (không cho chính mình); không có ai để che thì bắn mảnh pha lê. Quái Support đứng xa như quái bắn xa (không giành "vé" cận chiến).
- GDD mục 3: hệ số chỉ số theo tầng (máu ×1,6, sát thương ×1,3 ở Tầng 2) áp cho quái thường, không áp cho boss (boss có chỉ số riêng theo bảng GDD). Ngân sách đợt Tầng 2 = 13.
- Mối nguy Tầng 2 (chốt 28/11/2026): pha lê nổ khi bị đánh trúng (vòng đỏ 1 s, nổ 3 m, trúng cả người lẫn quái, kích nổ dây chuyền); sàn trơn chỉ ảnh hưởng người chơi.
- Tầng 3 (chốt 28/11/2026): 16 phòng mẫu dùng lại bố cục Tầng 2, đổi bộ đồ vật (bẫy rễ thay pha lê nổ, vũng nhựa thay sàn băng, cây trơ cành/bụi thay cột/pha lê). Bẫy rễ đâm lặp lại mỗi 4 s, trúng cả quái; vũng nhựa làm chậm người chơi 40%.
- GDD mục 5 (Tầng 3): GDD chỉ có 2 quái riêng nên danh sách quái Tầng 3 thêm Slime Mốc, Bọ Cánh Cứng, Dơi Đêm (hệ số ×2,3 máu / ×1,6 sát thương, ngân sách 16). Mẹ Đẻ Mốc tối đa 4 con đang sống, con tính vào dọn phòng, mẹ chết con vẫn còn. Cung Thủ Rễ lần nào ra đòn cũng chui đất → trồi lên cách mục tiêu 5,5–8,5 m → bắn 3 mũi tỏa 28°.
- GDD mục 5 (Trái Tim Mốc): đổi phase 60%/25%. P1 rễ đâm theo hàng (xen 3 hàng tỏa quạt); P2 thêm triệu hồi quái Tầng 1–2 (mỗi 12 s 2 con, tối đa 4) + đạn mốc xoắn ốc 3 nhánh; P3 vòng mốc co từ 11,5 m về 5 m trong 18 s (ngoài vòng mất 8 máu/0,5 s), mọi hồi chiêu ×0,5. Hạ boss thì quái triệu hồi chết theo.
- T14 (chốt 29/11/2026): tiến trình vĩnh viễn lưu ngay bằng 1 file JSON (Newtonsoft, `persistentDataPath/meta.json`, ghi qua file tạm) sau giao diện `IMetaStore`; T15 thay bằng SaveService 3 khe + bak + migration. Vào game ở làng (scene Village đứng đầu Build Settings); chọn lớp ở tượng Cây Mẹ (run dùng luôn, không hỏi lại); hết run có nút "Về làng". Khóa sẵn 4 vật phẩm (Vỏ Ốc Gai 80, Mắt Bão 100, Bào Tử Lửa 100, Nhẫn Hào Quang 150) cho Cô Bán Thuốc mở; T15 thêm vật phẩm mới vào danh sách mở khóa.
- GDD mục 7: "Bắt đầu run với 1 quả máu" làm thành quả máu tự dùng khi máu dưới 30% (hồi 40%), không thêm phím. Thưởng nhiệm vụ cộng thẳng vào kho ngay khi xong (không bị mất 40% khi gục ngã). Nhiệm vụ chọn xoay vòng tất định trong 15 mẫu.
- T15 (chốt 29/11/2026): SaveService 3 khe (`slot1..3.json`, ghi qua `.tmp`, giữ `.bak`, đọc `.bak` khi file chính hỏng, `Version` + migration v1→v2); `meta.json` của T14 tự nhập vào khe 1. MainMenu tối giản (chọn khe / chơi mới / xóa khe) đứng đầu Build Settings; bấm Play thẳng ở Village/Dungeon dùng khe 1. Theo đúng GDD: 12 vật phẩm gốc có sẵn (mở lại 4 món đã khóa ở T14), 18 vật phẩm mới phải mở khóa (50–150 Bào Tử, bảng Cô Bán Thuốc chia trang). Tinh anh: phòng Tinh anh mỗi đợt 1 con, phòng thường Tầng 2–3 10% (1 con ở đợt cuối); Khiên Phản = mỗi 5 s bật khiên 1 s chặn đòn và phản 50% sát thương; tinh anh rơi Hạt Vàng ×3 + 3.
- T16 (chốt 29/11/2026): Fusion 2.1.2 cài từ file `.unitypackage`, region cố định `asia`; sảnh đặt ở **Đá Liên Lạc giữa làng** (không có màn sảnh riêng). Chơi đơn chưa chạy qua `GameMode.Single` (dời sang T17, cùng lúc với nhân vật mạng; `StartSingle()` đã có và đã test). Chưa có nhân vật mạng: sau khi chủ phòng mở cổng, mỗi máy chạy run riêng với cùng seed (cùng bản đồ) cho tới T17. Asmdef `MushroomHollow.Network` được Fusion weave và bật `allowUnsafeCode` (yêu cầu của Fusion cho RPC); define `FUSION_DISABLE_ADDRESSABLES` vì project không dùng scene Addressables.
- T17 (chốt 29/11/2026): nhân vật cục bộ giữ nguyên, mỗi người thêm 1 NetworkObject **NetPlayer** chép vị trí/hướng/hoạt ảnh/máu; máy khác thấy **proxy** có Health để quái nhắm (thấy nhau cả ở làng lẫn hầm). Quái đồng bộ kiểu **ảnh chụp phòng**: mọi máy tự sinh cùng quái từ seed (cùng thứ tự, cùng ID), **NetRoomState** của Master gửi mảng trạng thái quái, máy khác nội suy; sát thương lên quái gửi RPC tới Master. Đòn quái do Master phát hiện, trúng proxy thì RPC tới chủ nhân vật trừ máu. Phạm vi: Tầng 1 + tinh anh + đạn quái + boss Vua Slime; chơi đơn chạy qua `GameMode.Single`. Phần thưởng riêng, cổng sang tầng, gục/cứu để T18.
- T18 (chốt 29/11/2026): cửa sang phòng mới và cổng xuống tầng mở theo luật cửa thì **kéo cả đội qua** (kể cả hồn ma). Gục: nằm yên, không đi/đánh, quái bỏ qua, cứu xong hồi 30% máu; không còn ai đứng (tất cả gục/hồn ma) thì cả đội thua; chơi đơn giữ nguyên chết là thua. Đạn và hiệu ứng kỹ năng của người chơi khác làm trong T18: gửi sự kiện bắn, máy khác tự mô phỏng hình ảnh, không gây sát thương.
- T18 bổ sung (chốt 29/11/2026): đồng bộ luôn 2 boss Tầng 2–3 trong T18 để đạt đầu ra "chơi trọn 1 run 2 người". Boss con rối diễn lại chiêu bằng id chiêu + điểm mục tiêu + seed (chiêu dùng bộ ngẫu nhiên riêng theo seed). Phần thưởng, Hạt Vàng, cửa hàng: mỗi máy tự sinh cho người chơi của mình (đã là "phần thưởng riêng").
- T19 (chốt 30/11/2026): khách rớt mạng giữa run được **vào lại đúng run** (nhập lại mã) – xuống thẳng tầng hiện tại của nhóm, đứng cạnh đồng đội, giữ lớp; vật phẩm trong run đã mất thì chơi tiếp không có. Kiểm thử tự động: Editor + 3 bản build bot (1 chủ phòng + 2 khách), tắt chủ phòng giữa trận để thử chuyển Master; trễ 150 ms bằng Network Conditions của Fusion; đo băng thông bằng thống kê Fusion. Playtest 2 do người dùng tự tổ chức sau với bản build v0.4-coop; T19 không chờ kết quả playtest để duyệt.

---

## 4. Tổng quan 6 giai đoạn

| GĐ | Tên | Tuần | Thời gian | Mốc | Tag |
|---|---|---|---|---|---|
| 1 | Prototype | 1–4 | 23/11 – 20/12/2026 | M1 | `v0.1-prototype` |
| 2 | Vertical slice | 5–10 | 21/12/2026 – 31/01/2027 | M2 | `v0.2-vslice` |
| 3 | Đủ nội dung | 11–15 | 01/02 – 07/03/2027 | M3 Alpha | `v0.3-alpha` |
| 4 | Co-op (Fusion 2) | 16–19 | 08/03 – 04/04/2027 | M4 | `v0.4-coop` |
| 5 | Hoàn thiện | 20–23 | 05/04 – 02/05/2027 | M5 Beta | `v0.5-beta` |
| 6 | Báo cáo | 24–26 | 03/05 – 23/05/2027 | M6 Nộp | `v1.0` |

Ngân sách thời gian: khoảng 25 giờ mỗi tuần. Co-op được xếp sau khi game đã phá đảo được một mình.

---

## 5. Giai đoạn 1 – Prototype (Tuần 1–4)

**Mục tiêu:** điều khiển được nhân vật, đánh được 2 loại quái trong 1 phòng, và nền móng kiến trúc đã sẵn sàng cho mạng.

### [x] T1 · 23/11 – Nền móng project
- Khởi tạo Git ở `DoAnTotNghiep/`, kèm Git LFS (`*.fbx *.png *.wav *.psd`) và `.gitignore` chuẩn cho Unity.
- Cài và khóa phiên bản các package: Cinemachine, Newtonsoft Json (`com.unity.nuget.newtonsoft-json`), Localization, DOTween. Khóa unity-mcp về một commit cụ thể. Gỡ Visual Scripting.
- Tạo tài khoản Photon và App ID Fusion (chưa cài SDK ở bước này).
- Dựng cây thư mục `Assets/_Project/` theo TDD mục 3.
- Tạo các asmdef: `MushroomHollow.Data`, `.Core`, `.Gameplay`, `.Network`, `.UI`, `.Editor`, `.Tests.EditMode`, `.Tests.PlayMode`.
- Code phần Core: `EventBus`, `SeededRandom`, `PoolService` (bọc `UnityEngine.Pool.ObjectPool<T>`), `GameManager` (state Boot / MainMenu / Hub / Run / RunSummary / Paused).
- Tạo các scene `Boot` và `Sandbox_Combat`.
- **Đầu ra kiểm tra được:** project biên dịch không lỗi; test EditMode cho `SeededRandom` (cùng seed cho cùng dãy số) chạy xanh.

### [x] T2 · 30/11 – Di chuyển và camera
- File `InputSystem_Actions` riêng cho game (bàn phím + tay cầm). Struct `PlayerInputData`, `LocalInputProvider`.
- `PlayerController`:
  - Dùng CharacterController.
  - Xoay hướng nhập 45° theo góc camera.
  - Tăng/giảm tốc trong 0,08 s.
  - Ngắm bằng `Plane.Raycast`; với tay cầm thì ngắm bằng cần phải, có hỗ trợ ngắm nhẹ.
- Camera isometric dùng Cinemachine, góc cố định 45°.
- Kỹ năng Space mẫu (Lao Tới) có 0,2 s bất tử, theo quyết định 3.
- **Đầu ra kiểm tra được:** nhân vật chạy và né trong phòng thử, điều khiển được bằng cả phím và tay cầm.

### [x] T3 · 07/12 – Chiến đấu cơ bản
- `DamageInfo`, `DamageCalculator.Compute`: hàm thuần, theo công thức ở TDD mục 4 và quyết định 9.
- `Health`, `Hitbox` (dùng `OverlapSphereNonAlloc`), `Hurtbox`, `Knockback`. Thiết lập Layer Collision Matrix.
- Combo 3 nhát của Kiếm Sĩ Nấm (dùng model tạm từ KayKit).
- Game feel: hit-stop 50–80 ms, nháy trắng, số sát thương bay lên (lấy từ pool), rung camera bằng Cinemachine Impulse.
- Test EditMode cho sát thương: trần giáp 75%, sát thương tối thiểu 1, hệ số chí mạng, R lấy giá trị lớn nhất.
- **Đầu ra kiểm tra được:** đánh hình nộm thấy hit-stop và số sát thương; test chạy xanh.

### [x] T4 · 14/12 – AI quái đầu tiên
- `IState`, `StateMachine` (bảng chuyển trạng thái, có `AddAny`).
- 8 trạng thái: Xuất hiện, Tuần tra, Truy đuổi, Tấn công, Hồi chiêu, Lùi giãn cách, Bị choáng, Chết.
- `EnemyBrain` cập nhật 10 lần/giây. `Perception` (bình phương khoảng cách + raycast tầm nhìn). `AttackToken`.
- `EnemyDefinition` (ScriptableObject). Quái Slime Mốc (tách đôi khi chết) và Nấm Phun Bào Tử (3 quả cầu hình quạt + vũng độc).
- `NavMeshSurface` cho phòng thử. `WaveSpawner` với 2 đợt quái; quái xuất hiện kèm hiệu ứng 0,8 s.
- Test EditMode cho FSM: chết được từ mọi trạng thái; hết hồi chiêu thì quay về Truy đuổi.
- **Đầu ra kiểm tra được:** dọn được 1 phòng có 2 đợt quái.

### Tiêu chí M1 (kiểm tra trên bản build)
- [ ] Di chuyển, ngắm, lướt né, combo 3 nhát hoạt động bằng cả phím và tay cầm
- [ ] 2 loại quái dùng FSM, tìm đường bằng NavMesh
- [ ] Không gọi `Instantiate` trong lúc chiến đấu (mọi thứ lấy từ pool)

**Rủi ro riêng:** asset KayKit chưa có hoạt ảnh phù hợp → dùng Mixamo và retarget qua Humanoid.

---

## 6. Giai đoạn 2 – Vertical slice (Tuần 5–10)

**Mục tiêu:** Tầng 1 trọn vẹn: sinh màn theo seed, chơi được 3 lớp, có vật phẩm và boss 1.

### [x] T5 · 21/12 – Thuật toán sinh màn
- `RunContext` với `FloorSeed`, `SpawnSeed`, `LootSeed`.
- `RoomGraph` và `DungeonGenerator`:
  - Bước 1: random walk có backtrack.
  - Bước 2: mọc nhánh, đồ thị là cây.
  - Bước 3: BFS để gán loại phòng.
  - Kiểm tra ràng buộc; vi phạm thì sinh lại với seed+1, tối đa 10 lần.
- `FloorConfig`: đường chính 6–7 phòng, 3 nhánh dài 1–2 phòng, tổng 10–12 phòng.
- Cửa sổ Editor **Dungeon Preview**: nhập seed và xem sơ đồ.
- Test EditMode với 1.000 seed: tất cả hợp lệ, cùng seed cho cùng đồ thị, Boss xa Bắt đầu nhất. Ghi lại thời gian trung bình.
- **Đầu ra kiểm tra được:** 1.000/1.000 seed hợp lệ; thời gian sinh 1 tầng dưới 500 ms.

### [x] T6 · 28/12 – Ghép phòng
- `RoomTemplate` (ScriptableObject + prefab). Mặt nạ cửa 4 bit; cửa không dùng thì xây tường chắn.
- Đặt phòng theo lưới 30 m, có hành lang và `NavMeshLink`.
- `RoomManager`: vào phòng thì khóa cửa, dọn sạch thì mở cửa và hiện biểu tượng phòng kế tiếp. Chỉ bật phòng hiện tại và các phòng kề.
- Phòng mẫu tạm cho Tầng 1 (dùng khối thô trước, thay asset sau).
- Test PlayMode: vào phòng → cửa khóa → giết hết quái → cửa mở.
- **Đầu ra kiểm tra được:** đi hết một tầng sinh ngẫu nhiên.

### [x] T7 · 04/01 – Ability System và 3 lớp nhân vật
- `AbilityDefinition`, `AbilityBehaviour`, `AbilityRunner` (4 ô kỹ năng, input buffer 0,15 s, charge), `AbilityContext` có modifier.
- `ClassDefinition` cho 3 lớp: Kiếm Sĩ (Khiên Mũ Nấm, Đại Chấn, nội tại Thân Rễ), Cung Thủ, Pháp Sư.
- Hệ năng lượng: Nộ, Tập Trung, Mana.
- `StatusEffectHandler`: Cháy, Độc, Chậm, Choáng, Khiêu khích (dữ liệu thuần, chỉ chạy trong một vòng Update).
- **Đầu ra kiểm tra được:** chơi được cả 3 lớp, mỗi lớp đủ 4 hành động.

### [x] T8 · 11/01 – Vật phẩm, phước lành và tiền
- `ItemDefinition`, `ItemEffect` (các lớp con `StatModifier`, `OnHitProc`, `OnKillHeal`, …), `Inventory` có cộng dồn.
- `BoonDefinition` có 2 cấp; gắn vào kỹ năng qua modifier.
- Bảng chọn thưởng (3 thẻ) với tỉ lệ phước lành/vật phẩm là 30/70. Hạt Vàng và rơi đồ. `GameDatabase` để tra cứu theo id.
- **Đầu ra kiểm tra được:** 12 vật phẩm và 6 phước lành hoạt động; test cộng dồn chạy xanh.

### [x] T9 · 18/01 – Behavior Tree và boss 1
- Các nút BT: Selector, Sequence, Parallel, Inverter, Cooldown, Condition, Wait, Action, cùng `Blackboard`.
- Cửa sổ Editor **BT Debugger**: tô màu nút theo trạng thái Success / Failure / Running.
- Boss **Vua Slime Mốc**:
  - Phase 1: nhảy đập tạo sóng chấn, bắn 8 giọt nhớt.
  - Khi còn **30%** máu: bất tử 0,5 s, rồi sang phase 2.
  - Phase 2: tách thành 3 slime dùng chung thanh máu, chỉ bị thương khi chúng gom lại.
- Quái Bọ Cánh Cứng (giáp phía trước).
- **Đầu ra kiểm tra được:** đánh được boss 2 phase.

### [x] T10 · 25/01 – Tầng 1 trọn vẹn và Playtest 1
- HUD (máu, năng lượng, 4 ô kỹ năng, Hạt Vàng, máu boss), minimap, phòng cửa hàng, rương, suối.
- Màn chết và màn kết thúc run. Ghi log CSV cho mỗi run.
- Phím debug: nhảy tới phòng bất kỳ, bất tử, thêm tiền.
- **Playtest 1** với 5 người, có ghi nhận.
- **Đầu ra kiểm tra được:** M2.

### Tiêu chí M2 (kiểm tra trên bản build)
- [ ] Tầng 1 sinh từ seed; cùng seed cho cùng bản đồ
- [ ] 3 lớp chơi được, mỗi lớp 4 hành động
- [ ] Boss 1 dùng Behavior Tree, có 2 phase
- [ ] Đã playtest với 5 người, có ghi nhận

**Rủi ro riêng:** sinh màn bị lỗi hoặc phòng chồng nhau → dùng lưới ô cố định; test 1.000 seed là chốt chặn.

---

## 7. Giai đoạn 3 – Đủ nội dung (Tuần 11–15)

**Mục tiêu:** đủ 3 tầng, có làng và nâng cấp vĩnh viễn, lưu được game. Phá đảo được khi chơi một mình.

### [ ] T11 · 01/02 – Nghỉ Tết
- Chỉ làm việc nhẹ: chọn asset KayKit cho Tầng 2–3, ép về cùng palette 256×256 bằng Blender.
- Đã làm (28/11/2026, làm sớm thành gói riêng): xem `docs/Bảng màu chung.md`. Script `art/tools/mh_palette.py`, material `M_MH_Palette`, menu *Mushroom Hollow/Art/Apply Palette Material*, test `PaletteTests`.

### [ ] T12 · 08/02 – Tầng 2: Hang Pha Lê
- Quái: Dơi Đêm, Pháp Sư Pha Lê (khiên cho đồng minh), Golem Đá Nhỏ.
- Khoảng 14 phòng mẫu. Mối nguy môi trường: sàn trơn, pha lê nổ (`NavMeshObstacle` có Carve).
- Boss **Nhện Pha Lê** dùng BT 3 phase, chuyển phase ở 60% và 25% máu.
- **Đầu ra kiểm tra được:** Tầng 2 chơi được.

### [ ] T13 · 15/02 – Tầng 3: Lõi Cây Mẹ
- Quái: Cung Thủ Rễ, Mẹ Đẻ Mốc. Phòng mẫu (có thể dùng lại phòng Tầng 2 rồi đổi màu).
- Mối nguy: vũng nhựa, rễ đâm từ dưới đất.
- Boss **Trái Tim Mốc** 3 phase. Hệ số chỉ số quái theo tầng.
- **Đầu ra kiểm tra được:** Tầng 3 chơi được; chơi trọn 3 tầng liền mạch.

### [ ] T14 · 22/02 – Làng và tiến trình vĩnh viễn
- Scene Village. 4 NPC: Bà Già Rêu, Thợ Rèn, Cô Bán Thuốc, Chú Ốc Sên.
- Các nâng cấp vĩnh viễn theo bảng trong GDD mục 7. Bào Tử: giữ 100% khi thắng, 60% khi gục ngã.
- Nhiệm vụ: 3 nhiệm vụ cùng lúc. Hội thoại ngắn mở dần theo tiến độ cốt truyện.
- **Đầu ra kiểm tra được:** vòng lặp "về làng → mạnh hơn" hoạt động.

### [ ] T15 · 01/03 – Lưu game và Alpha
- `SaveService`:
  - Dùng Newtonsoft Json; 3 khe lưu.
  - Ghi an toàn: ghi ra `.tmp`, đổi tên đè lên file chính, giữ bản `.bak`.
  - Có trường `version` và hàm migration.
- Đủ 30 vật phẩm. Quái tinh anh với 4 thuộc tính ngẫu nhiên.
- Test lưu game: lưu rồi đọc ra giống hệt; file hỏng thì dùng bản `.bak`.
- **Đầu ra kiểm tra được:** M3.

### Tiêu chí M3 (kiểm tra trên bản build)
- [ ] Phá đảo 3 tầng một mình trong 25–40 phút
- [ ] Về làng, mua nâng cấp, lưu và tải lại đúng
- [ ] Toàn bộ test tự động chạy xanh

**Rủi ro riêng:** giai đoạn này mất 1 tuần vì Tết nên rất chật. Nếu hết tuần 13 chưa xong Tầng 2 thì cắt theo thứ tự trong Kế hoạch mục 4: cắt nội dung Mở rộng → cắt Mốc Lan Rộng và nhiệm vụ → giảm số quái và vật phẩm.

---

## 8. Giai đoạn 4 – Co-op với Photon Fusion 2 Shared Mode (Tuần 16–19)

**Mục tiêu:** 2–4 người chơi trọn 1 run qua Internet. Người mở phòng thoát thì những người còn lại vẫn chơi tiếp.

### [ ] T16 · 08/03 – Kết nối và sảnh
- Import Fusion 2 SDK, khóa phiên bản, cấu hình App ID.
- `NetBootstrap`: chọn `GameMode.Single` hoặc `GameMode.Shared`. (Đưa chơi đơn sang chạy qua `GameMode.Single`: dời sang T17, chốt 29/11/2026.)
- "Tạo phòng" sinh mã 6 ký tự làm `SessionName`; "Vào phòng" nhập mã. Người chơi vào cùng làng.
- Sảnh co-op: danh sách người chơi, chọn lớp ở Tượng Lớp, nút Sẵn sàng. Master Client đưa cả đội vào hầm ngục.
- **Đầu ra kiểm tra được:** 2 máy vào cùng làng bằng mã.

### [ ] T17 · 15/03 – Đồng bộ gameplay
- Đưa chế độ chơi đơn sang chạy qua `GameMode.Single` (dời từ T16): một đường code chung cho chơi đơn và co-op.
- `NetPlayer`: `NetworkTransform` do chính người chơi giữ quyền; nén vị trí về 2 trục. `NetHealth`. RPC phát hiệu ứng kỹ năng.
- `NetRunState` (Master Client object) giữ seed, tầng hiện tại và trạng thái phòng. Mỗi máy tự sinh bản đồ từ seed.
- Quái là Master Client object: AI chỉ chạy ở Master Client; máy khác nhận vị trí và trạng thái hoạt ảnh.
- Gây sát thương lên quái bằng RPC tới StateAuthority. Đạn chỉ gửi sự kiện "bắn", mỗi máy tự mô phỏng hình ảnh.
- **Đầu ra kiểm tra được:** 2 người dọn được 1 tầng.

### [ ] T18 · 22/03 – Luật chơi co-op
- Gục: 15 s, đồng đội giữ E 3 s để cứu. Quá thời gian thì thành hồn ma (quyết định 11); hồn ma hồi sinh khi đội dọn xong phòng.
- Mỗi người có bảng chọn phần thưởng riêng. Tiền riêng; cửa hàng giới hạn mỗi người mua 1 lần mỗi món.
- Độ khó tăng theo số người (máu ×1,0 / 1,7 / 2,3 / 2,9; thêm quái mỗi đợt). Boss đổi mục tiêu mỗi 8 s.
- Luật cửa: mở khi cả đội đứng trong vùng cửa 2 s, hoặc khi một người đứng đó 10 s. Ping bằng chuột giữa. Viền màu và mũi tên chỉ hướng đồng đội.
- **Đầu ra kiểm tra được:** chơi trọn 1 run 2 người.

### [ ] T19 · 29/03 – Ổn định và Playtest 2
- Chơi 4 người.
- Master Client thoát giữa trận: quyền chuyển sang người khác, AI và phòng tiếp tục chạy.
- Khách thoát hoặc vào lại. Độ khó giảm theo số người còn lại.
- Giả lập độ trễ 150 ms và mất gói 1–3%. Đo băng thông.
- Bảng F3 hiển thị FPS và ping.
- **Playtest 2**.
- **Đầu ra kiểm tra được:** M4.

### Danh sách test co-op (thay cho TDD mục 10)
- [ ] 2, 3, 4 người vào phòng bằng mã và thấy nhau ở làng
- [ ] Tất cả máy sinh ra cùng bản đồ từ seed
- [ ] Máu quái và máu người chơi khớp nhau trên mọi máy
- [ ] Cứu đồng đội đang Gục hoạt động; hồn ma hồi sinh khi đội dọn xong phòng
- [ ] Mỗi người có bảng chọn phần thưởng riêng
- [ ] Khách thoát giữa trận: game tiếp tục, độ khó giảm, khách giữ 60% Bào Tử
- [ ] **Người mở phòng thoát: game tiếp tục, không bị gián đoạn**
- [ ] Chơi ổn định với độ trễ giả lập 150 ms

### Tiêu chí M4 (kiểm tra trên bản build)
- [ ] 4 người trên 4 máy khác mạng chơi trọn 1 run
- [ ] Toàn bộ danh sách test co-op ở trên đạt
- [ ] Băng thông dưới 30 KB/s mỗi người

**Rủi ro riêng:** co-op mất hơn 4 tuần. Dấu hiệu sớm: hết tuần 17 mà 2 người chưa dọn được 1 tầng. Phương án: giảm xuống 2 người và lấy 1 tuần từ Giai đoạn 5.

---

## 9. Giai đoạn 5 – Hoàn thiện (Tuần 20–23)

**Mục tiêu:** game mượt, có đủ âm thanh và giao diện, người mới tự chơi được.

### [ ] T20 · 05/04 – Tối ưu lần 1
- Dựng scene `Sandbox_Stress`: 40 quái, 4 người chơi giả lập.
- Đo trên bản Development Build: 600 khung hình; ghi FPS trung bình, FPS 1% thấp nhất, GC Alloc, số batch.
- Áp dụng: SRP Batcher, GPU Instancing, Static Batching, baked light, chia lượt AI, tách Canvas theo tần suất cập nhật.
- **Đầu ra kiểm tra được:** điền xong cột "trước/sau" trong bảng số liệu ở TDD mục 9.

### [ ] T21 · 12/04 – Âm thanh và hình ảnh
- Audio Mixer với 4 nhóm. Nhạc làng, nhạc chiến đấu theo tầng, nhạc boss, có crossfade.
- Hiệu ứng âm thanh: 3–4 biến thể mỗi âm, cao độ ngẫu nhiên ±5%.
- VFX (Particle System hoặc VFX Graph). Hậu kỳ: Bloom, Color Adjustments theo tầng, Vignette.
- **Đầu ra kiểm tra được:** game có âm thanh đầy đủ.

### [ ] T22 · 19/04 – Menu và trải nghiệm người mới
- Màn hình chính với 3 khe lưu. Cài đặt: âm lượng, đồ họa, FPS, rung màn hình, đổi phím.
- Localization tiếng Việt và tiếng Anh, font Be Vietnam Pro. Tùy chọn cho người mù màu.
- Tutorial lồng trong Tầng 1 ở lần chơi đầu.
- **Đầu ra kiểm tra được:** người mới vào trận trong dưới 60 giây và tự chơi được.

### [ ] T23 · 26/04 – Cân bằng và Beta
- Cân bằng theo log CSV. Sửa lỗi. **Playtest 3** kèm phiếu khảo sát. Đo hiệu năng lần 2.
- **Đầu ra kiểm tra được:** M5, khóa tính năng.

### Tiêu chí M5 (kiểm tra trên bản build)
- [ ] ≥ 60 FPS trên máy cấu hình tối thiểu; bảng số liệu tối ưu đã điền
- [ ] Đủ âm thanh, menu, cài đặt, tiếng Việt và tiếng Anh
- [ ] Không còn lỗi làm hỏng run hoặc mất file lưu

---

## 10. Giai đoạn 6 – Báo cáo (Tuần 24–26)

### [ ] T24 · 03/05
- Viết chương 1–3 của báo cáo, **cập nhật theo mục 3 của tài liệu này** (Fusion Shared, sơ đồ kiến trúc mới).
- Sửa các lỗi nhỏ còn lại.

### [ ] T25 · 10/05
- Viết chương 4–5, kèm số liệu 1.000 seed, số liệu tối ưu và kết quả playtest.
- Quay video demo 3–5 phút. Làm slide (khoảng 18 slide).

### [ ] T26 · 17/05
- Sửa theo góp ý của GVHD và tập thuyết trình.
- Đóng gói build `.zip` kèm hướng dẫn chạy và mã nguồn (không kèm `Library/`). Gắn tag `v1.0`.

### Tiêu chí M6
- [ ] Báo cáo, slide, video demo 3–5 phút, bản build v1.0, mã nguồn

---

## 11. Bảng theo dõi duyệt

| Gói việc | Trạng thái | Ngày duyệt | Ghi chú |
|---|---|---|---|
| T1 Nền móng project | ✅ Đã duyệt | 21/11/2026 | Git để người dùng tự khởi tạo; Fusion SDK để T16, DOTween để T10 |
| T2 Di chuyển và camera | ✅ Đã duyệt | 21/11/2026 | Camera phối cảnh FOV 30°, cách 30 m; lướt theo hướng chạy; hỗ trợ ngắm tay cầm dời sang T4 |
| T3 Chiến đấu cơ bản | ✅ Đã duyệt | 22/11/2026 | Model tạm KayKit (Knight + kiếm/khiên, hình nộm Skeleton Minion) + Animator `AC_Character_Medium` tạo bằng code; số sát thương đỏ khi người chơi bị đánh; bật Run In Background. Test: EditMode 65/65, PlayMode 20/20; chốt: giữ số đỏ, hit-stop cục bộ ở T17, kỹ năng Kiếm Sĩ ở T7, TMP để nguyên |
| T4 AI quái đầu tiên | ✅ Đã duyệt | 22/11/2026 | FSM 8 trạng thái + vé tấn công + chọn mục tiêu theo aggro; Slime Mốc (nhảy, tách đôi) và Nấm Phun (3 cầu độc + vũng độc 3 s), model tự dựng bằng Blender; scene `Sandbox_Room` 2 đợt; hỗ trợ ngắm tay cầm. Test: EditMode 82/82, PlayMode 26/26; chốt giữ nguyên: slime nhỏ 12 máu/5 sát thương, vũng độc 2/0,5 s không cộng dồn, đi xuyên quái, quái bị đánh được lúc xuất hiện |
| **M1** | | | tag `v0.1-prototype` |
| T5 Thuật toán sinh màn | ✅ Đã duyệt | 22/11/2026 | `RunContext` (seed con tầng/quái/rương), `RoomGraph`, `DungeonGenerator` bước 1–3, `FloorConfig` `FLR_Floor1`, cửa sổ Dungeon Preview (menu Mushroom Hollow → Dungeon). 1.000/1.000 seed hợp lệ, trung bình 0,02 ms/tầng, chậm nhất 0,11 ms; khoảng 9% seed phải sinh lại (tối đa 3 lần). Chốt: 1 Cửa hàng chắc chắn + 2 ô cuối nhánh theo trọng số Rương 45/Sự kiện 30/Suối 25; "cạnh nhau" = kề trên lưới; sinh lại dùng Hash(seed, lần thử) thay cho seed+1. Test: EditMode 90/90, PlayMode 26/26 |
| T6 Ghép phòng | ✅ Đã duyệt | 22/11/2026 | 11 phòng mẫu Tầng 1 (khối thô + cây/đá KayKit Forest, NavMesh nướng sẵn trong prefab, không dùng NavMeshLink vì quái không rời phòng); `FloorManager` ghép tầng theo lưới 30 m + hành lang, `RoomManager` khóa/mở cửa, biểu tượng phòng kế tiếp, chỉ bật phòng hiện tại + kề; đợt quái theo ngân sách 10 điểm (SpawnSeed); phòng Boss tạm: 3 đợt ×2 ngân sách + cổng xuống tầng (E). Ghép 1 tầng ≈ 11–50 ms; nướng toàn tầng lúc chạy (để so sánh) ≈ 8–34 ms với khối thô. Scene `Dungeon`. Test: EditMode 95/95, PlayMode 29/29 |
| T7 Ability System + 3 lớp | ✅ Đã duyệt | 22/11/2026 | `AbilityRunner` 4 ô (đòn thường là component, 3 kỹ năng là `AbilityDefinition` SO), hàng chờ nhập 0,15 s, hồi chiêu nhiều lượt, `AbilityContext` + `IAbilityModifier`; 3 lớp (`ClassDefinition` theo bảng GDD mục 4, model KayKit Knight/Ranger/Mage), đổi lớp bằng phím 1/2/3 (chỉ bản thử); Nộ/Tập Trung/Mana; `StatusEffectHandler` (Cháy, Độc, Chậm, Choáng, Khiêu khích). Chốt: năng lượng "đầy sau ~1 phòng" (Nộ +5/nhát, +1 mỗi 2 máu mất, giảm 5/s sau 5 s; Tập Trung +4, từ mũi thứ 3 liên tiếp +8; Mana 8/s); khiên 60 độ bền, hồi 15/s, đi chậm 50%; đỡ đúng lúc chặn 100% + choáng 1 s + phản 100% sát thương, hủy đạn; Độc 4 s làm mới khi thêm tầng; kích thước vùng trong GDD là **đường kính**; Thân Rễ +20% giáp cộng thẳng. Sửa lỗi người dùng báo: tên, tia, Cầu Lửa bay qua đầu slime nhỏ → đạn và tia quét cột thẳng đứng từ tầm tay xuống sát đất. Test: EditMode 101/101, PlayMode 39/39 |
| T8 Vật phẩm, phước lành | ✅ Đã duyệt | 22/11/2026 | 12 vật phẩm (8 của GDD + Kính Lúp Đom Đóm, Túi Hạt Vàng, Bào Tử Lửa, Giáp Vỏ Cây), hiệu ứng lưu bằng `[SerializeReference]`, cộng dồn qua `StatSheet`/`PlayerStats`; 6 phước lành 2 cấp (Vệt Lửa, Chấn Động Lan, Tên Tách, Bẫy Gai, Cầu Nảy, Dịch Chuyển Nổ) sửa con số kỹ năng qua `AbilityContext.Value`; dọn phòng → quả cầu thưởng (30% phước lành / 70% vật phẩm, độ hiếm 60/30/10, Tinh anh & Boss từ Hiếm, phòng Rương 3 vật phẩm) → E → bảng 3 thẻ uGUI+TMP; Hạt Vàng 1–5/quái tự hút trong 3 m, quả máu 10%; `GameDatabase` tra theo id. Test: EditMode 112/112, PlayMode 48/48 |
| T9 Behavior Tree + boss 1 | ✅ Đã duyệt | 25/11/2026 | Behavior Tree tự viết (8 nút + Blackboard, đồng hồ riêng nên test EditMode được), cửa sổ BT Debugger (menu Mushroom Hollow → AI); Vua Slime Mốc (900 máu, cây hành vi chạy mỗi khung hình): phase 1 nhảy đập + sóng chấn (lướt né được) + 8 giọt nhớt; 30% → bất tử 0,5 s → tách 3 slime dùng chung máu, bất tử (hiện "Miễn"), cứ 8 s nhập lại giữa phòng 3 s mới đánh được; đổi mục tiêu mỗi 8 s; thanh máu boss (vạch 30%); trận boss thay đợt quái ở phòng Boss (`IRoomEncounter`), scene thử `Sandbox_Boss`; Bọ Cánh Cứng (90 máu, giáp trước −80%, húc 8 m sau 1 s gồng, giá 5) thêm vào quái Tầng 1; model boss + bọ dựng bằng Blender. Test: EditMode 121/121, PlayMode 52/52 |
| T10 Tầng 1 trọn vẹn | ✅ Đã duyệt (playtest 1 do người dùng tổ chức sau) | 28/11/2026 | HUD thật (máu, năng lượng, 4 ô kỹ năng có hồi chiêu, Hạt Vàng, dòng nhắc tương tác, hướng dẫn phím H), minimap (phòng đã khám phá + kề + Boss luôn hiện); chọn lớp đầu run; cửa hàng 5 ô (quả máu 40, 2 Thường 60, 1 Hiếm 120, phước lành 150, làm mới 25 +25), suối (hồi 30% hoặc đổi phước lành), rương thêm 20–40 Hạt Vàng; run M2: hạ boss Tầng 1 + qua cổng = Hoàn thành, chết = Gục ngã (Bào Tử 100%/60%, chưa lưu), màn tổng kết + log CSV mỗi run (`run_log.csv` trong persistentDataPath); phím debug F1–F7 (chỉ Editor/Development); bảng debug ẩn mặc định; bản build Windows `DoAnTotNghiep_Source/Builds/Playtest1/MushroomHollow.exe` (110 MB). Playtest 1 do người dùng tổ chức. Test: EditMode 124/124, PlayMode 58/58 |
| **M2** | | | tag `v0.2-vslice` |
| T11 Nghỉ Tết (bảng màu chung) | ✅ Đã duyệt | 28/11/2026 | Làm sớm 28/11/2026: palette 49/256 ô, 4 quái tự dựng + 14 model KayKit Tầng 2–3 |
| T12 Tầng 2 Hang Pha Lê | ✅ Đã duyệt | 28/11/2026 | Dơi Đêm (bay sóng, bổ nhào, nhóm 3), Pháp Sư Pha Lê (khiên 40), Golem Đá Nhỏ (sóng chấn nón 60°/5 m); pha lê nổ + sàn trơn; boss Nhện Pha Lê 1.600 máu, BT 3 phase (60%/25%: cắn, phun tơ làm chậm, mọc pha lê, lao tới → leo trần thả 7 pha lê rơi → 4 tia sáng quét); 16 phòng mẫu F2 + FLR_Floor2 (máu ×1,6, sát thương ×1,3, ánh sáng hang); run: Tầng 1 → Tầng 2, hạ Nhện + qua cổng = thắng; 7 model tự dựng Blender (art/tools/mh_models_floor2.py), palette 51 ô; menu *Mushroom Hollow → Floor 2 → Build Floor 2*; scene thử Sandbox_Boss_Spider; phím F8 xuống tầng. Test: EditMode 136/136, PlayMode 66/66 |
| T13 Tầng 3 Lõi Cây Mẹ | ✅ Đã duyệt | 29/11/2026 | Cung Thủ Rễ (chui đất, trồi chỗ khác, bắn 3 mũi), Mẹ Đẻ Mốc (đứng yên, 6 s đẻ 2 Slime Mốc, tối đa 4); bẫy rễ đâm + vũng nhựa; boss Trái Tim Mốc 2.800 máu, BT 3 phase (rễ theo hàng → triệu hồi + xoắn ốc → vòng mốc co, đòn ×2); 16 phòng F3 (bố cục T2 + bộ đồ vật Lõi Cây qua `RoomKit`), FLR_Floor3 (×2,3 / ×1,6, ánh sáng đỏ cam); run trọn 3 tầng, hạ Trái Tim + qua cổng = thắng; 4 model tự dựng (art/tools/mh_models_floor3.py), palette 53 ô; menu *Floor 3 → Build Floor 3*; scene Sandbox_Boss_Heart; bản build **v0.3.0** `Builds/Playtest2/MushroomHollow.exe` (112 MB, chạy thử 15 s không lỗi). Menu dựng lại Tầng 1 giờ hỏi xác nhận (lệnh này xóa nội dung các builder sau). Test: EditMode 141/141, PlayMode 73/73 |
| T14 Làng + tiến trình vĩnh viễn | ✅ Đã duyệt | 29/11/2026 | Scene Village (Làng Giọt Sương): 6 nhà mũ nấm, 4 NPC tự dựng (Bà Già Rêu: 3 nhiệm vụ + Phúc Lành Của Rêu; Thợ Rèn: +5% sát thương ×5, +10 máu ×5, +1 lướt; Cô Bán Thuốc: quả máu mang theo + mở khóa 4 vật phẩm; Chú Ốc Sên: thống kê + bộ sưu tập quái 3 tầng), tượng Cây Mẹ chọn lớp, cổng hầm ngục, đèn + đom đóm; hội thoại cốt truyện mở theo boss đã hạ (khung hội thoại mới); Bào Tử giữ 100%/60% cộng vào kho, HUD hiện Bào Tử; 15 mẫu nhiệm vụ (20–60 Bào Tử); lưu JSON `meta.json`; vòng làng → hầm → làng qua GameManager (Hub ↔ Run); 10 model tự dựng (art/tools/mh_models_village.py); menu *Village → Build Village + Meta Progress*. Test: EditMode 150/150, PlayMode 77/77 |
| T15 Lưu game + Alpha (M3) | ✅ Đã duyệt | 29/11/2026 | SaveService 3 khe (.tmp/.bak, migration v1→v2, nhập meta.json T14) + MainMenu chọn khe; đủ 30 vật phẩm (18 Thường/9 Hiếm/3 Huyền thoại; 12 có sẵn, 18 mở khóa) với 11 chỉ số mới (sát thương chí mạng, hút máu, vàng khi hạ quái, làm chậm, khiên đầu phòng, năng lượng, giảm sát thương khi máu thấp, rơi quả máu, hồi máu, nổ khi hạ quái, sét khi lướt); quái tinh anh ×1,4 to, ×3 máu, quầng sáng + 4 thuộc tính (Nổ Tung, Nhanh Nhẹn, Khiên Phản, Hút Máu); menu *Alpha → Build T15*; bản build **Alpha v0.3.1** `Builds/Alpha/MushroomHollow.exe` (MainMenu → Làng → 3 tầng, 112,6 MB, chạy thử không lỗi). Test: EditMode 157/157, PlayMode 83/83 |
| **M3** | | | tag `v0.3-alpha` |
| T16 Kết nối + sảnh | ✅ Đã duyệt | 29/11/2026 | Photon Fusion 2.1.2 (App ID đọc từ `docs/local/photon.txt`, region cố định `asia`, file PhotonAppSettings đã gitignore, tự gán lại trước khi build); `NetSession` (NetBootstrap: `GameMode.Single` / `GameMode.Shared`, tối đa 4 người); Đá Liên Lạc giữa làng (model tự dựng) với Tạo phòng (mã 6 ký tự = SessionName, bỏ 0/O/1/I/L) / Vào phòng (ô nhập mã) / Rời phòng; bảng sảnh góc phải (mã phòng, người chơi, lớp, ★ chủ phòng, R = Sẵn sàng); chủ phòng mở cổng khi mọi người sẵn sàng → RPC gửi seed chung, mọi máy cùng vào Tầng 1 cùng bản đồ (đồng bộ nhân vật/quái ở T17); tham số dev `-mhJoin <mã> -mhClass -mhReady` để thử nhiều cửa sổ; menu *Network → Build T16*. Kiểm chứng 2 tiến trình qua Photon Cloud: Editor tạo phòng, bản build dev vào bằng mã, thấy lớp + Sẵn sàng, mở cổng → máy kia ghép Tầng 1 đúng run seed. Test: EditMode 170/170, PlayMode 88/88 (+2 test Cloud chạy tay) |
| T17 Đồng bộ gameplay | ✅ Đã duyệt | 29/11/2026 | **NetPlayer** (avatar mạng: vị trí, hướng, máu, cue hoạt ảnh đánh/lướt/kỹ năng/khiên) + bản sao có Health/Hurtbox để quái nhắm; **NetRoomState** (ảnh chụp phòng, Master Client object): 48 ô quái (loại, thế hệ, vị trí, hướng, máu, tinh anh, đòn, người hạ gục), trạng thái đợt 32 phòng, boss Vua Slime (phase, nhập/tách, 3 slime) + cue kỹ năng (nhảy đập, bắn nhớt); quái/phòng/boss ở máy khách là **con rối** (không AI, diễn lại đòn, sát thương bị chặn); **NetCombat** (NetGate) định tuyến: máy khách đánh quái → dự đoán + RPC tới Master, quái trúng bản sao → RPC tới chủ nhân vật, hiệu ứng trạng thái cũng chuyển; Master đổi → máy mới tiếp quản AI (chưa thử thật, T19); chơi đơn tự chạy `GameMode.Single`; menu *Network → Build T17*; tham số dev `-mhHost`. Kiểm chứng qua Photon Cloud (bản build làm chủ, Editor làm khách): cùng seed, thấy nhau, quái của Master đánh trúng máy khách, máy khách hạ quái qua RPC, phòng dọn xong ở cả hai; boss tách 3 ở phase 2, nhập lại, chết theo Master, phòng boss dọn. Test: EditMode 170/170, PlayMode 96/96 (+4 test Cloud chạy tay, đều qua) |
| T18 Luật chơi co-op | ✅ Đã duyệt | 30/11/2026 | **Gục/cứu/hồn ma** (CoopLife: gục 15 s, giữ E 3 s cứu → 30% máu, hồn ma đi lại không đánh, hồi sinh khi đội dọn phòng; không còn ai đứng → cả đội thua); **luật cửa** (cửa sang phòng chưa ai vào bị chặn; cả đội đứng ở cửa 2 s hoặc một người 10 s → Master kéo cả đội qua; cổng xuống tầng cùng luật); **độ khó theo số người** (máu ×1,0/1,7/2,3/2,9, +1 quái mỗi đợt mỗi người, boss cũng nhân máu); **giao diện đội** (tên + trạng thái trên đầu, mũi tên chỉ hướng đồng đội khuất, danh sách đội, vòng màu dưới chân, ping chuột giữa/LB); **đạn người chơi khác** hiện ở mọi máy (chỉ để nhìn); phần thưởng / Hạt Vàng / cửa hàng vốn riêng từng máy; **đồng bộ 2 boss Tầng 2–3** (Nhện Pha Lê, Trái Tim Mốc: con rối + diễn lại chiêu theo cue có seed); sửa lỗi quái triệu hồi tách slime con khi Trái Tim Mốc chết; menu *Network → Build T18*. Kiểm chứng Photon Cloud: cứu đồng đội (đứng dậy 29/95), cả đội gục → thua, thấy mũi tên của đồng đội, luật cửa kéo cả đội sau 10,2 s, **chơi trọn 1 run 2 người** (3 tầng, 3 boss máu 1530/2720/4760, cùng thắng). Test: EditMode 179/179, PlayMode 102/102 (+8 test Cloud chạy tay, đều qua) |
| T19 Ổn định + Playtest 2 | ⏳ Chờ duyệt | | **Master thoát giữa trận**: Photon phát hiện sau ~10 s, máy còn lại thành Master, con rối thành quái thật, trận đánh tiếp và dọn xong phòng; **khách rớt mạng**: run kết thúc như gục ngã (giữ 60% Bào Tử), nhớ mã phòng; **vào lại** bằng Đá Liên Lạc → xuống thẳng tầng hiện tại cùng seed, các phòng nhóm đã qua không bị chặn, đứng cạnh đồng đội (cách 1,5 m); **4 người + trễ giả lập 150 ms** (bộ giả lập của Photon Realtime, RTT đo 183 ms): đồng bộ, dọn phòng 15 quái, boss ×2,9 máu; **băng thông** (đo ở máy khách, 4 người, 15 quái): nhận TB 6,4 KB/s (đỉnh 8,2), gửi TB 2,0 KB/s (đỉnh 3,1). Bản build **v0.4.0 (v0.4-coop)** Release `Builds/Coop` (119 MB, khởi động sạch) + `docs/Phiếu Playtest 2.md`; playtest do người dùng tự tổ chức. Test: EditMode 180/180, PlayMode 102/102 (+11 test Cloud chạy tay, đều qua) |
| **M4** | | | tag `v0.4-coop` |
| T20 Tối ưu | Chưa làm | | |
| T21 Âm thanh + hình ảnh | Chưa làm | | |
| T22 Menu + người mới | Chưa làm | | |
| T23 Cân bằng + Beta | Chưa làm | | |
| **M5** | | | tag `v0.5-beta` |
| T24–T26 Báo cáo + nộp | Chưa làm | | |
| **M6** | | | tag `v1.0` |
