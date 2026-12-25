# Bản Quy Chuẩn Mô Hình 3D Blender Chính Thức (FROZEN — Phase 3 Gameplay Lock)

> **Trạng thái:** **FROZEN / CHÍNH THỨC CHO PHASE 4** (Đã nghiệm thu 25/25 tiêu chí & 33/33 test tại [QA_SIGN_OFF.md](QA_SIGN_OFF.md))
> **Engine đích:** Unity 6 (`6000.0.84f1`) URP — nạp tự động vào `Assets/Resources/VisualRegistry.asset` (`VisualRenderMode.BlenderCustomAssets`)
> **Quy tắc vàng:** Mọi bán kính `FootprintRadius`, điểm cửa vào `EntryPoint` và tên Empty Socket trong bảng này **đã được đóng băng và nối sẵn trong `VietnameseModelFactory.cs`** — vẽ đúng kích thước này là thả vào Unity khớp 100% ngay lập tức!

---

## 1. Thiết Lập Toàn Cục Trong Blender (Bắt Buộc)

| Thông số | Giá trị chuẩn | Ghi chú |
| :--- | :--- | :--- |
| **Hệ đơn vị** | Metric, `Unit Scale = 1.0` | `1.0 m` Blender = `1.0 unit` Unity |
| **Tâm gốc (`Origin / Pivot`)** | Đáy chính giữa `(0, 0, 0)` | Mặt nền công trình/chân nhân vật chạm đúng `Z = 0` trong Blender (`Y = 0` Unity) |
| **Hướng mặt trước (`Front`)** | Nhìn về **`-Y` trong Blender** | Khi xuất FBX sang Unity thành **`+Z` Forward**, khớp hoàn toàn với `BuildingInstance.GetEntryPoint()` |
| **Apply Transform** | `Ctrl + A -> All Transforms` | Scale bắt buộc `(1, 1, 1)`, Rotation `(0, 0, 0)` trước khi Export |
| **Định dạng Export** | `.fbx` (`FBX Units Scale`, `-Z Forward`, `Y Up`) | Bật `Selected Objects`; với nhân vật có xương bật `Bake Animation` |
| **Vật liệu & Texture URP** | **1–2 Texture Palette chung** (`T_LangCo_Palette.png`, `512×512`) + `URP/Lit` | Smoothness `0.12–0.20`, Metallic `0.0` (trừ sắt/đao `0.5`), tối ưu SRP Batcher giữ ≥ 60 FPS với 200+ dân |

---

## 2. Hợp Đồng Empty Sockets (Đã Tự Động Nhận Diện Trong Code Unity)

Tạo các đối tượng `Empty (Plain Axes)` làm **con trực tiếp hoặc cháu** trong file `.fbx` Blender với đúng tên sau — `VietnameseModelFactory.cs` sẽ tự động gắn ánh sáng, vật phẩm vác, giáo dân binh và lúa đổi màu mà **không cần chỉnh tay trong Inspector**:

| Tên Empty Socket | Gắn lên đối tượng nào | Chức năng tự động trong Unity 6 |
| :--- | :--- | :--- |
| `Socket_Lantern` | Công trình có đèn lồng / lửa trại | Tự gắn `PointLight` vàng ấm bật khi trời tối (`17:30–06:15`) hoặc lửa trại cháy bập bùng |
| `Socket_Smoke` | Bếp Lửa, Nhà Ngói, Bếp Làng, Lò Rèn | Điểm phát khói bếp / tia lửa VFX (Phase 4) |
| `RiceStalks` *(hoặc `CropLayer`)* | `BLD_RicePaddy_Stage2.fbx` | Mesh thân lúa riêng nằm trong bờ ruộng — tự scale trục Y (`0.18 -> 1.15`) & đổi màu xanh -> vàng chín |
| `Socket_Carry` | `CHR_Villager_Male.fbx` / `Female.fbx` | Gắn bó gỗ, tre, đá, lúa khi dân làng khuân vác (`IsCarrying == true`) |
| `Socket_Weapon` | `CHR_Villager_Male.fbx` / `Female.fbx` | Gắn giáo tre khi triệu tập Dân binh (`IsMilitiaActive == true`) |
| `Socket_Cargo` *(hoặc `CarriedCargo`)* | `CHR_Buffalo.fbx` | Gắn kiện vật liệu lớn khi trâu kéo hàng nặng (`9` đơn vị/chuyến) |

