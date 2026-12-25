# Báo Cáo Kiểm Thử QA — Where Kingdoms Grow (Làng Cổ Việt Nam)

> **Người lập báo cáo:** `qa-tester`
> **Giai đoạn kiểm thử:** Phase 2 — Chiều Sâu Đời Sống & Nội Dung Mở Rộng (`P2-1` .. `P2-9`)
> **Engine:** Unity 6 (`6000.0.84f1`) URP `17.0.4`
> **Chế độ hiển thị mặc định kiểm thử:** `VisualRenderMode.PrimitiveGreybox` (+ kiểm chứng `ProceduralLowPoly`)
> **Kết luận tổng thể:** **PASS (100% — 24/24 Automated Tests PASS, 0 Errors, 0 Warnings, 0 Open Bugs)**

---

## 1. Tóm Tắt 3 Bước Kiểm Chứng Tự Động (Unity 6 Batchmode)

| # | Bước kiểm chứng | Lệnh / Phạm vi | Exit Code | Kết quả | Thời lượng | Log & Kết quả XML |
| :-: | :--- | :--- | :-: | :--- | :-: | :--- |
| **1** | **Compile C# + Shader & Scene Gen** | `WhereKingdomsGrowSetup.BatchSetupProject` | `0` | **PASS** — 0 `error CS`, 0 `warning CS`, 0 `Shader error`, 0 `Exception` | `26s` | `Logs/phase2_setup.log` |
| **2** | **EditMode Unit, Soak & Stress Tests** | `WhereKingdomsGrow.Tests` (EditMode) | `0` | **PASS — 22 / 22 PASS** (`0` failed, `0` skipped) | `38.489s` (test) | `Logs/phase2_editmode.xml`, `Logs/phase2_editmode.log` |
| **3** | **PlayMode Scene Smoke Tests** | `WhereKingdomsGrow.PlayModeTests` (PlayMode) | `0` | **PASS — 2 / 2 PASS** (`0` failed, `0` skipped) | `2.318s` (test) | `Logs/phase2_playmode.xml`, `Logs/phase2_playmode.log` |

### Chỉ số Hiệu Năng Nổi Bật (200 Dân Làng)
- **Thời gian trung bình mỗi single tick (`0.05s`) với 200 dân làng + 24+ công trình + Trâu cày:** **`0.348 ms`** (`13.92 ms` tổng cộng cho `40` tick ban ngày — **nhanh hơn 11 lần** so với ngân sách `< 4.0 ms`!).
- **Soak Test 3 năm (12 mùa / 36 ngày game) liên tục với 200 dân làng:** hoàn tất sạch trong `37.178s` với `0` NaN/Infinity, `0` cư dân/trâu vượt biên bản đồ, thống kê `EconomyStatsTracker` ghi nhận sản xuất và tiêu thụ dương xuyên suốt các mùa.

### Kiểm toán Log (`phase2_setup.log`, `phase2_editmode.log`, `phase2_playmode.log`)
Quét tự động cả 3 tệp log với bộ mẫu `error CS|warning CS|Shader error|Compilation failed|Aborting batchmode|Exception:|NullReferenceException|MissingReferenceException|Assertion failed`:
- `Logs/phase2_setup.log`: **CLEAN (0 matches)** — `[WKG] BatchSetupProject completed successfully!`
- `Logs/phase2_editmode.log`: **CLEAN (0 matches)**
- `Logs/phase2_playmode.log`: **CLEAN (0 matches)**

---

## 2. Kết Quả Chi Tiết Bộ Test EditMode (`22 / 22 PASS`)

### 2.1. Bộ Test Mới Phase 2 — `Assets/Scripts/Tests/EditMode/StressTests.cs` (`P2-9`)

