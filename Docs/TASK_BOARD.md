# Bảng Theo Dõi Tiến Độ Dự Án (TASK BOARD)

> **Chủ sở hữu:** `pm-coordinator` (Agent Quản Lý Tiến Độ)
> **Quy ước trạng thái:** `Todo` | `In Progress` | `In QA` | `Blocked` | `Done`
> **Chế độ hiển thị mặc định cho Phase 0–3:** `PrimitiveGreybox` (Chuyển sang mô hình 3D Blender ở Phase 4)

---

## Tổng Quan Tiến Độ Các Giai Đoạn

| Phase | Tên giai đoạn | Trạng thái | Mục tiêu hoàn thành |
| :--- | :--- | :--- | :--- |
| **Baseline** | Khởi tạo Unity 6 URP & Prototype nền tảng | `Done` | 27 script C#, 3 URP shader, `MainScene.unity`, 10/10 EditMode tests PASS |
| **Phase 0** | Nền tảng song song (Contracts + Greybox Mode) | `Done` | Tách `IGameReadModel`/`IGameCommandBus`, dựng `GreyboxModelFactory` (`12/12` test PASS) |
| **Phase 1** | Vòng lặp cốt lõi & Chia nhỏ UI thành Widgets | `Done` | Pathfinding tối ưu, Cầu Gỗ, Cổng Làng, Thế hệ gia đình, UI modular, 17/17 EditMode + PlayMode PASS |
| **Phase 2** | Chiều sâu đời sống & Nội dung mở rộng (Greybox) | `Done` | Trâu cày/kéo ×3, Thương thuyền, Bùn lầy/Hoa đăng, 6 UI Widget mới, 5 Save Slots, 24/24 PASS (`0.348ms/tick` với 200 dân) |
| **Phase 3** | Đóng băng Gameplay & QA Sign-Off | `Done` | **25/25 tiêu chí PASS, 33/33 test PASS, 0 bug mở**, đã xuất `Docs/BLENDER_ASSET_SPEC.md` |
| **Phase 4** | Tích hợp Mô hình 3D Blender & Đánh bóng URP | `Done` | `BlenderAssetBinder`, `VillagerAnimatorBridge`, URP Bloom/VFX Khói, `ThumbnailBaker` (25 PNG), UI Giấy Dó, **39/39 PASS** |
| **Phase 5** | Âm thanh dân gian & Đóng gói bản Build PC | `Done` | Nhạc ngũ cung 4 mùa + Lễ hội, `Builds/Windows/WhereKingdomsGrow.exe` (`94.78 MB`), **42/42 PASS + `.exe` Smoke PASS** |

---

## Phase 0 — Nền Tảng Chạy Song Song & Chế Độ Hình Thể Cơ Bản

| ID | Task | Agent | Trạng thái | Phụ thuộc | Thư mục / Tệp mục tiêu | Tiêu chí hoàn thành (DoD) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **P0-1** | Thiết lập tài liệu luật, kiến trúc & bảng tiến độ | `pm-coordinator` | `Done` | — | `Agent.md`, `ARCHITECTURE.md`, `Docs/*` | 4 Agent đọc hiểu và tuân thủ ranh giới thư mục. |
| **P0-2** | Tạo hợp đồng giao tiếp `IGameReadModel` & `IGameCommandBus` | `pm-coordinator` / `code-architect` | `Done` | P0-1 | `Assets/Scripts/Runtime/Contracts/IGameContracts.cs` | Biên dịch sạch, không còn coupling trực tiếp UI -> Bootstrap. |
| **P0-3** | Thêm `VisualRenderMode` & tạo `GreyboxModelFactory.cs` | `code-architect` | `Done` | P0-2 | `VisualRegistrySO.cs`, `GreyboxModelFactory.cs`, `VietnameseModelFactory.cs` | Chuyển đổi nóng `PrimitiveGreybox <-> ProceduralLowPoly <-> BlenderCustomAssets`. |
| **P0-4** | Chuyển `VietnameseHudController` dùng `Contracts` + nút đổi RenderMode | `ui-designer` | `Done` | P0-2, P0-3 | `Assets/Scripts/Runtime/UI/VietnameseHudController.cs` | UI hoạt động đầy đủ qua `IGameReadModel`/`IGameCommandBus`. |
| **P0-5** | Viết EditMode test cho Greybox Factory & chuyển RenderMode | `qa-tester` | `Done` | P0-3, P0-4 | `Assets/Scripts/Tests/EditMode/WorldSimulationTests.cs` | `12/12` test PASS trên Unity 6 batchmode, 0 warning. |

