# Hướng Dẫn Greybox Thử Nghiệm & Quy Chuẩn Mô Hình 3D Blender

Tài liệu này giúp **`code-architect`** dựng hình khối cơ bản (Greybox) thống nhất trong Phase 0–3, đồng thời là **bản đặc tả chính xác từng mét** để bạn vẽ mô hình 3D bằng **Blender** ở Phase 4 và thay thế vào Unity 6 URP chỉ trong 1 click mà không lệch kích thước hay sai hướng.

---

## Phần 1 — Quy Chuẩn Chế Độ Hình Thể Cơ Bản (`PrimitiveGreybox`) Cho Phase 0–3

Mục tiêu của `PrimitiveGreybox` là **tốc độ triển khai nhanh nhất, FPS tối đa, nhìn phát biết ngay công trình/nhân vật đang ở trạng thái gì** trong khi kiểm thử gameplay:

### 1.1. Bảng mã màu & hình khối cơ bản
| Nhóm đối tượng | Hình khối Unity cơ bản | Quy ước màu sắc | Chi tiết trực quan hóa |
| :--- | :--- | :--- | :--- |
| **Nhà ở (Tranh / Ngói / Bếp Lửa)** | `Cube` + chóp/tầng phân cấp | Vàng cát (Tranh), Đỏ gạch (Ngói), Cam sáng (Bếp Lửa) | Nhãn 3D nổi ghi tên ngắn + `ResidentCount/Cap` |
| **Công trình Cộng đồng (Đình, Giếng, Quán Trà, Chợ)** | `Cube` / `Cylinder` lớn hơn + viền vàng | Vàng đồng / Đỏ son | Điểm đèn PointLight bật khi trời tối |
| **Lương thực & Nông nghiệp** | `Cube` thấp (`RicePaddy` là tấm phẳng) | Xanh lá non -> Vàng chín (theo `CropGrowth`) | Hiển thị rõ tiến độ lớn của lúa theo 4 mùa |
| **Khai thác & Thủ công** | `Cube` + 1 khối phụ đại diện xưởng | Nâu gỗ / Xám đá / Xanh lam nhạt | Dễ phân biệt kho, mỏ đá, xưởng mộc, lò rèn |
| **Phòng thủ (Lũy Tre, Chòi Canh)** | Hàng trụ mỏng / Trụ cao | Xanh tre đậm / Cam bảo vệ | Chòi canh cao gấp đôi nhà để nhìn rõ tầm bắn |
| **3 Giai đoạn xây dựng** | Scale Y tự động: `0.22` (Stage 0) -> `0.58` (Stage 1) -> `1.0` (Stage 2) | Bán trong suốt / xám nhạt khi chưa xây xong | Hiện `%` tiến độ trên nhãn nổi |
| **Dân làng** | `Capsule` + khối nhỏ chỉ hướng mặt (`+Z`) | Nâu / Chàm (theo giới tính) | Hộp màu trên vai khi `IsCarrying`; thanh dài khi `IsMilitiaActive` |
| **Sói rừng / Trộm nhỏ** | `Cube` ngang (Sói) / `Capsule` đỏ sẫm (Trộm) | Xám đen / Đỏ thẫm | Dễ phát hiện ngay khi vào tầm Chòi Canh |

---

## Phần 2 — Quy Chuẩn Xuất Mô Hình Từ Blender Sang Unity 6 URP (Phase 4)

### 2.1. Thiết lập bắt buộc trong Blender trước khi Export
1. **Đơn vị đo:** `Scene Properties -> Units -> Metric`, `Unit Scale = 1.0` (`1m` trong Blender = `1 unit` trong Unity).
2. **Tâm Pivot (`Origin`):** Luôn đặt tại **tâm đáy tiếp đất `(0, 0, 0)`** (`Z = 0` trong Blender) để đặt lên địa hình đã san phẳng không bị lơ lửng hoặc lún xuống đất.
3. **Hướng mặt trước (`Front`):** Cửa chính công trình / mặt nhân vật nhìn về hướng **`-Y` trong Blender** (khi xuất FBX chuẩn Unity sẽ tự khớp trục **`+Z` Forward** của Unity, trùng khớp hoàn toàn với `BuildingInstance.GetEntryPoint()`!).
4. **Apply Transforms:** Bắt buộc nhấn `Ctrl + A -> All Transforms` trước khi xuất (Scale phải là `(1, 1, 1)`).
5. **Cài đặt Export `.fbx` khuyến nghị cho Unity 6:**
   - `Selected Objects`: Bật
   - `Apply Scalings`: `FBX Units Scale`
   - `Forward`: `-Z Forward`, `Up`: `Y Up`
   - `Apply Transform`: Bật (với mesh tĩnh; tắt nếu có armature nhân vật và kiểm tra test)
   - `Bake Animation`: Bật cho nhân vật có xương (Idle, Walk, Work, Carry, Sleep, Defend).
