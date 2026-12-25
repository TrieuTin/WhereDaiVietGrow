# Where Kingdoms Grow — Làng Cổ Việt Nam (Unity 6 URP)

Tựa game xây dựng làng mạc thư giãn kết hợp mô phỏng lối sống dân cư lấy cảm hứng từ **Where Kingdoms Grow**, được tái hiện trong bối cảnh **Làng cổ Việt Nam xưa** trên **Unity 6 (`6000.0.84f1`) URP**.

## Điểm nổi bật đã triển khai

1. **Thế giới tự nhiên & Lối mòn bước chân (Desire Paths)**
   - Thung lũng sinh ngẫu nhiên theo **Seed** (sông uốn lượn, ao cá, đất phù sa màu mỡ, rừng cây, bụi tre, mỏ đá & quặng sắt).
   - Đặt công trình tự do xoay góc (**Organic Placement**), nhấn `R` để xoay và giữ `Shift` nếu muốn căn lưới nhẹ.
   - Dân làng đi lại nhiều sẽ tự tạo thành **lối mòn đất trên cỏ**, giúp di chuyển nhanh hơn và ưu tiên đi trên lối mòn. Có thể dùng công cụ **Lát Đường Gạch (1 Đá)** để nâng cấp thành đường làng cổ.

2. **Lối sống 24 giờ của từng người dân**
   - Mỗi người dân có tên thuần Việt, gia đình, nhu cầu (**No bụng, Ấm áp, Nghỉ ngơi, Hạnh phúc**), bong bóng biểu cảm và **Nhật ký sinh hoạt**.
   - Nhịp sống ngày–đêm chân thực: sáng ra đồng/vào rừng/khuân vật liệu dựng công trình từng giai đoạn (`Bãi cọc -> Khung gỗ -> Hoàn thiện`), buổi tối quây quần bên **Bếp Lửa Khai Hoang / Sân Đình / Quán Trà** dưới ánh đèn lồng rồi về nhà ngủ.
   - Click vào bất kỳ dân làng nào và bấm **"Đi Theo Ngắm (Follow)"** để đồng hành cùng họ cả ngày.

3. **Kinh tế Làng cổ Việt Nam & 4 Mùa**
   - **13 tài nguyên:** Gỗ khúc, Ván gỗ, Củi sưởi, Tre nứa, Đá tảng, Quặng sắt, Thực phẩm tươi, Lúa thóc, Gạo trắng, Cơm & Bánh, Trà & Rượu gạo, Áo ấm, Nông cụ.
   - **21 công trình:** từ Bếp Lửa Khai Hoang, Nhà Tranh Vách Đất (nâng cấp lên Nhà Gỗ Mái Ngói), Giếng Nước Cây Đa, Ruộng Lúa Nước 4 mùa (có bản đồ độ phì nhiêu đất), Đình Làng, Quán Trà, Chợ Phiên đến Lũy Tre Làng và Chòi Canh.
   - **Tiến trình 4 cấp bậc:** `Trại Khai Hoang -> Xóm Nhỏ -> Làng Cổ -> Trấn Thị`, kèm sự kiện **Thương buôn Chợ phiên**, **Đêm hội Sân đình**, và **Đoàn dân di cư**.

4. **Phòng thủ nhẹ tùy chọn (Bật/Tắt Hòa Bình bất cứ lúc nào)**
   - Chế độ **Hòa Bình** tắt hoàn toàn mối đe dọa.
   - Chế độ **Phòng Thủ Nhẹ**: có cảnh báo sớm trước khi sói rừng/nhóm trộm nhỏ xuất hiện; **Chòi Canh** tự bắn tên, **Lũy Tre** làm chậm, nút **Triệu Tập Dân Binh** gọi dân cầm giáo ra giữ làng rồi tự quay về làm ruộng. Công trình không bao giờ bị phá hủy vĩnh viễn.

## Cách chơi ngay