| # | Test Case | Task phủ | Kết quả | Thời lượng | Nội dung xác minh chính |
| :-: | :--- | :---: | :---: | :-: | :--- |
| 1 | `StressTest_200Villagers_ThreeFullYears_FastTicksAndStableState` | P2-1, P2-7, P2-9 | **PASS** | `37.178s` | Làng `ProsperousTown` đầy đủ (`TileHouse`, `ThatchHut`, `CommunalHouse`, `BuffaloBarn`, `RicePaddy`, `RiceMill`, `VillageKitchen`, `Storehouse`, `WoodcutterCamp`, `ForagerHut`, `FirewoodYard`, `VillageWell`) + **200 dân làng**. Đo 40 tick ban ngày (`0.05f`): trung bình **`0.348ms/tick`** (`< 4.0ms`). Chạy Soak **3 năm trọn vẹn** (12 mùa / 36 ngày game via `Tick(0.25f)`): đạt `Year >= 4`, đi đủ 4 mùa, 0 NaN/Infinity, mọi dân & trâu trong biên bản đồ, `sim.Stats` ghi nhận sản xuất & tiêu thụ dương nhiều mùa. |
| 2 | `BuffaloBarn_AssistsRicePaddyYieldAndHaulsTripleMaterials` | P2-1, P2-9 | **PASS** | `0.037s` | Đặt `BuffaloBarn` + `RicePaddy` gần đó + `ThatchHut` chưa xây ở cấp `AncientVillage`. Xác minh sinh `>= 2` trâu, trâu kéo nặng `> 3` vật liệu (tới `9`, gấp 3 lần dân thường) và giao `> 3` vật liệu trong 1 chuyến tới công trường, `sim.IsFarmAssistedByBuffalo(paddy.Id) == true`, và so sánh đối chứng tốc độ lớn lúa mùa Hạ có trâu nhanh hơn ~`20%` so với ruộng không có trâu. |
| 3 | `RiverTradeDock_MerchantBoatDocksAndExecutesActiveTrades` | P2-2, P2-9 | **PASS** | `0.018s` | Đặt `RiverTradeDock` ven sông ở cấp `AncientVillage`, gọi `sim.Trade.ForceDockMerchantBoat(sim)`. Xác minh `IsMerchantBoatDocked == true`, `CurrentOffers.Count >= 3`, gọi `sim.Trade.TryExecuteOffer(sim, 0)` trừ đúng `GiveAmount`, cộng đúng `ReceiveAmount`, và giảm `RemainingTrades` đi `1`. |
| 4 | `RainMudSlowsOffRoadButBrickRoadAndBridgeAreImmune` | P2-3, P2-9 | **PASS** | `0.020s` | So sánh `WorldGrid.GetMovementSpeedMultiplier(x, z, mudFactor: 0f vs 1f)`: cỏ đất thường giảm đúng `15%` (`0.85x`), Đường Gạch (`BrickStone`) giữ nguyên `1.35f`, Cầu Gỗ (`WoodenBridge`) giữ nguyên `1.25f`. Đồng thời xác minh `sim.AreRiverLanternsActive == true` lúc `19:30` có lễ hội (`FestivalHappinessBoost > 0f`) và `false` lúc `12:00` hoặc không có lễ hội. |
| 5 | `SaveAndLoadV2_PreservesBuffaloesTradeMudStatsAndBackwardCompat` | P2-4, P2-9 | **PASS** | `0.063s` | Xuất `SimulationSaveData` (`SaveVersion == 2`), roundtrip qua `JsonUtility`, nạp lại vào `WorldSimulation` mới: bảo toàn chính xác `Buffaloes.Count`, `MudFactor == 0.75f`, `Trade.IsMerchantBoatDocked`, `Trade.CurrentOffers.Count`, và `Stats.GetCurrentProduced/Consumed`. Kiểm chứng tương thích ngược JSON v1 (`SaveVersion == 0`, các danh sách Phase 2 null) tải & tick không phát sinh lỗi. |
| 6 | `Phase2Visuals_GreyboxAndLowPolyBuildBuffaloBarnRiverTradeDockBuffaloBoatAndLantern` | P2-1..P2-3, P2-9 | **PASS** | `0.026s` | Cả `GreyboxModelFactory` và `VietnameseModelFactory` đều dựng hợp lệ giai đoạn `0 -> 1 -> 2` và placement ghost cho `BuffaloBarn`, `RiverTradeDock`, cùng mesh hợp lệ cho `CreateBuffaloVisual`, `CreateTradeBoatVisual`, và `CreateRiverLanternVisual`. |

### 2.2. Bộ Test Phase 1 — `Assets/Scripts/Tests/EditMode/SoakAndBalanceTests.cs` (`4 / 4 PASS`)

| # | Test Case | Kết quả | Thời lượng |
| :-: | :--- | :---: | :-: |
| 7 | `FullYearFourSeasonSoakTest_StableEconomyNeedsAndNoNaN` | **PASS** | `0.561s` |
| 8 | `TimeSlicedPathfinding_Handles200VillagersWithinBudgetPerTick` | **PASS** | `0.024s` |
| 9 | `WoodenBridgeAndVillageGate_PlacementPathingAndVisuals` | **PASS** | `0.187s` |
| 10 | `FamilyGenerations_PairingBirthChildGrowthAndElderRetirement` | **PASS** | `0.098s` |

### 2.3. Bộ Test Baseline & Phase 0 — `Assets/Scripts/Tests/EditMode/WorldSimulationTests.cs` (`12 / 12 PASS`)

| # | Test Case | Kết quả | Thời lượng |
| :-: | :--- | :---: | :-: |
| 11 | `NewVillage_InitializesCampfireSixVillagersAndDeterministicSeed` | **PASS** | `0.027s` |
| 12 | `DesirePaths_FootstepsWearGrassAndIncreaseMovementSpeed` | **PASS** | `0.013s` |
| 13 | `ConstructionStages_LaborersHaulMaterialsAndCompleteBuilding` | **PASS** | `0.026s` |
| 14 | `ThatchHut_UpgradesToTileHouse_AtAncientVillageTier` | **PASS** | `0.020s` |
| 15 | `RicePaddy_GrowsInSpringSummerAndRestsInWinter` | **PASS** | `0.014s` |
| 16 | `VillagerDailyRoutine_SocializesAtEveningAndSleepsAtNight` | **PASS** | `0.015s` |
| 17 | `VillageTierProgression_AdvancesFromPioneerCampToSmallHamlet` | **PASS** | `0.014s` |
| 18 | `OptionalLightDefense_PeacefulClearsThreats_WatchtowerFiresArrows` | **PASS** | `0.015s` |
| 19 | `SaveAndLoad_JsonRoundtripPreservesVillageStateAndDesirePaths` | **PASS** | `0.030s` |
| 20 | `CustomUrpShadersAndAllProceduralVietnameseModels_CompileAndBuildCleanly` | **PASS** | `0.019s` |
| 21 | `GreyboxModelFactory_BuildsAllBuildingsStagesVillagersNodesAndThreats` | **PASS** | `0.037s` |
| 22 | `VisualRegistryAndContracts_DefaultToPrimitiveGreyboxAndImplementInterfaces` | **PASS** | `0.001s` |

---

## 3. Kết Quả Chi Tiết Bộ Test PlayMode (`2 / 2 PASS`)

Assembly: `Assets/Scripts/Tests/PlayMode/WhereKingdomsGrow.PlayModeTests.asmdef`
File: `Assets/Scripts/Tests/PlayMode/MainSceneSmokeTests.cs`