---

## Phase 1 — Vòng Lặp Cốt Lõi & Chia Module UI (4 Agents Song Song)

| ID | Task | Agent | Trạng thái | Phụ thuộc | Thư mục / Tệp mục tiêu | Tiêu chí hoàn thành (DoD) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **P1-1** | Time-sliced A* Pathfinding Queue cho 200+ dân làng | `code-architect` | `Done` | P0-5 | `Core/Model/WorldGrid.cs`, `Core/Systems/VillagerAISystem.cs` | Không có spike khung hình khi 100+ dân cùng tìm đường. |
| **P1-2** | Thêm **Cầu Gỗ (`WoodenBridge`)** qua sông & **Cổng Làng (`VillageGate`)** | `code-architect` | `Done` | P1-1 | `Core/Model/Enums.cs`, `BuildingCatalog.cs`, `EconomyAndBuildSystem.cs`, `GreyboxModelFactory.cs` | Đặt được cầu nối 2 bờ nước; dân đi qua cầu bình thường. |
| **P1-3** | Hệ thống Gia đình sâu: sinh con, lớn lên (14 tuổi), nghỉ hưu (>60 tuổi) | `code-architect` | `Done` | P0-5 | `Core/Model/VillagerEntity.cs`, `ProgressionAndEventSystem.cs`, `VillagerAISystem.cs` | Ghi nhận sinh con & người già ngồi sân đình/quán trà trong LifeLog. |
| **P1-4** | Cân bằng số liệu kinh tế 4 mùa (mùa Đông năm 1 không chết đói vô lý) | `code-architect` | `Done` | P0-5 | `Core/Model/BuildingCatalog.cs`, `EconomyAndBuildSystem.cs` | Làng phát triển mượt từ 6 -> 30 dân trong 1 năm mô phỏng. |
| **P1-5** | Tách `VietnameseHudController` thành 7 Widget độc lập | `ui-designer` | `Done` | P0-5 | `Assets/Scripts/Runtime/UI/Widgets/*` | Mỗi widget < 200 dòng, dễ bảo trì, không lỗi layout 16:9 / 16:10. |
| **P1-6** | Thêm Tooltip chi tiết công trình & Checklist 5 bước khởi đầu | `ui-designer` | `Done` | P1-5 | `Assets/Scripts/Runtime/UI/Widgets/TooltipWidget.cs`, `ChecklistWidget.cs` | Hover hiển thị đủ đầu vào/đầu ra, checklist tự đánh dấu khi hoàn thành. |
| **P1-7** | Viết Soak Test tự động chạy liên tục 1 năm (4 mùa / 12 ngày) | `qa-tester` | `Done` | P1-3, P1-4 | `Assets/Scripts/Tests/EditMode/SoakAndBalanceTests.cs` | 0 Exception, 0 NaN, dân số & hạnh phúc ổn định suốt 4 mùa. |
| **P1-8** | Viết PlayMode Smoke Test kiểm tra `MainScene.unity` thực tế | `qa-tester` | `Done` | P1-5 | `Assets/Scripts/Tests/PlayMode/MainSceneSmokeTests.cs` | Boot scene ở chế độ Greybox, đặt nhà, chạy 5s không có LogError. |
| **P1-9** | Rà soát, gộp nhánh và nghiệm thu Phase 1 | `pm-coordinator` | `Done` | P1-7, P1-8 | `Docs/TASK_BOARD.md`, `Docs/QA_REPORT.md` | Toàn bộ Phase 1 đạt `Done` (`17/17` tests PASS). |