---

## 3. Bảng Đặc Tả Đóng Băng Toàn Bộ 25 Công Trình (`Assets/Art/Blender/Buildings/`)

> **Quy tắc đặt tên file:**
> - Hoàn thiện (bắt buộc để thay): `BLD_<BuildingType>_Stage2.fbx`
> - Khung gỗ đang xây (tùy chọn): `BLD_<BuildingType>_Stage1.fbx`
> - Bãi cọc móng (tùy chọn): `BLD_<BuildingType>_Stage0.fbx`
> - **Giới hạn kích thước:** Toàn bộ phần hình học XZ phải nằm gọn trong khung **`<= 2 × FootprintRadius`** (tức từ `-R` đến `+R` quanh gốc `(0,0,0)`). Riêng `WoodenBridge` dài dọc trục `+Z/-Z` (`9.0 m`) để nối 2 bờ sông; `FishingDock` và `RiverTradeDock` được phép có cọc đóng xuống lòng sông tới `Y = -1.2 m`.

| ID | Enum (`BuildingType`) | Tên Tiếng Việt | Cấp mở | `FootprintRadius` (m) | Khung XZ tối đa (Rộng × Sâu) | Cửa vào `+Z` (`R+1.1m`) | Chiều cao gợi ý | Poly Budget (Tris) | Sockets cần có |
| :-: | :--- | :--- | :--- | :-: | :-: | :-: | :-: | :-: | :--- |
| 0 | `Campfire` | Bếp Lửa Khai Hoang | Trại Khai Hoang | `2.6` | `4.8 × 4.8 m` | `+3.7 m` | `1.4 m` | 300–600 | `Socket_Lantern`, `Socket_Smoke` |
| 1 | `ThatchHut` | Nhà Tranh Vách Đất | Trại Khai Hoang | `3.2` | `5.8 × 5.2 m` | `+4.3 m` | `3.8 m` | 600–1,200 | `Socket_Lantern` |
| 2 | `TileHouse` | Nhà Gỗ Mái Ngói | Làng Cổ | `3.5` | `6.6 × 5.6 m` | `+4.6 m` | `4.5 m` | 1,000–1,800 | `Socket_Lantern`, `Socket_Smoke` |
| 3 | `WoodcutterCamp` | Trại Đốn Gỗ & Tre | Trại Khai Hoang | `3.2` | `5.8 × 5.0 m` | `+4.3 m` | `3.6 m` | 700–1,300 | — |
| 4 | `ForagerHut` | Lều Hái Lượm & Săn Bắn | Trại Khai Hoang | `3.0` | `5.6 × 4.8 m` | `+4.1 m` | `3.5 m` | 600–1,200 | — |
| 5 | `FishingDock` | Bến Đánh Cá *(sát bờ nước)* | Trại Khai Hoang | `3.2` | `5.8 × 6.0 m` | `+4.3 m` | `3.2 m` | 800–1,400 | `Socket_Lantern` *(cọc xuống `-1.2m`)* |
| 6 | `Storehouse` | Kho Làng | Trại Khai Hoang | `4.0` | `7.2 × 5.6 m` | `+5.1 m` | `4.6 m` | 1,000–1,800 | — |
| 7 | `FirewoodYard` | Sân Bổ Củi | Trại Khai Hoang | `3.0` | `5.6 × 4.8 m` | `+4.1 m` | `3.2 m` | 600–1,100 | — |
| 8 | `VillageWell` | Giếng Nước Cây Đa | Trại Khai Hoang | `2.6` | `4.8 × 4.8 m` | `+3.7 m` | `5.2 m` | 800–1,600 | — |
| 9 | `RicePaddy` | Ruộng Lúa Nước | Xóm Nhỏ | `5.0` | `8.0 × 8.0 m` | `+6.1 m` | `0.5 m` (bờ) | 400–900 | `RiceStalks` (mesh con đổi màu) |
| 10 | `Sawmill` | Xưởng Mộc | Xóm Nhỏ | `3.6` | `6.4 × 5.2 m` | `+4.7 m` | `3.8 m` | 900–1,600 | — |
| 11 | `StoneQuarry` | Mỏ Đá & Quặng | Xóm Nhỏ | `3.8` | `6.8 × 5.6 m` | `+4.9 m` | `3.8 m` | 900–1,600 | — |
| 12 | `RiceMill` | Nhà Xay Xát Gạo | Xóm Nhỏ | `3.4` | `6.2 × 5.0 m` | `+4.5 m` | `4.0 m` | 900–1,600 | — |
| 13 | `BambooPalisade` | Lũy Tre Làng | Xóm Nhỏ | `2.0` | `3.8 × 1.2 m` | `+3.1 m` | `2.6 m` | 400–800 | — |
| 14 | `CommunalHouse` | Đình Làng | Làng Cổ | `5.4` | `10.4 × 8.2 m` | `+6.5 m` | `6.8 m` | 2,000–3,500 | `Socket_Lantern` |
| 15 | `VillageKitchen` | Bếp Làng & Lò Bánh | Làng Cổ | `3.4` | `6.2 × 5.0 m` | `+4.5 m` | `4.4 m` | 900–1,600 | `Socket_Smoke`, `Socket_Lantern` |
| 16 | `TeaHouse` | Quán Trà & Tửu Quán | Làng Cổ | `3.8` | `6.8 × 5.8 m` | `+4.9 m` | `4.5 m` | 1,000–1,800 | `Socket_Lantern` |
| 17 | `Watchtower` | Chòi Canh Làng | Làng Cổ | `2.6` | `4.4 × 4.4 m` | `+3.7 m` | `6.6 m` | 1,000–1,800 | `Socket_Lantern` |
| 18 | `Blacksmith` | Lò Rèn Làng | Trấn Thị | `3.6` | `6.4 × 5.2 m` | `+4.7 m` | `4.5 m` | 1,000–1,800 | `Socket_Smoke`, `Socket_Lantern` |
| 19 | `TailorWorkshop` | Xưởng Dệt May | Trấn Thị | `3.4` | `6.2 × 5.0 m` | `+4.5 m` | `4.0 m` | 900–1,600 | — |
| 20 | `VillageMarket` | Chợ Phiên | Trấn Thị | `4.6` | `8.2 × 7.2 m` | `+5.7 m` | `3.6 m` | 1,400–2,400 | `Socket_Lantern` |
| 21 | `WoodenBridge` | Cầu Gỗ Qua Sông *(trục Z)* | Xóm Nhỏ | `3.2` | `3.6 × 9.0 m` | Lối đi dọc Z | `1.8 m` | 600–1,200 | `Socket_Lantern` *(cọc xuống `-2.0m`, mặt cầu ở `Y ≈ 0.15m`)* |
| 22 | `VillageGate` | Cổng Làng Cổ *(lối đi giữa)* | Xóm Nhỏ | `2.6` | `5.0 × 2.8 m` | Xuyên trục Z | `4.6 m` | 900–1,600 | `Socket_Lantern` *(lòng cổng rộng ≥ `2.2m`, cao ≥ `2.5m`)* |
| 23 | `BuffaloBarn` | Chuồng Trâu Cày | Làng Cổ | `4.0` | `7.2 × 5.8 m` | `+5.1 m` | `3.8 m` | 900–1,600 | — |
| 24 | `RiverTradeDock` | Bến Thương Thuyền *(bờ nước)* | Làng Cổ | `3.6` | `6.6 × 6.6 m` | `+4.7 m` | `3.8 m` | 1,000–1,800 | `Socket_Lantern` *(cọc xuống `-1.2m`)* |