| # | Test Case | Task phủ | Kết quả | Thời lượng | Nội dung xác minh chính |
| :-: | :--- | :---: | :---: | :-: | :--- |
| 23 | `MainScene_BootsInGreyboxPlacesBuildingsSwitchesRenderModeAndRunsCleanly` | P1-5, P1-6, P1-8 | **PASS** | `1.289s` | Tải `MainScene.unity`, khởi chạy ở `PrimitiveGreybox`, xác minh `IGameReadModel`/`IGameCommandBus`, đặt nhà, chuyển nóng `PrimitiveGreybox <-> ProceduralLowPoly`, chạy 15 khung hình với **0** lỗi runtime. |
| 24 | `MainScene_Phase2WidgetsTradeSaveSlotsAndMinimapRunWithoutErrors` | P2-4..P2-9 | **PASS** | `0.985s` | Xác minh `GetSaveSlots()` trả đủ AutoSave (`-1`) + 5 slot thủ công (`0..4`); roundtrip `SaveToSlot(4, "QA Smoke Slot") -> LoadFromSlot(4) -> DeleteSaveSlot(4)` sạch sẽ; kiểm thử `FocusCameraAtWorld(120f, 120f)` & `ApplyUserSettings(new UserSettingsData())`; đặt `BuffaloBarn` + `RiverTradeDock`, cập bến Thương Thuyền (`ForceDockMerchantBoat`), bật đèn hoa đăng tối lễ hội (`FestivalHappinessBoost = 60f`, `TimeOfDay = 19.5f`), giao dịch qua `ExecuteTradeOffer(0)`, và chạy 10+ khung hình PlayMode thực tế với **0 `LogType.Error` / `LogType.Exception` / `LogType.Assert`**. |

---

## 4. Danh Sách Lỗi (Bug Log)

### Danh sách lỗi Production đang mở (Open Bugs)
- **Không có lỗi nào được phát hiện (`0` P0, `0` P1, `0` P2).**
- Toàn bộ 3 bước batchmode đạt kết quả PASS ngay lần chạy đầu tiên với 0 cảnh báo biên dịch (`warning CS`) và 0 lỗi shader.

---

## 5. Đề Xuất Nghiệm Thu Gửi `pm-coordinator`

Toàn bộ hạng mục Phase 2 (`P2-1` đến `P2-9`) đã vượt qua đầy đủ 3 tầng kiểm chứng trên Unity 6 (`6000.0.84f1`) URP:
- `BatchSetupProject`: **PASS** (`Exit 0`, `0` error, `0` warning, `0` shader error).
- EditMode Tests: **`22 / 22 PASS`** (bao gồm Stress Test 200 dân 3 năm với tốc độ trung bình **`0.348 ms/tick`**, Chuồng Trâu, Bến Thương Thuyền, Bùn lầy & Hoa đăng, Save/Load v2 + tương thích v1, và Visuals Greybox/LowPoly).
- PlayMode Tests: **`2 / 2 PASS`** trên `MainScene.unity` thực tế (xác minh 5 Save Slots + AutoSave, Minimap camera focus, Settings, Thương thuyền, Trâu, Đèn hoa đăng, và toàn bộ Widget Phase 2 với **0** lỗi runtime).

**Đề xuất:** Đủ điều kiện nghiệm thu Phase 2 (`P2-10`) và sẵn sàng bước vào Phase 3 (Đóng băng Gameplay & Nghiệm thu 25 tiêu chí Acceptance Checklist).


---

# Phụ Lục Kiểm Thử Phase 3 — Đóng Băng Gameplay & Nghiệm Thu 25 Tiêu Chí (`P3-1` & `P3-2`)

> **Người lập báo cáo:** `qa-tester`
> **Giai đoạn kiểm thử:** Phase 3 — Gameplay Lock (`P3-1`, `P3-2`)
> **Engine:** Unity 6 (`6000.0.84f1`) URP `17.0.4`
> **Tài liệu nghiệm thu chính thức:** [`Docs/QA_SIGN_OFF.md`](QA_SIGN_OFF.md) (Ma trận đầy đủ 25/25 tiêu chí)
> **Kết luận tổng thể:** **PASS (100% — 33/33 Automated Tests PASS, 25/25 Acceptance Criteria PASS, 0 Errors, 0 Warnings, 0 Open Bugs)**

---

## 1. Tóm Tắt 3 Bước Kiểm Chứng Tự Động Phase 3 (Unity 6 Batchmode)

| # | Bước kiểm chứng | Lệnh / Phạm vi | Exit Code | Kết quả | Thời lượng | Log & Kết quả XML |
| :-: | :--- | :--- | :-: | :--- | :-: | :--- |
| **1** | **Compile C# + Shader & Scene Gen** | `WhereKingdomsGrowSetup.BatchSetupProject` | `0` | **PASS** — 0 `error CS`, 0 `warning CS`, 0 `Shader error`, 0 `Exception` | `51s` | `Logs/phase3_setup.log` |
| **2** | **EditMode Suite (Full Regression + P3 Acceptance)** | `WhereKingdomsGrow.Tests` (EditMode) | `0` | **PASS — 30 / 30 PASS** (`0` failed, `0` skipped, log sạch) | `40.459s` (test) | `Logs/phase3_editmode.xml`, `Logs/phase3_editmode.log` |
| **3** | **PlayMode Scene Smoke Tests (`MainScene.unity`)** | `WhereKingdomsGrow.PlayModeTests` (PlayMode) | `0` | **PASS — 3 / 3 PASS** (`0` failed, `0` skipped, 0 runtime error, log sạch) | `3.065s` (test) | `Logs/phase3_playmode.xml`, `Logs/phase3_playmode.log` |