---

## Phase 2 — Chiều Sâu Đời Sống & Nội Dung Mở Rộng (Greybox Mode)

| ID | Task | Agent | Trạng thái | Phụ thuộc | Thư mục / Tệp mục tiêu | Tiêu chí hoàn thành (DoD) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **P2-1** | Chuồng Trâu (`BuffaloBarn`): trâu cày ruộng (+35%) & kéo gỗ (×3) | `code-architect` | `Done` | P1-9 | `Core/Systems/*`, `GreyboxModelFactory.cs` | Trâu đi ra ruộng/kho, cộng thưởng sản lượng kiểm chứng qua test. |
| **P2-2** | Bến Thương Thuyền (`RiverTradeDock`) & Chợ Phiên giao dịch chủ động | `code-architect` | `Done` | P1-9 | `Core/Systems/TradeSystem.cs` | Thuyền buôn ghé định kỳ, cho phép mua/bán nhiều mặt hàng. |
| **P2-3** | Thời tiết bùn lầy khi mưa & Lễ hội thả đèn hoa đăng trên sông | `code-architect` | `Done` | P1-9 | `WorldGrid.cs`, `DayNightLightingController.cs` | Đất thường chậm 15% khi mưa, Đường Gạch miễn nhiễm; hoa đăng trôi sông. |
| **P2-4** | Hệ thống 5 Save Slots + Auto-Save mỗi đầu mùa + `SaveVersion` | `code-architect` | `Done` | P1-9 | `WorldSimulation.cs`, `GameBootstrap.cs` | Lưu/tải từng slot kèm metadata (Tên làng, Năm, Mùa, Dân số). |
| **P2-5** | Widget **Sổ Cư Dân** (lọc theo nghề/nhà/tâm trạng + nút Follow) | `ui-designer` | `Done` | P1-9 | `Runtime/UI/Widgets/VillagerDirectoryWidget.cs` | Click tên dân nhảy camera & mở Inspector ngay. |
| **P2-6** | Widget **Bản đồ nhỏ (Minimap)** hiển thị Desire Paths & mối đe dọa | `ui-designer` | `Done` | P1-9 | `Runtime/UI/Widgets/MiniMapWidget.cs` | Click lên Minimap dịch chuyển camera chính xác. |
| **P2-7** | Widget **Bảng Chợ Phiên** & **Thống kê sản xuất/tiêu thụ 4 mùa** | `ui-designer` | `Done` | P2-2 | `Runtime/UI/Widgets/TradeModalWidget.cs`, `EconomyStatsWidget.cs` | Hiển thị chênh lệch thu/chi lương thực, củi, gỗ theo mùa. |
| **P2-8** | Widget **Quản lý 5 Save Slots** & **Cài đặt (Âm thanh/Camera/RenderMode)** | `ui-designer` | `Done` | P2-4 | `Runtime/UI/Widgets/SaveLoadModalWidget.cs`, `SettingsModalWidget.cs` | Lưu/xóa/tải từng slot mượt mà, lưu tùy chọn bằng `PlayerPrefs`. |
| **P2-9** | Stress Test 200 dân làng (3 năm / 12 mùa) + Test Save/Load đầy đủ | `qa-tester` | `Done` | P2-1..P2-8 | `Assets/Scripts/Tests/EditMode/StressTests.cs` | Tick 200 dân `0.348ms` (< `4ms`), toàn bộ dữ liệu v2 sống sót qua Save/Load. |
| **P2-10** | Nghiệm thu Phase 2 | `pm-coordinator` | `Done` | P2-9 | `Docs/TASK_BOARD.md`, `Docs/QA_REPORT.md` | Toàn bộ Phase 2 đạt `Done` (`24/24` tests PASS). |

---

## Phase 3 — Đóng Băng Gameplay & Nghiệm Thu Greybox

