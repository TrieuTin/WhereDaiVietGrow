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
- `Model/Enums.cs` — Khai báo toàn bộ enum: `ResourceType` (13), `BuildingType` (25 — gồm `WoodenBridge`, `VillageGate`, `BuffaloBarn`, `RiverTradeDock`), `BuildingCategory` (4), `Season` (4), `WeatherType` (4), `VillageTier` (4), `JobType` (16 — gồm `Herder`), `VillagerState` (10), `VillagerEmotion` (8), `RoadType`, `WorldNodeType` (5), `ThreatType` (2), `VillageEventType` (4), `Vec2f`, `ResourceAmount`.
- `Model/ResourceInventory.cs` — Sổ cái 13 tài nguyên, sức chứa kho động (`StorageCapacity`), tiêu thụ/cộng dồn an toàn kèm callback tự động ghi nhận vào `EconomyStatsTracker`.
- `Model/BuildingCatalog.cs` — Bảng thông số tĩnh của toàn bộ 25 công trình (`FootprintRadius`, `BuildCosts`, `WorkSecondsRequired`, `MaxWorkers`, `HousingCapacity`, `StorageBonus`, `HappinessAura`, `WarmthRadius`, `IsBridge`, `IsGate`, `IsBuffaloBarn`, `IsTradeDock`, `UpgradesTo`, `RecipeInputs/Outputs`).
- `Model/BuffaloEntity.cs`, `Model/TradeOffer.cs`, `Model/EconomyStatsTracker.cs` — Thực thể Trâu cày/kéo gỗ, danh sách mặt hàng Chợ phiên và bộ thống kê Thu/Chi 4 mùa.
- `Model/WorldGrid.cs` — Bản đồ thung lũng `128×128` ô (`CellSize = 2.0f` => `256m × 256m`, `WaterLevel = 2.0f`):
  - Sinh địa hình đồi bao quanh thung lũng trung tâm, sông uốn lượn, ao cá, đất phù sa màu mỡ, ~620 cụm tài nguyên tự nhiên + cụm khởi đầu quanh tâm.
  - **Desire Paths & Bridges:** `DesireWear[x,z]` (`0..1`), `Roads[x,z]`, và `Bridges[x,z]` cho phép băng qua sông qua `WoodenBridge` với chiều cao mặt cầu `SampleWalkableHeight`.
  - **A* Pathfinding (`FindPath`):** Dùng buffer tái sử dụng chống GC + hàng đợi time-sliced trong `VillagerAISystem` (`MaxPathComputationsPerTick = 10`), ưu tiên đường gạch (`cost × 0.58`), cầu gỗ (`cost × 0.65`) và lối mòn cỏ (`cost × (1 - 0.34 × wear)`).
