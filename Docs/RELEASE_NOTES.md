# Release Notes — Where Kingdoms Grow: Làng Cổ Việt Nam `v1.0.0`

**Ngày phát hành:** 2026-12-26
**Nền tảng:** Windows x64 Standalone (`Builds/Windows/WhereKingdomsGrow.exe`) • Unity 6 (`6000.0.84f1`) URP
**Trạng thái kiểm định:** **42/42 Automated Tests PASS** (`38` EditMode + `4` PlayMode) • **0 Errors / 0 Warnings / 0 Open Bugs**

---

## 1. Cách Chạy Game Ngay Lập Tức

- **Chơi bản độc lập Windows x64 (không cần mở Unity):** Chạy trực tiếp file `Builds/Windows/WhereKingdomsGrow.exe` (tổng dung lượng gói `94.78 MB`).
- **Mở mã nguồn trong Unity 6 (`6000.0.84f1`):** Mở thư mục `d:\WhereKingdomsGrow` trong Unity Hub -> mở `Assets/Scenes/MainScene.unity` -> bấm **Play**.
- **Chuyển đổi chế độ hiển thị ngay trong lúc chơi:** Nhấn nút **`Hình: Greybox / LowPoly / Blender`** trên thanh TopBar (hoặc trong mục `Cài Đặt`) để chuyển nóng giữa:
  - `PrimitiveGreybox` — hình khối thử nghiệm siêu nhẹ (mặc định khi test gameplay).
  - `ProceduralLowPoly` — mô hình 3D Low-Poly Làng cổ Việt Nam dựng sẵn bằng code.
  - `BlenderCustomAssets` — tự động dùng các mô hình 3D `.fbx`/`.glb` bạn vẽ từ Blender.

---

## 2. Tính Năng Nổi Bật Bản `v1.0.0`

### Thế Giới Tự Nhiên & Lối Sống Dân Làng 24 Giờ
- **Thung lũng sinh ngẫu nhiên theo Seed** (`256m × 256m`): sông uốn lượn, ao cá, đất phù sa màu mỡ, rừng gỗ, bụi tre, bãi quả rừng, mỏ đá & quặng sắt.
- **Lối mòn bước chân tự nhiên (Desire Paths):** Dân làng đi lại nhiều sẽ in thành đường mòn trên cỏ giúp tăng tốc độ đi bộ và thuật toán A* time-sliced (hỗ trợ mượt 200+ dân chỉ **`0.245–0.351 ms/tick`**) tự ưu tiên đi theo lối mòn, **Đường Gạch Làng** và **Cầu Gỗ Qua Sông**.
- **Nhịp sống 24 giờ & Thế hệ gia đình:** Mỗi dân làng có tên thuần Việt, gia đình, nhu cầu (`No bụng`, `Ấm áp`, `Nghỉ ngơi`, `Hạnh phúc`), kết đôi & sinh con, lớn lên tuổi 14 làm việc, nghỉ hưu tuổi 60 ngồi kể chuyện bên sân đình/quán trà, tối tụ tập quanh lửa trại/quán trà dưới ánh đèn lồng rồi về nhà ngủ. Hỗ trợ **Follow Camera** đi theo ngắm từng người dân.