### Chỉ Số Hiệu Năng & Kiểm Toán Log Phase 3
- **200 Dân Làng (`StressTest_200Villagers_ThreeFullYears_FastTicksAndStableState`):** **`0.351 ms/tick`** (`14.03 ms / 40 ticks`, nhanh hơn **11.4 lần** ngân sách `< 4.0 ms/tick`).
- `Logs/phase3_setup.log`: **CLEAN (0 matches)** — `[WKG] BatchSetupProject completed successfully!`
- `Logs/phase3_editmode.log`: **CLEAN (0 matches)**
- `Logs/phase3_playmode.log`: **CLEAN (0 matches)**

---

## 2. Kết Quả Chi Tiết Các Bài Test Mới Phase 3

### 2.1. EditMode — `Assets/Scripts/Tests/EditMode/Phase3AcceptanceTests.cs` (`8 / 8 PASS`)

| # | Test Case | Kết quả | Thời lượng | Nội dung xác minh |
| :-: | :--- | :---: | :-: | :--- |
| 1 | `A01_MultiSeedGeneration_ThreeDistinctSeedsProduceValidPlayableValleys` | **PASS** | `0.122s` | Kiểm chứng 3 Seed (`2026`, `4242`, `99999`): bãi khai hoang khô ráo quanh Bếp Lửa, sông/ao có nước, `>= 60` cụm tài nguyên đủ 5 loại, 6 dân hợp lệ trong biên, khác biệt giữa 3 seed và lặp lại deterministic tuyệt đối. |
| 2 | `A02_All25BuildingsCatalogAndLocalization_CompleteValidAndBuildable` | **PASS** | `0.009s` | Duyệt đủ 25 `BuildingType` (tên & mô tả Tiếng Việt, `FootprintRadius >= 1.5f`, `WorkSecondsRequired > 0`, `BuildCosts`, `BuildableInMenu == true`, hiện đủ trong `GetBuildableByCategory`) + 100% Tiếng Việt cho `ResourceType` (13), `BuildingCategory`, `JobType`, `Season`, `WeatherType`, `VillageTier`, `VillagerState`. |
| 3 | `A03_PlacementRules_WaterEdgeBridgeSlopeOverlapAndTierLocks` | **PASS** | `0.018s` | Kiểm chứng khóa cấp bậc `VillageTier`, quy tắc ven nước cho `FishingDock`/`RiverTradeDock`, quy tắc bắc qua sông cho `WoodenBridge`, chặn xây dưới nước/chồng lấn/độ dốc `> 0.58f`. |
| 4 | `A04_DemolishBuilding_RefundsMaterialsProtectsLastCampfireAndCleansReferences` | **PASS** | `0.020s` | Bảo vệ Bếp Lửa cuối cùng; phá `ThatchHut`, `RicePaddy`, `BuffaloBarn`, `WoodenBridge` hoàn ~40% vật liệu, mở khóa ô lưới / xóa `Bridges[,]`, giải phóng cư dân/công nhân, xóa trâu thuộc chuồng bị phá và xóa sạch `AssignedFarmId` khi phá Ruộng Lúa. |
| 5 | `A05_All13ResourcesAndClosedProductionChains_ProduceAndTrackStats` | **PASS** | `0.179s` | Chạy chu kỳ sản xuất cho toàn bộ 11 xưởng + thu hoạch `RicePaddy`, xác minh đủ 13 `ResourceType` tăng trong `Inventory` và ghi nhận đầy đủ sản xuất/tiêu thụ trong `sim.Stats`. |
| 6 | `A06_VillageTierProgression_AllFourTiersAndSeasonalEvents` | **PASS** | `0.020s` | Thăng cấp mượt `PioneerCamp -> SmallHamlet -> AncientVillage -> ProsperousTown` (đòi hỏi `CommunalHouse`), và kiểm chứng Chấp nhận / Từ chối 3 sự kiện `MerchantVisit`, `HarvestFestival`, `MigrantArrival`. |
| 7 | `A07_LightDefense_NonDestructiveGuarantee_PalisadeGateSlowAndMilitiaAutoStandDown` | **PASS** | `0.026s` | Xác minh `BambooPalisade` & `VillageGate` (`IsPalisade == true`) đều làm chậm kẻ xâm nhập; tấn công kéo dài không bao giờ phá nhà hay kéo `Integrity < 70f`; Dân binh chỉ triệu tập người trưởng thành (tuyệt đối không trẻ em/người già), đánh đuổi mối đe dọa và tự thu quân. |
| 8 | `A08_AllThreeRenderModes_BuildAll25BuildingsWithinFootprintTolerance` | **PASS** | `1.976s` | Kiểm toán 3 chế độ (`PrimitiveGreybox`, `ProceduralLowPoly`, `BlenderCustomAssets`) trên đủ 25 công trình (Stage 0/1/2 + Ghost), Dân làng (Nam/Nữ), Trâu, Thương thuyền, Hoa đăng, 5 cụm tài nguyên, 2 mối đe dọa, Mũi tên: 0 null, mesh/material hợp lệ, đáy `bounds.min.y` đúng chuẩn (kể cả cọc sông) và kích thước XZ trong ngưỡng footprint. |

### 2.2. PlayMode — `Assets/Scripts/Tests/PlayMode/MainSceneSmokeTests.cs` (Test thứ 3: `PASS`)