- `Model/BuildingInstance.cs` — Trạng thái thực tế từng công trình: tọa độ tự do `(X, Z, RotationY)`, 3 giai đoạn xây dựng (`VisualStage`: `0` bãi cọc -> `1` khung gỗ -> `2` hoàn chỉnh), vật liệu đã giao, nâng cấp `ThatchHut -> TileHouse`, độ tăng trưởng lúa (`CropGrowth`) & độ phì nhiêu cục bộ (`LocalSoilFertility`).
- `Model/VillagerEntity.cs` — Thực thể từng người dân: tên, họ gia đình, tuổi, nhà ở, nơi làm việc, 4 nhu cầu (`Hunger`, `Warmth`, `Rest`, `Happiness`), trang bị (`HasWarmCoat`, `HasTools`), vật phẩm đang vác (`IsCarrying`), trạng thái dân binh, đường đi A* và `LifeLog` (12 dòng nhật ký gần nhất).
- `Model/ThreatEntity.cs` — Định nghĩa `ThreatEntity` (sói rừng / trộm nhỏ), `ArrowProjectileEvent`, `VillageEvent`.
- `Localization/ViLocalization.cs` — Bảng chuỗi Tiếng Việt đầy đủ & bộ sinh tên làng/tên người thuần Việt (họ + đệm + tên).
- `Systems/TimeAndSeasonSystem.cs` — Đồng hồ 24h (`RealSecondsPerGameDay = 180f`, `DaysPerSeason = 3`), nhiệt độ theo mùa & ngày/đêm, chuyển sắc `AutumnBlend`/`WinterBlend`, thời tiết `Clear/Cloudy/Rain/Snow`, lịch thắp đèn lồng (`17:30–06:15`).
- `Systems/EconomyAndBuildSystem.cs` — Kiểm tra đặt nhà tự do (`CanPlaceBuilding`), san phẳng nền (`FlattenFootprint`), xây/nâng cấp/tháo dỡ (hoàn 40%), điều phối `+/-` công nhân & `AutoAssignWorkers`, chu kỳ lúa nước 4 mùa, tái sinh cây/tre tự nhiên.
- `Systems/VillagerAISystem.cs` — Vòng đời hành vi 24 giờ: `06:00–17:30` làm việc/khuân vật liệu/dựng nhà/làm ruộng -> `17:30–21:30` tụ tập trò chuyện quanh Bếp Lửa/Đình Làng/Quán Trà -> `21:30–05:50` về nhà ngủ; ưu tiên ăn khi đói, sưởi ấm mùa Đông; chuyển sang Dân binh khi `MilitiaRallied`.
- `Systems/ProgressionAndEventSystem.cs` — Đánh giá 4 cấp bậc làng, đón cư dân mới mỗi đầu mùa khi còn chỗ ở & Hạnh phúc ≥ 55%, sinh sự kiện Chợ phiên / Đêm hội Sân đình / Đoàn dân di cư.
- `Systems/DefenseSystem.cs` — Bật/tắt `PeacefulMode`, cảnh báo sớm `14s`, Chòi Canh tự bắn tên, Lũy Tre làm chậm 65%, quy tắc không phá hủy công trình (`Integrity >= 70%`).
- `Systems/BuffaloSystem.cs` & `Systems/TradeSystem.cs` — Điều khiển Trâu cày ruộng (+35% sản lượng, +20% tốc độ lúa) & kéo vật liệu xây dựng (×3 sức mang), và hệ thống Thương Thuyền cập bến giao dịch nhiều mặt hàng.
- `Systems/WorldSimulation.cs` — Facade chính gọi `Tick(realDeltaSeconds)` với sub-step cố định (`<= 0.05s`), quản lý `MudFactor`, `AreRiverLanternsActive`, sự kiện `OnSeasonAutoSaveRequested`, và `ExportSaveData()` / `LoadSaveData()` (`SaveVersion = 2`, tương thích ngược v1).

