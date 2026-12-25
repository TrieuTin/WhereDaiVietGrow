# Sổ Tay Kiểm Thử & QA Playbook (`qa-tester`)

> **Chủ sở hữu:** `qa-tester` (Agent Chuyên Kiểm Thử)
> **Nguyên tắc:** Không sửa code production trong `Core/` hay `Runtime/`. Mọi lỗi phát hiện phải kèm bước tái hiện (hoặc unit test fail) và ghi nhận vào `Docs/QA_REPORT.md` để `pm-coordinator` giao cho `code-architect` hoặc `ui-designer`.

---

## 1. Bộ Test Hiện Có (Baseline 10/10 PASS)

File: `Assets/Scripts/Tests/EditMode/WorldSimulationTests.cs`
1. `NewVillage_InitializesCampfireSixVillagersAndDeterministicSeed` — Xác minh sinh Seed nhất quán, 6 dân khởi đầu, Bếp Lửa & Nhà Tranh.
2. `DesirePaths_FootstepsWearGrassAndIncreaseMovementSpeed` — Bước chân tạo lối mòn tăng tốc di chuyển, nâng cấp Đường Gạch nhanh hơn nữa.
3. `ConstructionStages_LaborersHaulMaterialsAndCompleteBuilding` — Thợ xây tự khuân gỗ/tre & dựng Nhà Tranh hoàn thiện từ Stage 0 -> 2.
4. `ThatchHut_UpgradesToTileHouse_AtAncientVillageTier` — Nâng cấp Nhà Tranh lên Nhà Gỗ Mái Ngói (6 chỗ ở).
5. `RicePaddy_GrowsInSpringSummerAndRestsInWinter` — Lúa lớn Xuân/Hạ, nghỉ Đông & hồi phục độ phì nhiêu đất.
6. `VillagerDailyRoutine_SocializesAtEveningAndSleepsAtNight` — Tụ tập buổi tối (`18:00+`) và đi ngủ ban đêm (`22:15+`).
7. `VillageTierProgression_AdvancesFromPioneerCampToSmallHamlet` — Thăng cấp `Trại Khai Hoang -> Xóm Nhỏ`.
8. `OptionalLightDefense_PeacefulClearsThreats_WatchtowerFiresArrows` — Chòi Canh bắn tên tự động; bật Hòa Bình xóa sạch mối đe dọa.
9. `SaveAndLoad_JsonRoundtripPreservesVillageStateAndDesirePaths` — Save/Load JSON giữ nguyên dân, nhà, kho, lối mòn cỏ & đường gạch.
10. `CustomUrpShadersAndAllProceduralVietnameseModels_CompileAndBuildCleanly` — 3 Shader URP 0 lỗi & 21 model + dân làng sinh mesh hợp lệ.

---

## 2. Lệnh Chạy Kiểm Thử Tự Động Trên Unity 6 (`6000.0.84f1`)

### Chạy toàn bộ EditMode Tests
```powershell
$p = Start-Process -FilePath "C:\Users\Dolphin\Desktop\New folder\6000.0.84f1\Editor\Unity.exe" `
  -ArgumentList @("-batchmode","-nographics","-projectPath","d:\WhereKingdomsGrow",
                  "-runTests","-testPlatform","EditMode","-testFilter","WhereKingdomsGrow.Tests",
                  "-testResults","d:\WhereKingdomsGrow\Logs\test_editmode.xml",
                  "-logFile","d:\WhereKingdomsGrow\Logs\test_editmode.log") -Wait -PassThru
Write-Output "EDITMODE_EXIT=$($p.ExitCode)"
[xml]$x = Get-Content "d:\WhereKingdomsGrow\Logs\test_editmode.xml"
$x.'test-run' | Select-Object result, total, passed, failed, duration
```

### Chạy PlayMode Tests *(từ Phase 1)*
```powershell
$p = Start-Process -FilePath "C:\Users\Dolphin\Desktop\New folder\6000.0.84f1\Editor\Unity.exe" `
  -ArgumentList @("-batchmode","-projectPath","d:\WhereKingdomsGrow",
                  "-runTests","-testPlatform","PlayMode","-testFilter","WhereKingdomsGrow.PlayModeTests",
                  "-testResults","d:\WhereKingdomsGrow\Logs\test_playmode.xml",
                  "-logFile","d:\WhereKingdomsGrow\Logs\test_playmode.log") -Wait -PassThru
Write-Output "PLAYMODE_EXIT=$($p.ExitCode)"
```

