# Kiến Trúc Hệ Thống — Where Kingdoms Grow (Làng Cổ Việt Nam)

Tài liệu kỹ thuật giúp mọi Agent và lập trình viên nắm nhanh toàn bộ kiến trúc, ranh giới Assembly, luồng dữ liệu, hệ thống mô phỏng và cách mở rộng game trên **Unity 6 (`6000.0.84f1`) URP**.

---

## 1. Sơ Đồ Kiến Trúc Tổng Thể

```mermaid
flowchart TB
    subgraph Core["WhereKingdomsGrow.Core (Pure C# — NO UnityEngine)"]
        WS["WorldSimulation (Root Facade & SaveData)"]
        WG["WorldGrid (128x128 Height, Fertility, DesireWear, Roads, A*)"]
        INV["ResourceInventory (13 Resources)"]
        CAT["BuildingCatalog (21 Buildings)"]
        TIME["TimeAndSeasonSystem (24h, 4 Seasons, Weather)"]
        ECO["EconomyAndBuildSystem (Placement, Rice Paddy, Auto-Assign)"]
        AI["VillagerAISystem (24h Routine, Hauling, Social, Militia)"]
        PROG["ProgressionAndEventSystem (4 Village Tiers, Seasonal Events)"]
        DEF["DefenseSystem (Peaceful Toggle, Watchtower, Light Raids)"]
        LOC["ViLocalization (Vietnamese Strings & Name Gen)"]
        WS --> WG
        WS --> INV
        WS --> CAT
        WS --> TIME
        WS --> ECO
        WS --> AI
        WS --> PROG
        WS --> DEF
        WS --> LOC
    end

    subgraph Runtime["WhereKingdomsGrow.Runtime (Unity 6 URP)"]
        BOOT["GameBootstrap (Orchestrator + JSON Save/Load)"]
        CTR["Contracts (IGameReadModel + IGameCommandBus — Phase 0)"]
        subgraph Visuals["Visual Presentation Layer"]
            REG["VisualRegistrySO (Greybox / LowPoly / Blender Overrides)"]
            GBX["GreyboxModelFactory (Phase 0 — Fast Primitives)"]
            VNF["VietnameseModelFactory (Procedural Low-Poly + Overrides)"]
            TER["TerrainViewController (Live Desire Path ControlMap)"]
            LGT["DayNightLightingController (Sun/Moon + Rain/Snow)"]
        end
        subgraph InputAudio["Controls & Audio"]
            CAM["SeamlessRtsCamera (Overview -> Shoulder + Follow)"]
            PLC["PlacementController (Organic Rotation + Road Brush)"]
            AUD["AmbientAudioController + AudioLibrarySO"]
        end
        subgraph UI["UI Layer (Vietnamese uGUI)"]
            HUD["VietnameseHudController -> Modular Widgets (Phase 1)"]
        end

        BOOT --> WS
        BOOT --> Visuals
        BOOT --> InputAudio
        BOOT -.->|"Implements"| CTR
        HUD -.->|"Reads & Commands only via"| CTR
        REG --> GBX
        REG --> VNF
    end

    subgraph EditorTests["Editor & Automated Verification"]
        SETUP["WhereKingdomsGrowSetup (1-Click / Batchmode Scene Gen)"]
        TESTS["WorldSimulationTests (NUnit EditMode & PlayMode)"]
        SETUP --> BOOT
        TESTS --> Core
        TESTS --> Visuals
    end
```

---

## 2. Ranh Giới Assembly Definitions (`.asmdef`)

| Assembly | Đường dẫn | Tham chiếu | Ghi chú quan trọng |
| :--- | :--- | :--- | :--- |
| `WhereKingdomsGrow.Core` | `Assets/Scripts/Core/WhereKingdomsGrow.Core.asmdef` | *(Không có)* | `noEngineReferences: true` — **Cấm tuyệt đối** mọi kiểu dữ liệu của `UnityEngine`. |
| `WhereKingdomsGrow.Runtime` | `Assets/Scripts/Runtime/WhereKingdomsGrow.Runtime.asmdef` | `Core`, `URP`, `InputSystem` | Lớp trình diễn Unity, Camera, Placement, Audio, UI, ScriptableObject Profiles. |
| `WhereKingdomsGrow.Editor` | `Assets/Scripts/Editor/WhereKingdomsGrow.Editor.asmdef` | `Core`, `Runtime`, `URP` | Chỉ biên dịch trên Editor (`includePlatforms: ["Editor"]`). Sinh scene & bind Blender assets. |
| `WhereKingdomsGrow.Tests` | `Assets/Scripts/Tests/EditMode/WhereKingdomsGrow.Tests.asmdef` | `Core`, `Runtime`, `TestRunner`, `nunit` | Chỉ chạy trên Editor khi `UNITY_INCLUDE_TESTS` bật. |