### 3.2. Lớp Trình Diễn Unity (`Assets/Scripts/Runtime/` & `Assets/Shaders/`)
- `Contracts/IGameContracts.cs` — `IGameReadModel` & `IGameCommandBus` tách rời hoàn toàn UI khỏi Core/Bootstrap.
- `Profiles/VisualRegistrySO.cs` — ScriptableObject chọn `VisualRenderMode` (`PrimitiveGreybox` / `ProceduralLowPoly` / `BlenderCustomAssets`) và override Prefab 3D Blender.
- `Profiles/AudioLibrarySO.cs` — ScriptableObject override nhạc nền & SFX.
- `Visuals/IVillageModelFactory.cs`, `Visuals/GreyboxModelFactory.cs`, `Visuals/ProceduralMeshBuilder.cs`, `Visuals/VietnameseModelFactory.cs` — Bộ dựng hình thể cơ bản Greybox (Phase 0–3) và Low-Poly Stylized + Blender overrides (Phase 4) cho đủ 25 công trình.
- `Visuals/VillagerAnimatorBridge.cs` & `Visuals/CozyVfxController.cs` — Cầu nối Animator & Empty Sockets (`Socket_Carry`/`Weapon`/`Cargo`) cho nhân vật Blender, URP Global Volume (`Bloom`, `Tonemapping ACES`, `ColorAdjustments`, `Vignette`) và khói bếp/lửa trại VFX (`Socket_Smoke`).
- `Visuals/TerrainViewController.cs` — Dựng mesh địa hình + `MeshCollider` + cập nhật `Texture2D _ControlMap` (`R=DesireWear, G=StoneRoad, B=Fertility, A=Shore`) cho shader địa hình + mặt nước sông/ao.
- `Visuals/DayNightLightingController.cs` — Mặt trời/trăng 24h, sương mù chuyển sắc theo mùa & Particle mưa/tuyết bám theo camera.
- `Controllers/GameBootstrap.cs` — Triển khai `IGameReadModel`/`IGameCommandBus` (gồm `GetBuildingIcon`), đồng bộ visual pools + Animator + VFX, chuyển nóng `VisualRenderMode`, Lưu/Tải 5 khe + Auto-Save JSON.
- `Controllers/SeamlessRtsCamera.cs` — Camera zoom mượt từ `74m` (toàn thung lũng, góc `58°`) xuống `5.5m` (ngang vai dân làng, góc `20°`) + chế độ Follow Villager.
- `Controllers/PlacementController.cs` — Ghost đặt nhà xoay góc (`R`, `Shift` căn lưới), tự bật overlay độ phì nhiêu đất khi đặt `RicePaddy`, cọ lát đường gạch, chọn nhà/dân bằng Raycast.
- `Controllers/AmbientAudioController.cs` — Tổng hợp procedural âm thanh gió, mưa, chặt gỗ, chuông ngũ cung, trống làng (ưu tiên `AudioLibrarySO` nếu đã gắn clip).
- `UI/UiStyleFactory.cs`, `UI/UiModalFader.cs`, `UI/VietnameseHudController.cs`, `UI/Widgets/*` — 15 Widget độc lập mang mỹ thuật Giấy Dó & Gỗ Sơn Son, gắn icon 25 công trình và hiệu ứng fade mượt trên modal.
- `Shaders/WKG_TerrainDesirePath.shader`, `WKG_StylizedWater.shader`, `WKG_StylizedVertexLit.shader` — 3 shader URP tùy chỉnh không lỗi biên dịch.

### 3.3. Editor & Kiểm Thử
- `Assets/Scripts/Editor/WhereKingdomsGrowSetup.cs` — Menu `Where Kingdoms Grow/Setup Main Scene & Default Assets` (bật URP Post-Processing, dựng thư mục Blender & bake 25 thumbnails mặc định) và hàm batchmode `BatchSetupProject`.
- `Assets/Scripts/Editor/BlenderAssetBinder.cs` & `ThumbnailBaker.cs` — Quét `.fbx`/`.glb`/`.prefab` trong `Assets/Art/Blender/*` -> tạo Prefab & gắn vào `VisualRegistry.asset`, kiểm toán mesh/material/pivot/footprint, và chụp 25 icon PNG vào `Assets/Resources/Thumbnails/`.
- `Assets/Scripts/Tests/EditMode/` (`WorldSimulationTests.cs`, `SoakAndBalanceTests.cs`, `StressTests.cs`, `Phase3AcceptanceTests.cs`, `BlenderAssetAuditTests.cs`) — **35 EditMode tests** (Stress 200 dân `0.245ms/tick`, 25 tiêu chí Phase 3, Audit Blender & VFX & 25 Thumbnails).
- `Assets/Scripts/Tests/PlayMode/MainSceneSmokeTests.cs` — **4 PlayMode Smoke Tests** tải trực tiếp `MainScene.unity` (kiểm tra 15 Widgets, 3 RenderModes, 5 Save Slots, Minimap, Post-Processing, Icons, Smoke VFX & Animator Bridge).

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