| # | Test Case | Kết quả | Thời lượng | Nội dung xác minh |
| :-: | :--- | :---: | :-: | :--- |
| 3 | `MainScene_Phase3UiWidgetsAllRenderModesAndModalExclusivityRunCleanly` | **PASS** | `0.986s` | Tải `MainScene.unity`, xác minh `WKG_HUD_Canvas` + `TopBar`, `BottomDock`, `BuildRow`, `StarterChecklist`, `MiniMapPanel`, `WelcomeOverlay`; bấm tuần tự cả 5 nút modal trên `TopBar` xác minh đóng/mở độc quyền 100%; xoay vòng nóng đủ 3 `VisualRenderMode` (`Greybox -> LowPoly -> Blender -> Greybox`); chọn dân & bật/tắt Follow Camera; xây `WoodenBridge`, `VillageGate`, `BuffaloBarn`, `RiverTradeDock` ở `ProsperousTown` và chạy 15 khung hình với **0 `LogType.Error` / `LogType.Exception` / `LogType.Assert`**. |

*(Ghi chú kỹ thuật QA: Trong lần chạy PlayMode đầu tiên, `Transform.Find("Btn_Lưu / Tải")` trả về `null` do Unity hiểu ký tự `/` là dấu phân tách đường dẫn hierarchy. Đã cập nhật helper `FindDirectChild` trong `MainSceneSmokeTests.cs` — không chạm mã nguồn production — và chạy lại đạt `3/3 PASS`, `PLAYMODE_LOG_CLEAN`.)*

---

## 3. Danh Sách Lỗi Phase 3 & Kết Luận Nghiệm Thu

- **Lỗi Production đang mở:** **0 P0, 0 P1, 0 P2.**
- **Kết luận:** **PHASE 3 GAMEPLAY LOCKED — ĐẠT NGHIỆM THU 25/25 TIÊU CHÍ.** Toàn bộ chi tiết ký duyệt đã được xuất tại `Docs/QA_SIGN_OFF.md`, sẵn sàng để `pm-coordinator` chốt `P3-3` (`Docs/BLENDER_ASSET_SPEC.md`) và mở Phase 4 (Blender 3D Art Swap).


---

# Phụ Lục Kiểm Thử Phase 4 — Tích Hợp Mô Hình 3D Blender & Đánh Bóng URP (`P4-1` .. `P4-5`)

> **Người lập báo cáo:** `qa-tester`
> **Giai đoạn kiểm thử:** Phase 4 — Blender Asset Pipeline, Animator Bridge, URP Volume/VFX & Thumbnail Baker (`P4-1` .. `P4-5`)
> **Engine:** Unity 6 (`6000.0.84f1`) URP `17.0.4`
> **Kết luận tổng thể:** **PASS (100% — 39/39 Automated Tests PASS, 0 Errors, 0 Warnings, 0 Shader Errors, 0 Open Bugs)**

---

## 1. Tóm Tắt 3 Bước Kiểm Chứng Tự Động Phase 4 (Unity 6 Batchmode)

| # | Bước kiểm chứng | Lệnh / Phạm vi | Exit Code | Kết quả | Thời lượng | Log & Kết quả XML |
| :-: | :--- | :--- | :-: | :--- | :-: | :--- |
| **1** | **Compile C# + Shaders, Scene Gen & Thumbnail Bake** | `WhereKingdomsGrowSetup.BatchSetupProject` | `0` | **PASS** — `0` `error CS`, `0` `warning CS`, `0` `Shader error`, `0` `Exception`; 5 thư mục `Assets/Art/Blender/*` đã tạo; **25/25** icon PNG được nướng tại `Assets/Resources/Thumbnails/Icon_*.png` | `21.2s` | `Logs/phase4_setup.log` |
| **2** | **EditMode Suite (Full Regression + P4 Blender Asset Audit)** | `WhereKingdomsGrow.Tests` (EditMode) | `0` | **PASS — 35 / 35 PASS** (`0` failed, `0` skipped, log sạch) | `35.980s` (test) / `53.6s` (wall) | `Logs/phase4_editmode.xml`, `Logs/phase4_editmode.log` |
| **3** | **PlayMode Scene Smoke Tests (`MainScene.unity`)** | `WhereKingdomsGrow.PlayModeTests` (PlayMode) | `0` | **PASS — 4 / 4 PASS** (`0` failed, `0` skipped, `0` runtime errors, log sạch) | `2.478s` (test) / `22.3s` (wall) | `Logs/phase4_playmode.xml`, `Logs/phase4_playmode.log` |

### Chỉ Số Hiệu Năng, Tài Nguyên & Kiểm Toán Log Phase 4
- **200 Dân Làng (`StressTest_200Villagers_ThreeFullYears_FastTicksAndStableState`):** **`0.245 ms/tick`** (`9.78 ms / 40 ticks`, nhanh hơn **16.3 lần** so với ngân sách `< 4.0 ms/tick` — giữ vững hiệu năng ≥ 60 FPS với 200+ dân làng).
- **Cấu trúc thư mục Blender (`Assets/Art/Blender/`):** `Buildings`, `Characters`, `Environment`, `Props`, `Textures` — **5/5 tồn tại hợp lệ**.
- **Biểu tượng 2D (`Assets/Resources/Thumbnails/Icon_*.png`):** **25/25** tệp PNG hợp lệ (`3,713` – `7,449` bytes/tệp, nạp `Sprite` `>= 64x64` qua `Resources.Load` & `IGameReadModel.GetBuildingIcon`).
- **Dọn dẹp tài nguyên tạm sau kiểm thử:** `Assets/TempBlenderAuditTest` đã được xóa sạch (`Exists == False`).
- **Kiểm toán Log** (`error CS|warning CS|Shader error|Compilation failed|Aborting batchmode|Exception:|NullReferenceException|MissingReferenceException|Assertion failed`):
  - `Logs/phase4_setup.log`: **CLEAN (0 matches)** — `[WKG] BatchSetupProject completed successfully!`
  - `Logs/phase4_editmode.log`: **CLEAN (0 matches)**
  - `Logs/phase4_playmode.log`: **CLEAN (0 matches)**