---

## 3. Bản Đồ Mã Nguồn Hiện Có

### 3.1. Lõi Mô Phỏng (`Assets/Scripts/Core/`)
- `Model/Enums.cs` — Khai báo toàn bộ enum: `ResourceType` (13), `BuildingType` (21), `BuildingCategory` (4), `Season` (4), `WeatherType` (4), `VillageTier` (4), `JobType` (15), `VillagerState` (10), `VillagerEmotion` (8), `RoadType`, `WorldNodeType` (5), `ThreatType` (2), `VillageEventType` (4), `Vec2f`, `ResourceAmount`.
- `Model/ResourceInventory.cs` — Sổ cái 13 tài nguyên, sức chứa kho động (`StorageCapacity`), tiêu thụ/cộng dồn an toàn.
- `Model/BuildingCatalog.cs` — Bảng thông số tĩnh của toàn bộ 21 công trình (`FootprintRadius`, `BuildCosts`, `WorkSecondsRequired`, `MaxWorkers`, `HousingCapacity`, `StorageBonus`, `HappinessAura`, `WarmthRadius`, `UpgradesTo`, `RecipeInputs/Outputs`).
- `Model/WorldGrid.cs` — Bản đồ thung lũng `128×128` ô (`CellSize = 2.0f` => `256m × 256m`, `WaterLevel = 2.0f`):
  - Sinh địa hình đồi bao quanh thung lũng trung tâm, sông uốn lượn, ao cá, đất phù sa màu mỡ, ~620 cụm tài nguyên tự nhiên + cụm khởi đầu quanh tâm.
  - **Desire Paths:** `DesireWear[x,z]` (`0..1`) tăng theo bước chân dân làng có lan nhẹ 4 ô kề; phai dần vào Xuân/Hạ nếu bỏ hoang; `Roads[x,z]` hỗ trợ nâng cấp `RoadType.BrickStone`.
  - **A* Pathfinding (`FindPath`):** Ưu tiên đường gạch (`cost × 0.58`) và lối mòn cỏ (`cost × (1 - 0.34 × wear)`), tránh nước và vùng `Blocked` của công trình.
- `Model/BuildingInstance.cs` — Trạng thái thực tế từng công trình: tọa độ tự do `(X, Z, RotationY)`, 3 giai đoạn xây dựng (`VisualStage`: `0` bãi cọc -> `1` khung gỗ -> `2` hoàn chỉnh), vật liệu đã giao, nâng cấp `ThatchHut -> TileHouse`, độ tăng trưởng lúa (`CropGrowth`) & độ phì nhiêu cục bộ (`LocalSoilFertility`).
- `Model/VillagerEntity.cs` — Thực thể từng người dân: tên, họ gia đình, tuổi, nhà ở, nơi làm việc, 4 nhu cầu (`Hunger`, `Warmth`, `Rest`, `Happiness`), trang bị (`HasWarmCoat`, `HasTools`), vật phẩm đang vác (`IsCarrying`), trạng thái dân binh, đường đi A* và `LifeLog` (12 dòng nhật ký gần nhất).
- `Model/ThreatEntity.cs` — Định nghĩa `ThreatEntity` (sói rừng / trộm nhỏ), `ArrowProjectileEvent`, `VillageEvent`.
- `Localization/ViLocalization.cs` — Bảng chuỗi Tiếng Việt đầy đủ & bộ sinh tên làng/tên người thuần Việt (họ + đệm + tên).
- `Systems/TimeAndSeasonSystem.cs` — Đồng hồ 24h (`RealSecondsPerGameDay = 180f`, `DaysPerSeason = 3`), nhiệt độ theo mùa & ngày/đêm, chuyển sắc `AutumnBlend`/`WinterBlend`, thời tiết `Clear/Cloudy/Rain/Snow`, lịch thắp đèn lồng (`17:30–06:15`).
- `Systems/EconomyAndBuildSystem.cs` — Kiểm tra đặt nhà tự do (`CanPlaceBuilding`), san phẳng nền (`FlattenFootprint`), xây/nâng cấp/tháo dỡ (hoàn 40%), điều phối `+/-` công nhân & `AutoAssignWorkers`, chu kỳ lúa nước 4 mùa, tái sinh cây/tre tự nhiên.
- `Systems/VillagerAISystem.cs` — Vòng đời hành vi 24 giờ: `06:00–17:30` làm việc/khuân vật liệu/dựng nhà/làm ruộng -> `17:30–21:30` tụ tập trò chuyện quanh Bếp Lửa/Đình Làng/Quán Trà -> `21:30–05:50` về nhà ngủ; ưu tiên ăn khi đói, sưởi ấm mùa Đông; chuyển sang Dân binh khi `MilitiaRallied`.
- `Systems/ProgressionAndEventSystem.cs` — Đánh giá 4 cấp bậc làng, đón cư dân mới mỗi đầu mùa khi còn chỗ ở & Hạnh phúc ≥ 55%, sinh sự kiện Chợ phiên / Đêm hội Sân đình / Đoàn dân di cư.
- `Systems/DefenseSystem.cs` — Bật/tắt `PeacefulMode`, cảnh báo sớm `14s`, Chòi Canh tự bắn tên, Lũy Tre làm chậm 65%, quy tắc không phá hủy công trình (`Integrity >= 70%`).
- `Systems/WorldSimulation.cs` — Facade chính gọi `Tick(realDeltaSeconds)` với sub-step cố định (`<= 0.05s`) và `ExportSaveData()` / `LoadSaveData()` qua DTO `SimulationSaveData`.