| ID | Task | Agent | Trạng thái | Phụ thuộc | Đầu ra |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **P3-1** | Chạy trọn bộ 25 tiêu chí Acceptance Checklist trên bản Greybox | `qa-tester` | `Done` | P2-10 | `Docs/QA_SIGN_OFF.md` (`25/25` PASS, `33/33` tests PASS) |
| **P3-2** | Sửa 100% lỗi P0/P1, đóng băng `FootprintRadius` & điểm Socket | `code-architect`, `ui-designer` | `Done` | P3-1 | 0 lỗi P0/P1, 0 warning, toàn bộ 25 footprint khớp spec |
| **P3-3** | Chốt kích thước & quy chuẩn cuối cho đội vẽ Blender | `pm-coordinator` | `Done` | P3-2 | `Docs/BLENDER_ASSET_SPEC.md` (FROZEN) |

---

## Phase 4 — Tích Hợp Mô Hình 3D Blender & Đánh Bóng

| ID | Task | Agent | Trạng thái | Phụ thuộc | Thư mục / Tệp mục tiêu |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **P4-1** | Công cụ Editor `BlenderAssetBinder.cs` (tự quét `.fbx` -> Prefab -> `VisualRegistry.asset`) | `code-architect` | `Done` | P3-3 | `Assets/Scripts/Editor/BlenderAssetBinder.cs` |
| **P4-2** | Kết nối `Animator` nhân vật Blender + `CarrySocket` + `WeaponSocket` | `code-architect` | `Done` | P4-1 | `Runtime/Visuals/VillagerAnimatorBridge.cs` |
| **P4-3** | Tinh chỉnh URP Volume Profile (Bloom đèn lồng, Color Grading, khói bếp VFX) | `code-architect` | `Done` | P4-1 | `Runtime/Visuals/CozyVfxController.cs` |
| **P4-4** | Thumbnail Baker chụp icon 2D từ model Blender + đánh bóng khung UI giấy dó | `ui-designer`, `code-architect` | `Done` | P4-1 | `Runtime/UI/**`, `Editor/ThumbnailBaker.cs`, `Resources/Thumbnails/*` |
| **P4-5** | Kiểm thử toàn bộ Prefab Blender (pivot, collider, kích thước, FPS ≥ 60 với 200 dân) | `qa-tester` | `Done` | P4-1..P4-4 | `Assets/Scripts/Tests/EditMode/BlenderAssetAuditTests.cs` (`39/39` PASS) |

---

## Phase 5 — Âm Thanh & Đóng Gói Phát Hành

| ID | Task | Agent | Trạng thái | Phụ thuộc | Đầu ra |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **P5-1** | Nạp nhạc nền dân gian (4 mùa + Lễ hội) & chống strip Shader URP + `ReleaseBuilder.cs` | `code-architect`, `ui-designer` | `Done` | P4-5 | `AudioLibrarySO.cs`, `AmbientAudioController.cs`, `Editor/ReleaseBuilder.cs`, `WelcomeOverlayWidget.cs` |
| **P5-2** | Build Windows x64 Standalone & kiểm thử bản `.exe` thực tế + bộ test Release | `qa-tester` | `Done` | P5-1 | `Builds/Windows/WhereKingdomsGrow.exe`, `ReleaseVerificationTests.cs` (`42/42` PASS) |
| **P5-3** | Nghiệm thu phát hành, xuất `Docs/RELEASE_NOTES.md` & bàn giao | `pm-coordinator` | `Done` | P5-2 | `Docs/RELEASE_NOTES.md` & `walkthrough.md` |

---

## Contract Requests (Hàng Chờ Yêu Cầu Thay Đổi Interface)

*(Để trống — khi `ui-designer` hoặc `code-architect` cần thêm phương thức vào `IGameReadModel` / `IGameCommandBus`, ghi yêu cầu vào bảng bên dưới để `pm-coordinator` duyệt)*

| Ngày | Người yêu cầu | Interface | Mô tả đề xuất | Trạng thái |
| :--- | :--- | :--- | :--- | :--- |
| — | — | — | — | — |