---

## 2. Kết Quả Chi Tiết Các Bài Test Mới Phase 4 (`P4-5`)

### 2.1. EditMode — `Assets/Scripts/Tests/EditMode/BlenderAssetAuditTests.cs` (`5 / 5 PASS`)

| # | Test Case | Task phủ | Kết quả | Thời lượng | Nội dung xác minh |
| :-: | :--- | :---: | :---: | :-: | :--- |
| 1 | `P4_01_BlenderAssetBinder_ScaffoldsFoldersAndBindsSyntheticPrefabsToRegistry` | P4-1, P4-2, P4-5 | **PASS** | `1.180s` | Xác minh `BlenderAssetBinder.EnsureBlenderFolders()` tạo đủ 5 thư mục `Assets/Art/Blender/*`; dựng 7 prefab tổng hợp đúng chuẩn `Docs/BLENDER_ASSET_SPEC.md` (`BLD_ThatchHut_Stage2/1`, `CHR_Villager_Male`, `CHR_Buffalo`, `ENV_BambooGrove`, `PRP_TradeBoat`, `PRP_RiverLantern`), gọi `BindFromFolder(...)` kiểm chứng `BoundBuildings >= 1`, `BoundCharacters >= 2`, `BoundNodes >= 1`, `BoundProps >= 2`, gắn đầy đủ slot trong `VisualRegistrySO`, gắn tự động `VillagerAnimatorBridge` cho nhân vật/trâu, `AuditVisualRegistry` trả về **0 lỗi**, và dọn sạch `Assets/TempBlenderAuditTest` trong `finally`. |
| 2 | `P4_02_ProjectVisualRegistry_PassesAssetAuditWithZeroErrors` | P4-1, P4-5 | **PASS** | `0.001s` | Nạp trực tiếp `Assets/Resources/VisualRegistry.asset`, chạy `BlenderAssetBinder.AuditVisualRegistry(registry)` và xác nhận **0** vấn đề `IsError == true`. |
| 3 | `P4_03_VillagerAnimatorBridge_SafelySyncsWithAndWithoutAnimatorAndSockets` | P4-2, P4-5 | **PASS** | `0.005s` | Tạo GameObject với đủ 3 socket (`Socket_Carry`, `Socket_Weapon`, `Socket_Cargo`), xác minh `InitializeSockets()` nhận diện chính xác cả 3 socket, gọi `SyncVillagerState(...)` trên toàn bộ `VillagerState` + `SyncBuffaloState(...)` ở cả hai trường hợp không có `Animator` và có `Animator` rỗng (không controller) — **0 exception, 0 lỗi, 0 cảnh báo Animator**. |
| 4 | `P4_04_CozyVfxController_ConfiguresUrpVolumeBloomAndChimneySmokeCleanly` | P4-3, P4-5 | **PASS** | `0.020s` | Khởi tạo `CozyVfxController.Initialize()`, xác minh `GlobalVolume != null` với `VolumeProfile` chứa đủ `Bloom`, `Tonemapping`, `ColorAdjustments`, `Vignette`; chạy `SyncAtmosphere` qua Xuân/Thu/Đông (ngày & tối), bật/tắt `EffectsEnabled`, và xác minh `AttachChimneySmoke(...)` tạo `ParticleSystem` + `ParticleSystemRenderer` hợp lệ cho cả ống khói lẫn bếp lửa. |
| 5 | `P4_05_ThumbnailBaker_GeneratesAll25BuildingSpritesCleanly` | P4-4, P4-5 | **PASS** | `0.199s` | Xác minh `ThumbnailBaker.BakeAllBuildingThumbnails()` trả về đúng `25` và `Resources.Load<Sprite>("Thumbnails/Icon_<Type>")` nạp được `Sprite` hợp lệ (`>= 64×64`) cho toàn bộ 25 `BuildingType`. |

### 2.2. PlayMode — `Assets/Scripts/Tests/PlayMode/MainSceneSmokeTests.cs` (Test thứ 4: `PASS`)

| # | Test Case | Task phủ | Kết quả | Thời lượng | Nội dung xác minh |
| :-: | :--- | :---: | :---: | :-: | :--- |
| 4 | `MainScene_Phase4PostProcessingIconsSmokeVfxAndAnimatorBridgeRunCleanly` | P4-1..P4-5 | **PASS** | `0.456s` | Tải `MainScene.unity` (build index 0), khởi chạy làng hòa bình (`showWelcome: false`), chạy 5 frame: xác minh `Camera.main` có `UniversalAdditionalCameraData` với `renderPostProcessing == true`; `CozyVfxController` hoạt động cùng `GlobalVolume` & `Bloom`; `IGameReadModel.GetBuildingIcon(bt)` trả `Sprite` hợp lệ cho **đủ 25 `BuildingType`**; chuyển nóng sang `ProceduralLowPoly` và `BlenderCustomAssets` lúc buổi tối (`19.5f`) kích hoạt khói bếp lửa VFX (`ParticleSystem`) & đèn lồng ấm, chạy 10+ khung hình PlayMode thực tế với **0 `LogType.Error` / `LogType.Exception` / `LogType.Assert`**. |