---

## 4. Bảng Đặc Tả Nhân Vật, Đạo Cụ Động & Tự Nhiên

### 4.1. Nhân vật (`Assets/Art/Blender/Characters/`)
| Tên file `.fbx` | Chiều cao / Kích thước | Poly Budget | Animation Clips chuẩn | Sockets |
| :--- | :---: | :---: | :--- | :--- |
| `CHR_Villager_Male.fbx` | Cao `1.75 m` (kèm Nón lá `1.90 m`) | 600–1,200 | `Idle`, `Walk`, `Work`, `Carry`, `Sleep`, `Defend` | `Socket_Carry`, `Socket_Weapon` |
| `CHR_Villager_Female.fbx` | Cao `1.68 m` (kèm Nón lá `1.84 m`) | 600–1,200 | `Idle`, `Walk`, `Work`, `Carry`, `Sleep`, `Defend` | `Socket_Carry`, `Socket_Weapon` |
| `CHR_Buffalo.fbx` | Cao `1.55 m`, Dài `2.40 m`, Rộng `1.05 m` | 800–1,400 | `Idle`, `Walk`, `Plow` | `Socket_Cargo` |
| `CHR_Wolf.fbx` | Cao `0.85 m`, Dài `1.35 m` | 500–900 | `Idle`, `Run`, `Attack` | — |
| `CHR_Bandit.fbx` | Cao `1.75 m` | 600–1,100 | `Idle`, `Run`, `Attack` | — |