6. **Tối ưu Material & Hiệu năng URP:**
   - Khuyến nghị dùng **1–2 Texture Color Palette chung** (ví dụ `T_LangCo_Palette.png` kích thước `256×256` hoặc `512×512`) áp cùng 1 Material `URP/Lit` (Smoothness `0.15`, Metallic `0.0`) cho hầu hết công trình & cây cối -> Unity URP **SRP Batcher** gom thành rất ít draw call, đảm bảo ≥ 60 FPS với 200+ dân làng!

### 2.2. Cấu trúc thư mục & Quy ước đặt tên (cho `BlenderAssetBinder.cs`)
Đặt file `.fbx` vào đúng thư mục để công cụ tự động nạp vào `VisualRegistry.asset`:

```text
Assets/Art/Blender/
├── Buildings/
│   ├── BLD_<BuildingType>_Stage0.fbx   (Tùy chọn: bãi cọc khởi công)
│   ├── BLD_<BuildingType>_Stage1.fbx   (Tùy chọn: khung gỗ đang dựng)
│   └── BLD_<BuildingType>_Stage2.fbx   (Bắt buộc: công trình hoàn thiện)
├── Characters/
│   ├── CHR_Villager_Male.fbx
│   ├── CHR_Villager_Female.fbx
│   ├── CHR_Buffalo.fbx                 (Phase 2)
│   ├── CHR_Wolf.fbx
│   └── CHR_Bandit.fbx
├── Environment/
│   ├── ENV_TimberTree.fbx
│   ├── ENV_BambooGrove.fbx
│   ├── ENV_BerryBush.fbx
│   ├── ENV_StoneBoulder.fbx
│   └── ENV_IronVein.fbx
└── Textures/
    └── T_LangCo_Palette.png
```

### 2.3. Empty Sockets trong file Blender (Tùy chọn nhưng rất khuyến khích)
Đặt các `Empty` trong file Blender làm con của root object để Unity tự gắn hiệu ứng mà không cần căn chỉnh tay:
- `Socket_Lantern` — Vị trí treo đèn lồng sáng vàng khi trời tối (`17:30–06:15`).
- `Socket_Smoke` — Đầu ống khói / bếp lửa để phát hiệu ứng khói bay nhẹ.
- `Socket_Carry` *(trên nhân vật)* — Tay/vai gắn bó gỗ, bó tre, bao gạo khi dân làng khuân vác.
- `Socket_Weapon` *(trên nhân vật)* — Tay cầm giáo tre khi triệu tập Dân binh.

---

## Phần 3 — Bảng Kích Thước Chuẩn Từng Công Trình & Thực Thể (Khớp 1-1 Với `BuildingCatalog.cs`)

> **Lưu ý:** Chiều rộng/sâu mô hình phải nằm gọn trong đường kính `2 × FootprintRadius` để các công trình đặt cạnh nhau không bị xuyên tường.