### 2.3. Tổng Hợp Toàn Bộ Regression Suite (`39 / 39 PASS`)
- `BlenderAssetAuditTests` (Phase 4): **5 / 5 PASS**
- `Phase3AcceptanceTests` (Phase 3): **8 / 8 PASS**
- `StressTests` (Phase 2): **6 / 6 PASS**
- `SoakAndBalanceTests` (Phase 1): **4 / 4 PASS**
- `WorldSimulationTests` (Baseline & Phase 0): **12 / 12 PASS**
- `MainSceneSmokeTests` (PlayMode Phases 1–4): **4 / 4 PASS**

---

## 3. Danh Sách Lỗi Phase 4 & Kết Luận Nghiệm Thu

- **Lỗi Production đang mở:** **0 P0, 0 P1, 0 P2.**
- **Kết luận:** **PHASE 4 ĐẠT NGHIỆM THU 100% (`39 / 39` TESTS PASS, `0` WARNINGS, `0` ERRORS).** Hệ thống auto-bind Blender 3D, `VillagerAnimatorBridge`, URP Post-Processing (`Bloom`/`Tonemapping`/`ColorAdjustments`/`Vignette`), khói bếp VFX, 25 biểu tượng công trình và UI giấy dó đã hoạt động đồng bộ, không hồi quy bất kỳ tính năng nào từ Phase 0–3, sẵn sàng bước vào Phase 5 (Âm thanh dân gian & Đóng gói PC Windows x64).



---

# Phụ Lục Kiểm Thử Phase 5 — Âm Thanh Dân Gian & Đóng Gói Phát Hành PC Windows x64 (`P5-1` .. `P5-2`)

> **Người lập báo cáo:** `qa-tester`
> **Giai đoạn kiểm thử:** Phase 5 — Nhạc nền dân gian 4 mùa + Lễ hội, Chống strip Shader URP, Đóng gói Standalone Windows x64 (`Builds/Windows/WhereKingdomsGrow.exe`) & Smoke Launch `.exe` thực tế (`P5-1`, `P5-2`)
> **Engine:** Unity 6 (`6000.0.84f1`) URP `17.0.4`
> **Kết luận tổng thể:** **PASS (100% — 5/5 Release Gates PASS, 42/42 Automated Tests PASS, Windows x64 `.exe` Built & Smoke-Verified, 0 Errors, 0 Warnings, 0 Open Bugs)**

---

## 1. Tóm Tắt 5 Cổng Kiểm Chứng Phát Hành (Unity 6 Batchmode & Standalone `.exe`)

| Gate | Hạng mục kiểm chứng | Lệnh / Phạm vi | Exit Code | Kết quả | Thời lượng | Log & Kết quả |
| :-: | :--- | :--- | :-: | :--- | :-: | :--- |
| **1** | **Compile C# + Shaders, Scene Gen & Material Protection** | `WhereKingdomsGrowSetup.BatchSetupProject` | `0` | **PASS** — `0` `error CS`, `0` `warning CS`, `0` `Shader error`, `0` `Exception`; **5/5** `.mat` chống strip shader đã tạo tại `Assets/Resources/Materials/` | `18.23s` | `Logs/phase5_setup.log` |
| **2** | **EditMode Suite (Full Regression + P5 Release Verification)** | `WhereKingdomsGrow.Tests` (EditMode) | `0` | **PASS — 38 / 38 PASS** (`0` failed, `0` skipped, log sạch) | `37.375s` (test) / `54.62s` (wall) | `Logs/phase5_editmode.xml`, `Logs/phase5_editmode.log` |
| **3** | **PlayMode Scene Smoke Tests (`MainScene.unity`)** | `WhereKingdomsGrow.PlayModeTests` (PlayMode) | `0` | **PASS — 4 / 4 PASS** (`0` failed, `0` skipped, `0` runtime errors, log sạch) | `4.347s` (test) / `24.32s` (wall) | `Logs/phase5_playmode.xml`, `Logs/phase5_playmode.log` |
| **4** | **Build Standalone Windows x64 (`.exe`)** | `ReleaseBuilder.BatchBuildWindows64` | `0` | **PASS** — `BuildResult.Succeeded`, `totalErrors=0`, `0` `Shader error`/`warning CS`; xuất `Builds/Windows/WhereKingdomsGrow.exe` (`0.641 MB`), tổng thư mục `94.78 MB` (`167` tệp) | `101.2s` (build) / `115.32s` (wall) | `Logs/phase5_build_win64.log` |
| **5** | **Smoke Launch `.exe` Thực Tế (6s + Mở rộng 10s)** | `WhereKingdomsGrow.exe -batchmode -nographics` | `0` (sống mượt, dừng chủ động) | **PASS** — Khởi động nạp toàn bộ assembly (`0.118s` warm / `4.457s` cold), tải `MainScene.unity` (`UnloadTime: 0.402ms`), chạy ổn định qua mốc `6s` và `10s` (`HasExited == False`), kết thúc sạch bằng `Kill()`, **0** `Exception` / `Shader error` / `Unloadable` / `Crash` | `6s` + `10s` | `Logs/phase5_exe_smoke.log` |

### Kiểm Chứng Tài Nguyên Bản Build Windows x64 & Chống Strip Shader
- **5 vật liệu URP chống strip trong `Assets/Resources/Materials/`:**
  - `WKG_StylizedVertexLit.mat` (`895` bytes)
  - `WKG_StylizedWater.mat` (`981` bytes)
  - `WKG_TerrainDesirePath.mat` (`1,477` bytes)
  - `WKG_UrpLit.mat` (`3,689` bytes)
  - `WKG_UrpParticlesUnlit.mat` (`2,456` bytes)