### 3.2. Lớp Trình Diễn Unity (`Assets/Scripts/Runtime/` & `Assets/Shaders/`)
- `Profiles/VisualRegistrySO.cs` — ScriptableObject override Prefab 3D cho từng `BuildingType`, `WorldNodeType`, Villager, Threat (sẽ bổ sung `VisualRenderMode` ở Phase 0).
- `Profiles/AudioLibrarySO.cs` — ScriptableObject override nhạc nền & SFX.
- `Visuals/ProceduralMeshBuilder.cs` & `Visuals/VietnameseModelFactory.cs` — Bộ sinh mesh Low-Poly Stylized (mái đao cong, nón lá, cây đa, lũy tre, ruộng lúa nước, 3 giai đoạn xây dựng, đèn lồng).
- `Visuals/TerrainViewController.cs` — Dựng mesh địa hình + `MeshCollider` + cập nhật `Texture2D _ControlMap` (`R=DesireWear, G=StoneRoad, B=Fertility, A=Shore`) cho shader địa hình + mặt nước sông/ao.
- `Visuals/DayNightLightingController.cs` — Mặt trời/trăng 24h, sương mù chuyển sắc theo mùa & Particle mưa/tuyết bám theo camera.
- `Controllers/GameBootstrap.cs` — Khởi tạo & đồng bộ toàn bộ pool hình ảnh, điều khiển vòng lặp `Update()`, Lưu/Tải file JSON tại `Application.persistentDataPath/where_kingdoms_grow_save.json`.
- `Controllers/SeamlessRtsCamera.cs` — Camera zoom mượt từ `74m` (toàn thung lũng, góc `58°`) xuống `5.5m` (ngang vai dân làng, góc `20°`) + chế độ Follow Villager.
- `Controllers/PlacementController.cs` — Ghost đặt nhà xoay góc (`R`, `Shift` căn lưới), tự bật overlay độ phì nhiêu đất khi đặt `RicePaddy`, cọ lát đường gạch, chọn nhà/dân bằng Raycast.
- `Controllers/AmbientAudioController.cs` — Tổng hợp procedural âm thanh gió, mưa, chặt gỗ, chuông ngũ cung, trống làng (ưu tiên `AudioLibrarySO` nếu đã gắn clip).
- `UI/VietnameseHudController.cs` — Toàn bộ HUD Tiếng Việt uGUI (Phase 1 sẽ chia tách thành các Widget độc lập trong `Runtime/UI/Widgets/`).
- `Shaders/WKG_TerrainDesirePath.shader`, `WKG_StylizedWater.shader`, `WKG_StylizedVertexLit.shader` — 3 shader URP tùy chỉnh không lỗi biên dịch.

### 3.3. Editor & Kiểm Thử
- `Assets/Scripts/Editor/WhereKingdomsGrowSetup.cs` — Menu `Where Kingdoms Grow/Setup Main Scene & Default Assets` và hàm batchmode `BatchSetupProject`.
- `Assets/Scripts/Tests/EditMode/WorldSimulationTests.cs` — Bộ 10 NUnit test đang PASS 100%.