| Enum (`BuildingType`) | Tên Tiếng Việt | `FootprintRadius` | Khung tối đa (Rộng × Sâu) | Chiều cao gợi ý | Poly Budget (Tris) | Socket gợi ý |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- |
| `Campfire` | Bếp Lửa Khai Hoang | `2.6 m` | `4.6 × 4.6 m` | `1.5 m` | 300 – 600 | `Socket_Smoke`, `Socket_Lantern` |
| `ThatchHut` | Nhà Tranh Vách Đất | `3.2 m` | `5.6 × 5.0 m` | `3.8 m` | 600 – 1,200 | `Socket_Lantern` |
| `TileHouse` | Nhà Gỗ Mái Ngói | `3.5 m` | `6.4 × 5.4 m` | `4.5 m` | 1,000 – 1,800 | `Socket_Lantern`, `Socket_Smoke` |
| `VillageWell` | Giếng Nước Cây Đa | `2.6 m` | `4.8 × 4.8 m` | `5.2 m` | 800 – 1,600 | — |
| `CommunalHouse` | Đình Làng | `5.4 m` | `10.2 × 8.2 m` | `6.8 m` | 2,000 – 3,500 | `Socket_Lantern` (×2) |
| `TeaHouse` | Quán Trà & Tửu Quán | `3.8 m` | `6.8 × 5.8 m` | `4.5 m` | 1,000 – 1,800 | `Socket_Lantern` |
| `VillageMarket` | Chợ Phiên | `4.6 m` | `8.2 × 7.2 m` | `3.6 m` | 1,400 – 2,400 | `Socket_Lantern` |
| `ForagerHut` | Lều Hái Lượm & Săn Bắn | `3.0 m` | `5.2 × 4.6 m` | `3.5 m` | 600 – 1,200 | — |
| `FishingDock` | Bến Đánh Cá *(sát bờ nước)* | `3.2 m` | `4.5 × 6.0 m` | `3.2 m` | 800 – 1,400 | `Socket_Lantern` |
| `RicePaddy` | Ruộng Lúa Nước | `5.0 m` | `8.0 × 8.0 m` | `0.5 m` (bờ ruộng) | 300 – 800 | *(Bờ ruộng riêng, thân lúa sinh riêng)* |
| `RiceMill` | Nhà Xay Xát Gạo | `3.4 m` | `6.0 × 5.0 m` | `4.0 m` | 900 – 1,600 | — |
| `VillageKitchen` | Bếp Làng & Lò Bánh | `3.4 m` | `6.0 × 5.0 m` | `4.4 m` | 900 – 1,600 | `Socket_Smoke`, `Socket_Lantern` |
| `WoodcutterCamp` | Trại Đốn Gỗ & Tre | `3.2 m` | `5.8 × 4.8 m` | `3.6 m` | 700 – 1,300 | — |
| `FirewoodYard` | Sân Bổ Củi | `3.0 m` | `5.4 × 4.6 m` | `3.2 m` | 600 – 1,100 | — |
| `Storehouse` | Kho Làng | `4.0 m` | `7.2 × 5.6 m` | `4.6 m` | 1,000 – 1,800 | — |
| `Sawmill` | Xưởng Mộc | `3.6 m` | `6.4 × 5.2 m` | `3.8 m` | 900 – 1,600 | — |
| `StoneQuarry` | Mỏ Đá & Quặng | `3.8 m` | `6.8 × 5.6 m` | `3.8 m` | 900 – 1,600 | — |
| `Blacksmith` | Lò Rèn Làng | `3.6 m` | `6.4 × 5.2 m` | `4.5 m` | 1,000 – 1,800 | `Socket_Smoke`, `Socket_Lantern` |
| `TailorWorkshop` | Xưởng Dệt May | `3.4 m` | `6.0 × 5.0 m` | `4.0 m` | 900 – 1,600 | — |
| `BambooPalisade` | Lũy Tre Làng | `2.0 m` | `3.8 × 1.2 m` | `2.6 m` | 400 – 800 | — |
| `Watchtower` | Chòi Canh Làng | `2.6 m` | `4.4 × 4.4 m` | `6.6 m` | 1,000 – 1,800 | `Socket_Lantern` |
| `WoodenBridge` | Cầu Gỗ Qua Sông *(bắc qua nước)* | `3.2 m` | `3.6 × 9.0 m` | `1.8 m` | 600 – 1,200 | `Socket_Lantern` |
| `VillageGate` | Cổng Làng Cổ *(dân đi xuyên qua)* | `2.6 m` | `4.8 × 2.8 m` | `4.6 m` | 900 – 1,600 | `Socket_Lantern` |
| `BuffaloBarn` | Chuồng Trâu Cày | `4.0 m` | `7.2 × 5.8 m` | `3.8 m` | 900 – 1,600 | — |
| `RiverTradeDock` | Bến Thương Thuyền *(sát bờ nước)* | `3.6 m` | `5.8 × 6.4 m` | `3.8 m` | 1,000 – 1,800 | `Socket_Lantern` |

### Nhân vật & Tự nhiên
| Đối tượng | Chiều cao chuẩn | Poly Budget (Tris) | Ghi chú |
| :--- | :---: | :---: | :--- |
| `CHR_Villager_Male` / `Female` | `1.75 m` (kèm Nón lá ~`1.9 m`) | 600 – 1,200 | Dùng Rig Humanoid hoặc Generic nhẹ (Idle, Walk, Work, Carry, Sleep) |
| `CHR_Buffalo` *(Phase 2)* | `1.55 m` (dài `2.4 m`) | 800 – 1,400 | Idle, Walk, Plow |
| `CHR_Wolf` / `CHR_Bandit` | `0.9 m` / `1.75 m` | 500 – 1,000 | Walk, Run, Attack |
| `ENV_TimberTree` / `ENV_BambooGrove` | `4.5 – 6.0 m` | 300 – 700 | Giữ gốc ở `(0,0,0)` để bám địa hình đồi |
| `ENV_BerryBush` / `StoneBoulder` / `IronVein` | `1.0 – 1.6 m` | 150 – 400 | — |