### 4.2. Đạo cụ động (`Assets/Art/Blender/Props/`) & Tự nhiên (`Assets/Art/Blender/Environment/`)
| Tên file `.fbx` | Kích thước chuẩn | Poly Budget | Ghi chú |
| :--- | :---: | :---: | :--- |
| `PRP_TradeBoat.fbx` | Rộng `2.2 m × Dài 5.6 m × Cao 3.8 m` | 800–1,500 | Thuyền buôn cánh buồm nâu có mui che; pivot ở mực nước `Y = 0` |
| `PRP_RiverLantern.fbx` | Đường kính `0.55 m × Cao 0.40 m` | 120–300 | Đèn hoa đăng cánh sen thả trôi sông buổi tối lễ hội |
| `ENV_TimberTree.fbx` | Cao `4.5 – 5.5 m`, tán rộng `3.2 m` | 300–700 | Gốc bám `(0, 0, 0)` tránh hở chân trên dốc |
| `ENV_BambooGrove.fbx` | Cao `4.5 – 6.0 m`, cụm rộng `1.8 m` | 350–750 | Khóm 5–7 thân tre uốn nhẹ đặc trưng làng Việt |
| `ENV_BerryBush.fbx` | Cao `1.1 m`, rộng `1.6 m` | 150–350 | Bụi cây có quả đỏ dễ nhận diện |
| `ENV_StoneBoulder.fbx` | Cao `1.2 m`, rộng `2.4 m` | 150–350 | Tảng đá vôi có chút rêu xanh |
| `ENV_IronVein.fbx` | Cao `1.3 m`, rộng `2.2 m` | 200–400 | Đá sẫm có mạch quặng kim loại ánh xám/nâu |

---

## 5. Lộ Trình Vẽ Blender Theo 3 Đợt (Thay Tới Đâu Đẹp Tới Đó!)

Vì `VisualRegistrySO` ở chế độ `BlenderCustomAssets` tự động dùng model Blender cho những ô đã gắn và fallback về `ProceduralLowPoly` cho phần còn lại, bạn nên vẽ theo **3 đợt ưu tiên**:

1. **Đợt 1 — Diện mạo cốt lõi (8 model — đổi 70% hình ảnh game ngay lập tức):**
   `CHR_Villager_Male`, `CHR_Villager_Female`, `BLD_Campfire_Stage2`, `BLD_ThatchHut_Stage2`, `BLD_TileHouse_Stage2`, `BLD_CommunalHouse_Stage2`, `ENV_TimberTree`, `ENV_BambooGrove`.
2. **Đợt 2 — Nhịp sống & Nông nghiệp Việt Nam (10 model):**
   `BLD_VillageWell_Stage2`, `BLD_RicePaddy_Stage2`, `BLD_TeaHouse_Stage2`, `BLD_VillageGate_Stage2`, `BLD_WoodenBridge_Stage2`, `BLD_FishingDock_Stage2`, `BLD_Storehouse_Stage2`, `BLD_BambooPalisade_Stage2`, `CHR_Buffalo`, `PRP_TradeBoat`.
3. **Đợt 3 — Hoàn tất toàn bộ xưởng thủ công, phòng thủ & đạo cụ (19 model còn lại + Stage0/Stage1 tùy chọn):**
   Các xưởng còn lại (`WoodcutterCamp`, `ForagerHut`, `FirewoodYard`, `Sawmill`, `StoneQuarry`, `RiceMill`, `VillageKitchen`, `Watchtower`, `Blacksmith`, `TailorWorkshop`, `VillageMarket`, `BuffaloBarn`, `RiverTradeDock`), `CHR_Wolf`, `CHR_Bandit`, `PRP_RiverLantern`, `ENV_BerryBush`, `ENV_StoneBoulder`, `ENV_IronVein`.