---

## 4. Kiến Trúc Tách Rời Cho Giai Đoạn Song Song (Phase 0 -> Phase 4)

### 4.1. Hợp đồng `Contracts/` (Cho Code Agent & UI Agent chạy độc lập)
Ở Phase 0, mọi giao tiếp giữa `GameBootstrap` và `Runtime/UI/**` được chuẩn hóa qua `Assets/Scripts/Runtime/Contracts/IGameContracts.cs`:
- **`IGameReadModel`:** Chỉ cung cấp quyền đọc dữ liệu mô phỏng, đối tượng đang chọn, trạng thái camera/audio/placement và `ActiveRenderMode`.
- **`IGameCommandBus`:** Cung cấp mọi thao tác người chơi (tạo làng mới, lưu/tải, đổi tốc độ, bật/tắt Hòa bình, gán công nhân, nâng cấp, tháo dỡ, triệu tập dân binh, chọn công cụ xây/lát đường, đổi chế độ hiển thị).

### 4.2. Cơ chế 3 Chế Độ Hiển Thị (Greybox -> LowPoly -> Blender)
`VisualRegistrySO.DefaultRenderMode` hỗ trợ 3 chế độ dùng chung 1 interface `IVillageModelFactory`:
1. **`PrimitiveGreybox` (Dùng suốt Phase 1–3):** Khối hình học nguyên thủy phân màu + nhãn nổi -> tốc độ lập trình & test tính năng mới cực nhanh.
2. **`ProceduralLowPoly`:** Bộ mô hình Low-Poly Việt Nam dựng sẵn bằng code trong `VietnameseModelFactory`.
3. **`BlenderCustomAssets` (Dùng từ Phase 4):** Ưu tiên tuyệt đối Prefab tạo từ file `.fbx` Blender trong `Assets/Art/Blender/` (tự động gắn bởi `BlenderAssetBinder.cs`), tự fallback về `ProceduralLowPoly` nếu một công trình nào đó chưa kịp vẽ xong.

---

## 5. Vòng Đời 1 Khung Hình (Runtime Tick Flow)

```mermaid
sequenceDiagram
    participant U as Unity Update()
    participant B as GameBootstrap
    participant S as WorldSimulation (Core)
    participant V as Terrain & Visual Pools
    participant H as Vietnamese UI Widgets

    U->>B: Update(Time.deltaTime)
    B->>S: Sim.Tick(dt) [sub-step <= 0.05s]
    S->>S: Time -> Economy -> VillagerAI -> Progression -> Defense
    B->>V: Sync Terrain/DesireWear, Lighting, Buildings, Villagers, Threats, Arrows
    U->>H: Refresh UI (~5 Hz via IGameReadModel)
    H->>B: User clicks -> IGameCommandBus
```

---

## 6. Chuỗi Sản Xuất & Cấp Bậc Làng (Tóm Tắt Nhanh)

| Cấp Bậc Làng | Điều kiện mở khóa | Công trình chính mở mới |
| :--- | :--- | :--- |
| **0. Trại Khai Hoang** | Khởi đầu (6 dân) | Bếp Lửa, Nhà Tranh (4 dân), Trại Đốn Gỗ & Tre, Lều Hái Lượm, Bến Đánh Cá, Kho Làng, Sân Bổ Củi, Giếng Nước Cây Đa |
| **1. Xóm Nhỏ** | ≥ 8 dân, ≥ 4 công trình, Hạnh phúc ≥ 52% | Ruộng Lúa Nước (4 mùa), Nhà Xay Gạo, Xưởng Mộc (Ván), Mỏ Đá & Quặng, Lũy Tre Làng *(Phase 1: +Cầu Gỗ, +Cổng Làng)* |
| **2. Làng Cổ** | ≥ 14 dân, ≥ 8 công trình, Hạnh phúc ≥ 60% | Đình Làng, Nhà Gỗ Mái Ngói (6 dân / nâng cấp từ Nhà Tranh), Bếp Làng (Cơm & Bánh), Quán Trà, Chòi Canh *(Phase 2: +Chuồng Trâu)* |
| **3. Trấn Thị** | ≥ 22 dân, có Đình Làng, Hạnh phúc ≥ 66% | Lò Rèn (Nông cụ), Xưởng Dệt May (Áo ấm), Chợ Phiên *(Phase 2: +Bến Thương Thuyền)* |