### Kinh Tế Làng Cổ Việt Nam & 4 Mùa Sống Động
- **13 Tài nguyên & 25 Công trình** mở khóa qua 4 cấp bậc (`Trại Khai Hoang -> Xóm Nhỏ -> Làng Cổ -> Trấn Thị`): từ Bếp Lửa Khai Hoang, Nhà Tranh Vách Đất (nâng cấp lên Nhà Gỗ Mái Ngói), Giếng Nước Cây Đa, Ruộng Lúa Nước 4 mùa có bản đồ độ phì nhiêu, Cầu Gỗ, Cổng Làng, Đình Làng, Quán Trà, Chuồng Trâu Cày (+35% sản lượng lúa & kéo vật liệu ×3), Bến Thương Thuyền giao dịch chủ động đến Lũy Tre Làng & Chòi Canh.
- **Thời tiết & Lễ hội:** 4 mùa (Xuân/Hạ/Thu/Đông), mưa tạo bùn lầy chậm 15% ngoài đường gạch (Đường Gạch & Cầu Gỗ miễn nhiễm), tuyết sương mùa Đông cần củi & áo ấm, Đêm hội Sân đình thả 14 đèn hoa đăng trôi sông rực sáng.
- **Phòng thủ nhẹ tùy chọn:** Công tắc **Hòa Bình** tắt hoàn toàn mối đe dọa bất cứ lúc nào; khi bật Phòng Thủ Nhẹ có cảnh báo sớm, Chòi Canh tự bắn tên, Lũy Tre & Cổng Làng làm chậm, nút **Triệu Tập Dân Binh** và bảo đảm công trình không bao giờ bị phá hủy vĩnh viễn (`Integrity >= 70%`).

### Giao Diện Giấy Dó, Âm Thanh 4 Mùa & Hạ Tầng Blender 3D
- **15 UI Widgets Tiếng Việt độc lập:** Thanh tài nguyên & thời gian, thanh xây dựng 25 công trình kèm icon & Tooltip chi tiết, Checklist 5 bước khai hoang, Sổ Cư Dân có bộ lọc, Bản đồ nhỏ Minimap tương tác, Bảng Chợ Phiên, Biểu đồ Kinh tế Thu/Chi 4 mùa, Quản lý **5 Save Slots + Auto-Save đầu mùa** (`SaveVersion = 2`, tương thích ngược v1) và Cài Đặt lưu `PlayerPrefs`.
- **Nhạc nền dân gian ngũ cung 4 mùa & Lễ hội:** Tổng hợp sẵn 5 bản nhạc ngũ cung Việt Nam (Xuân/Hạ/Thu/Đông + Đêm hội) chuyển mượt theo mùa, dễ dàng thay bằng file nhạc dân gian riêng trong `Assets/Resources/AudioLibrary.asset`.
- **Hạ tầng 1-click thay mô hình 3D Blender:** Thả file `.fbx`/`.glb` vào `Assets/Art/Blender/*` theo [Docs/BLENDER_ASSET_SPEC.md](BLENDER_ASSET_SPEC.md) -> chọn menu **`Where Kingdoms Grow -> Bind Blender Assets`** và **`Bake Building Thumbnails (25 Icons)`**; hỗ trợ đầy đủ `VillagerAnimatorBridge` & URP Bloom/Khói bếp VFX.

---

## 3. Tóm Tắt Kiểm Chứng Phát Hành (`v1.0.0`)

| Cổng kiểm chứng | Kết quả | Chi tiết |
| :--- | :---: | :--- |
| Biên dịch Unity 6 (`6000.0.84f1`) + `BatchSetupProject` | **PASS** | 0 `error CS`, 0 `warning CS`, 0 `Shader error`, 5/5 Shader URP chống strip |
| EditMode Tests (`WhereKingdomsGrow.Tests`) | **38 / 38 PASS** | Gồm 25 tiêu chí Phase 3, Stress Test 200 dân 3 năm (`0.245–0.351 ms/tick`), Blender Audit & Nhạc 4 mùa |
| PlayMode Tests (`WhereKingdomsGrow.PlayModeTests`) | **4 / 4 PASS** | Tải thực tế `MainScene.unity`, 15 Widgets, 3 RenderModes, 5 Save Slots, Post-Processing & VFX |
| Windows x64 Build (`ReleaseBuilder.BatchBuildWindows64`) | **PASS** | `Builds/Windows/WhereKingdomsGrow.exe` (`94.78 MB`, `0` build error) |
| Chạy thử trực tiếp `WhereKingdomsGrow.exe` | **PASS** | Khởi chạy mượt, nạp `MainScene`, **0 Exception / 0 lỗi Shader / 0 Crash** |