- **Gói phát hành Windows x64 (`Builds/Windows/`):**
  - Tệp thực thi chính: `Builds/Windows/WhereKingdomsGrow.exe` — **`671,744 bytes` (`0.641 MB`)**
  - Tổng dung lượng thư mục `Builds/Windows/`: **`99,389,137 bytes` (`94.78 MB`, `167` tệp)** (Unity BuildReport `totalSize`: `99,203,401 bytes` / `94.61 MB`)
  - Thành phần kèm theo hợp lệ: `WhereKingdomsGrow_Data/`, `MonoBleedingEdge/`, `D3D12/`, `UnityPlayer.dll` (`34,436,016` bytes), `UnityCrashHandler64.exe` (`1,655,208` bytes).
- **Kiểm toán Log toàn diện (5/5 tệp log CLEAN — `0` matches):**
  - `Logs/phase5_setup.log`: **CLEAN (0 issues)** — `[WKG] BatchSetupProject completed successfully!`
  - `Logs/phase5_editmode.log`: **CLEAN (0 issues)**
  - `Logs/phase5_playmode.log`: **CLEAN (0 issues)**
  - `Logs/phase5_build_win64.log`: **CLEAN (0 issues)** — `[WKG] BatchBuildWindows64 succeeded: Builds/Windows/WhereKingdomsGrow.exe`
  - `Logs/phase5_exe_smoke.log`: **CLEAN (0 issues)** — 24 dòng log sạch, không có `Exception`, `NullReferenceException`, `MissingReferenceException`, `Shader error`, `Unloadable`, hay crash.

---

## 2. Kết Quả Chi Tiết Bộ Test Mới Phase 5 (`P5-2`)

### 2.1. EditMode — `Assets/Scripts/Tests/EditMode/ReleaseVerificationTests.cs` (`3 / 3 PASS`)

| # | Test Case | Task phủ | Kết quả | Thời lượng | Nội dung xác minh |
| :-: | :--- | :---: | :---: | :-: | :--- |
| 1 | `P5_01_SeasonalFolkMusic_SynthesizesAllFourSeasonsAndFestivalLoopsCleanly` | P5-1, P5-2 | **PASS** | `1.374s` | Khởi tạo `AmbientAudioController.Initialize(null)`, duyệt đủ 4 mùa (`Spring`, `Summer`, `Autumn`, `Winter`, `isFestival = false`) + Lễ hội (`Autumn`, `isFestival = true`): xác nhận `CurrentMusicClip != null`, độ dài `>= 4.0s`, **5 clip hoàn toàn phân biệt**, trích mẫu PCM qua `AudioClip.GetData` đạt `0` NaN/Infinity, biên độ đỉnh `> 0.01f` (có âm thanh rõ) và `<= 1.0f` (không clipping), dọn dẹp GameObject sạch trong `finally`. |
| 2 | `P5_02_BuildShadersIncluded_AllFiveRequiredMaterialsExistWithValidShaders` | P5-1, P5-2 | **PASS** | `0.008s` | Gọi `ReleaseBuilder.EnsureBuildShadersIncluded()` trả về đúng `5`; nạp cả 5 vật liệu qua `Resources.Load<Material>("Materials/<Name>")` (`WKG_StylizedVertexLit`, `WKG_TerrainDesirePath`, `WKG_StylizedWater`, `WKG_UrpLit`, `WKG_UrpParticlesUnlit`), mỗi vật liệu có `shader != null` và `ShaderUtil.ShaderHasError(mat.shader) == false`. |
| 3 | `P5_03_BuildSettings_MainSceneIsEnabledAtIndexZero_AndAudioLibraryValid` | P5-1, P5-2 | **PASS** | `0.001s` | Xác nhận `EditorBuildSettings.scenes.Length >= 1`, `scenes[0].enabled == true`, `scenes[0].path == "Assets/Scenes/MainScene.unity"`; `Assets/Resources/AudioLibrary.asset` nạp hợp lệ (`AudioLibrarySO != null`); cả `IGameCommandBus` và `GameBootstrap` đều có phương thức công khai `QuitGame()`. |

### 2.2. Tổng Hợp Toàn Bộ Regression Suite Phát Hành (`42 / 42 PASS`)
- `ReleaseVerificationTests` (Phase 5 — EditMode): **3 / 3 PASS**
- `BlenderAssetAuditTests` (Phase 4 — EditMode): **5 / 5 PASS**
- `Phase3AcceptanceTests` (Phase 3 — EditMode): **8 / 8 PASS**
- `StressTests` (Phase 2 — EditMode): **6 / 6 PASS**
- `SoakAndBalanceTests` (Phase 1 — EditMode): **4 / 4 PASS**
- `WorldSimulationTests` (Baseline & Phase 0 — EditMode): **12 / 12 PASS**
- `MainSceneSmokeTests` (Phases 1–4 — PlayMode): **4 / 4 PASS**

---

## 3. Danh Sách Lỗi Phase 5 & Kết Luận Nghiệm Thu Phát Hành

- **Lỗi Production đang mở:** **0 P0, 0 P1, 0 P2.**
- **Kết luận QA Release Sign-Off:** **PHASE 5 ĐẠT NGHIỆM THU PHÁT HÀNH 100% (`5/5` RELEASE GATES PASS, `42/42` AUTOMATED TESTS PASS, `0` ERRORS, `0` WARNINGS).** Bản dựng Windows x64 Standalone `Builds/Windows/WhereKingdomsGrow.exe` đã biên dịch thành công, chống strip đầy đủ 5 shader URP, vượt qua smoke launch thực tế không lỗi, sẵn sàng để `pm-coordinator` hoàn tất `P5-3` (`Docs/RELEASE_NOTES.md`) và bàn giao phát hành.