- **Chơi bản Windows x64 đã đóng gói (không cần Unity):** Mở trực tiếp `Builds/Windows/WhereKingdomsGrow.exe` (tổng gói `94.78 MB`).
- **Mở và phát triển trong Unity 6:**
  1. Mở Unity Hub -> **Add project from disk** -> chọn thư mục `d:\WhereKingdomsGrow` (dùng Unity `6000.0.84f1`).
  2. Mở scene `Assets/Scenes/MainScene.unity` (nếu cần tạo lại scene mặc định, chọn menu `Where Kingdoms Grow -> Setup Main Scene & Default Assets`).
  3. Bấm **Play** để bắt đầu lập làng ngay! (Có thể build lại `.exe` bất cứ lúc nào qua menu `Where Kingdoms Grow -> Build Windows x64 Standalone (.exe)`).

## Phím điều khiển

- `W A S D` / Phím mũi tên / Giữ chuột giữa: Di chuyển camera
- Cuộn chuột: Phóng mượt từ toàn cảnh thung lũng xuống sát vai dân làng
- `Q / E` hoặc giữ chuột phải kéo: Xoay góc nhìn
- `R` (hoặc `Shift + Cuộn chuột`): Xoay góc công trình khi đang đặt
- Giữ `Left Shift`: Căn theo lưới khi đặt nhà
- `Space`: Tạm dừng / Tiếp tục | `1 / 2 / 3`: Tốc độ `1x / 2x / 4x`
- `ESC` hoặc chuột phải: Hủy công cụ đang chọn

## Cách thay thế Model 3D & Âm thanh riêng của bạn

- Mở `Assets/Resources/VisualRegistry.asset` trong Unity Inspector để kéo-thả Prefab 3D riêng vào bất kỳ công trình, cây cối hay nhân vật nào (ô trống sẽ dùng model Low-Poly Stylized dựng sẵn).
- Mở `Assets/Resources/AudioLibrary.asset` để gắn nhạc nền dân gian (đàn tranh/sáo trúc) hoặc âm thanh hiệu ứng riêng của bạn.

## Tài liệu Dành Cho Đội Ngũ & Multi-Agent (`/teamwork`)

- [Agent.md](Agent.md) — Luật vận hành, ranh giới sở hữu thư mục cho 4 Agent (`pm-coordinator`, `code-architect`, `ui-designer`, `qa-tester`) và lệnh kiểm chứng Unity 6.
- [ARCHITECTURE.md](ARCHITECTURE.md) — Kiến trúc kỹ thuật, ranh giới Assembly, sơ đồ dữ liệu và bản đồ toàn bộ mã nguồn.
- [Docs/TASK_BOARD.md](Docs/TASK_BOARD.md) — Bảng phân công & theo dõi tiến độ từ Phase 0 đến Phase 5.
- [Docs/BLENDER_ART_GUIDE.md](Docs/BLENDER_ART_GUIDE.md) — Quy chuẩn chế độ Greybox thử nghiệm & hướng dẫn quy trình vẽ Blender.
- [Docs/BLENDER_ASSET_SPEC.md](Docs/BLENDER_ASSET_SPEC.md) — **Bản đặc tả đóng băng chính thức (Phase 3 Lock)** cho toàn bộ 25 công trình, 5 nhân vật, 5 tài nguyên & Empty Sockets khi vẽ Blender ở Phase 4.
- [Docs/QA_PLAYBOOK.md](Docs/QA_PLAYBOOK.md) — Sổ tay kiểm thử tự động, tiêu chí nghiệm thu và mẫu báo cáo lỗi cho Agent QA.
- [Docs/QA_SIGN_OFF.md](Docs/QA_SIGN_OFF.md) — Biên bản nghiệm thu chính thức 25/25 tiêu chí Phase 3 Gameplay Lock (`33/33` tests PASS).
- [Docs/RELEASE_NOTES.md](Docs/RELEASE_NOTES.md) — Ghi chú phát hành bản `v1.0.0` (42/42 tests PASS & kết quả kiểm thử `WhereKingdomsGrow.exe`).