---

## 3. Chiến Lược Test Theo Từng Phase

- **Phase 0:** Thêm test xác minh `GreyboxModelFactory` dựng đủ 21 công trình, chuyển nóng `PrimitiveGreybox <-> ProceduralLowPoly` không sinh memory leak / null reference, và `GameBootstrap` đáp ứng đầy đủ `IGameReadModel` / `IGameCommandBus`.
- **Phase 1 (Soak Test 1 Năm):** Chạy mô phỏng liên tục 12 ngày (`4` mùa) với 1 làng đầy đủ cơ bản -> kiểm tra 0 NaN, không có dân làng bị kẹt vô hạn ngoài bản đồ, Cầu Gỗ dẫn đường qua sông đúng.
- **Phase 2 (Stress Test 200 Dân):** Khởi tạo 200 dân làng + 40 công trình -> đo `Stopwatch` trung bình mỗi `Sim.Tick(0.05f)` phải `< 4.0ms`, Save/Load 5 slot không mất dữ liệu Trâu / Thương thuyền / Cầu.
- **Phase 3 (Gameplay Lock — 25 Tiêu Chí Nghiệm Thu):**
  - [ ] Tạo làng mới với 3 Seed khác nhau không lỗi địa hình/kẹt sông.
  - [ ] Đặt, xoay (`R`), căn lưới (`Shift`), hủy (`ESC`) cho toàn bộ công trình.
  - [ ] Bến Đánh Cá chỉ đặt được sát nước; Ruộng Lúa bật overlay độ phì nhiêu.
  - [ ] Thợ xây khuân đủ vật liệu và dựng qua đủ 3 giai đoạn `0 -> 1 -> 2`.
  - [ ] Nâng cấp Nhà Tranh -> Nhà Ngói hoạt động đúng ở cấp Làng Cổ.
  - [ ] Lối mòn cỏ hiện rõ giữa Nhà <-> Giếng <-> Bếp Lửa <-> Ruộng và đường gạch tăng tốc rõ rệt.
  - [ ] Dân làng sống đúng nhịp 24h (làm -> tụ tập tối -> ngủ), mặc áo ấm mùa Đông, cầm nông cụ khi có.
  - [ ] Chế độ Hòa Bình 100% yên bình; Phòng thủ nhẹ có cảnh báo, Chòi Canh bắn tên, Dân binh ra giữ làng rồi tự về làm ruộng.
  - [ ] Toàn bộ nút UI Tiếng Việt không vỡ chữ, không mất dấu, không đè nhau ở `1920×1080` và `1280×720`.
  - [ ] Lưu và Tải lại đúng mọi trạng thái (bao gồm cả mùa, giờ, công trình đang xây dở, lối mòn).
- **Phase 4 (Blender Asset Audit):** Viết EditMode test tự duyệt toàn bộ Prefab trong `VisualRegistry.asset`, kiểm tra:
  - Không có `MeshFilter.sharedMesh == null` hoặc missing material (màu hồng).
  - Điểm đáy bounding box `bounds.min.y` nằm trong khoảng `[-0.15m, +0.15m]` (không lơ lửng/lún sâu).
  - Bán kính chiếm chỗ XZ không vượt quá `FootprintRadius * 1.15f`.

---

## 4. Mẫu Báo Cáo Lỗi Chuẩn (Ghi vào `Docs/QA_REPORT.md`)

```markdown
### [BUG-001] Tiêu đề lỗi ngắn gọn
- **Mức độ:** P0 (Crash/Block) | P1 (Sai gameplay) | P2 (UI/Thẩm mỹ)
- **Phân công đề xuất:** `code-architect` | `ui-designer`
- **Phase / Task liên quan:** P1-2
- **Bước tái hiện:**
  1. Khởi tạo làng với Seed `2026`.
  2. ...
- **Kết quả mong đợi:** ...
- **Kết quả thực tế / Stack trace:** ...
- **Test tự động đi kèm:** `WorldSimulationTests.<TestName>`
```
