# Agent Operating Manual — Where Kingdoms Grow (Làng Cổ Việt Nam)

> **Đọc file này ĐẦU TIÊN trước khi chỉnh sửa bất kỳ tệp nào trong dự án.**
> File này định nghĩa luật kỹ thuật, ranh giới sở hữu thư mục cho đội hình 4 Agent chạy song song (`/teamwork` hoặc `/swarm`), và quy trình kiểm chứng bắt buộc trên **Unity 6 (`6000.0.84f1`) URP**.

---

## 1. Tóm Tắt Dự Án Trong 30 Giây

- **Thể loại & Tầm nhìn:** Cozy Medieval City-Builder mô phỏng đời sống dân làng lấy cảm hứng từ *Where Kingdoms Grow*, chuyển hóa sang bối cảnh **Làng cổ Việt Nam xưa** (nhà tranh -> nhà gỗ mái ngói, cây đa – giếng nước – sân đình, lũy tre, ruộng lúa nước 4 mùa, dân làng đội nón lá, đèn lồng buổi tối).
- **Trọng tâm lối chơi:** Xây làng thư giãn là chính + **Phòng thủ nhẹ tùy chọn** (bật/tắt Chế độ Hòa Bình bất cứ lúc nào; cướp/sói không bao giờ phá hủy vĩnh viễn công trình).
- **Engine & Render Pipeline:** Unity 6 **`6000.0.84f1`** + **Universal Render Pipeline (URP 17.0.4)** + C#.
- **Chiến lược phát triển 2 chặng:**
  1. **Phase 0 – Phase 3 (Greybox-First):** Dùng **hình thể nguyên thủy cơ bản (`PrimitiveGreybox`)** cho mọi tính năng mới để phát triển và kiểm thử gameplay cực nhanh.
  2. **Phase 4 (Blender 3D Art Swap):** Sau khi QA nghiệm thu 100% gameplay, thay mô hình 3D vẽ bằng Blender (`.fbx`) thông qua `Assets/Resources/VisualRegistry.asset` **mà không sửa logic gameplay hay UI**.
- **Tài liệu liên quan cần đọc theo vai trò:**
  - Kiến trúc & bản đồ mã nguồn: `ARCHITECTURE.md`
  - Bảng phân công & tiến độ task: `Docs/TASK_BOARD.md`
  - Quy chuẩn Greybox & Blender 3D: `Docs/BLENDER_ART_GUIDE.md`
  - Sổ tay kiểm thử & tiêu chí QA: `Docs/QA_PLAYBOOK.md`

---

## 2. Đội Hình 4 Agents & Ma Trận Sở Hữu Thư Mục (BẮT BUỘC TUÂN THỦ)

Khi chạy song song nhiều Agent (khuyến nghị dùng `/teamwork` hoặc `/swarm` với workspace tách biệt), **mỗi Agent CHỈ được sửa các thư mục mình sở hữu** để triệt tiêu 100% xung đột file (merge conflict):

| Agent Role | Tên đề xuất | Thư mục sở hữu ĐỘC QUYỀN | CẤM sửa trực tiếp | Nhiệm vụ cốt lõi |
| :--- | :--- | :--- | :--- | :--- |
| **Quản lý tiến độ & Điều phối** | `pm-coordinator` | `Docs/TASK_BOARD.md`, `Docs/BLENDER_ASSET_SPEC.md`, `Agent.md`, `ARCHITECTURE.md`, `Assets/Scripts/Runtime/Contracts/**` | Không sửa nội bộ `Core/`, `Runtime/UI/`, `Runtime/Visuals/`, `Tests/`. | Chia task, giữ ổn định hợp đồng `IGameReadModel` / `IGameCommandBus`, rà soát & gộp nhánh sau khi QA xanh, báo cáo tiến độ cho chủ dự án. |
| **Chuyên Code Lõi & Hệ thống** | `code-architect` | `Assets/Scripts/Core/**`, `Assets/Scripts/Runtime/Controllers/**`, `Assets/Scripts/Runtime/Visuals/**`, `Assets/Scripts/Runtime/Profiles/**`, `Assets/Shaders/**`, `Assets/Scripts/Editor/**` | Không sửa `Assets/Scripts/Runtime/UI/**`, không sửa `Assets/Scripts/Tests/**` (trừ khi PM phê duyệt). | Viết toàn bộ mô phỏng Pure C#, AI dân làng, kinh tế 4 mùa, Desire Paths, `GreyboxModelFactory`, tối ưu hiệu năng, Save/Load, Shader URP, `BlenderAssetBinder`. |
| **Chuyên UI / UX** | `ui-designer` | `Assets/Scripts/Runtime/UI/**` | Không sửa `Assets/Scripts/Core/**`, `Runtime/Visuals/**`, `Shaders/**`, `Controllers/**`. | Xây dựng & tách modular toàn bộ giao diện Tiếng Việt (TopBar, BuildDock, Inspector, Sổ cư dân, Minimap, Chợ phiên, Save Slots, Tooltip, Cài đặt) chỉ đọc/ghi qua `Contracts`. |
| **Chuyên Kiểm thử & QA** | `qa-tester` | `Assets/Scripts/Tests/**`, `Docs/QA_REPORT.md`, `Docs/QA_SIGN_OFF.md` | Không tự ý sửa code production trong `Core/` hoặc `Runtime/`. | Viết EditMode/PlayMode tests, Soak Test 4–12 mùa, Stress Test 200+ dân làng, chạy Unity 6 `-batchmode -runTests`, lập danh sách lỗi tái hiện được cho `pm-coordinator`. |

### Quy tắc thay đổi Hợp đồng Giao tiếp (`Contracts`)
- Khi `ui-designer` cần thêm dữ liệu hoặc lệnh mới mà `IGameReadModel` / `IGameCommandBus` chưa có:
  1. `ui-designer` gửi yêu cầu rõ chữ ký phương thức cho `pm-coordinator` (hoặc ghi vào mục *Contract Requests* trong `Docs/TASK_BOARD.md`).
  2. `pm-coordinator` duyệt & cập nhật `Assets/Scripts/Runtime/Contracts/IGameContracts.cs`.
  3. `code-architect` triển khai phía `GameBootstrap` và `ui-designer` gọi từ phía UI song song nhau.

---

## 3. Luật Kỹ Thuật Cứng (Non-Negotiable Rules)

### 3.1. Kiến trúc Assembly & Tách lớp
1. **`WhereKingdomsGrow.Core` (`noEngineReferences: true`) KHÔNG BAO GIỜ được `using UnityEngine;`!**
   - Mọi logic mô phỏng (thời gian, thời tiết, địa hình, Desire Paths, tìm đường A*, dân làng, kinh tế, xây dựng, phòng thủ, sự kiện, Save/Load DTO) phải là **Pure C#** để đảm bảo tốc độ cao, deterministic theo Seed và chạy unit test trong tích tắc.
   - Dùng `Vec2f`, `System.Random`, `System.Math` thay cho `Vector2`, `UnityEngine.Random`, `Mathf`.
2. **Mọi hiển thị 3D phải đi qua `IVillageModelFactory` / `VisualRegistrySO`:**
   - Trong Phase 1–3, khi thêm công trình/nhân vật/tài nguyên mới, **chỉ cần thêm cấu hình hình khối vào `GreyboxModelFactory`** để test ngay — KHÔNG tốn thời gian vẽ mesh phức tạp trước khi gameplay được khóa ở Phase 3.
   - Không hard-code prefab trong `GameBootstrap`; mọi override model Blender đều nạp qua `Assets/Resources/VisualRegistry.asset`.
3. **KHÔNG chỉnh sửa tay file `.unity` Scene YAML:**
   - `Assets/Scenes/MainScene.unity` được sinh hoàn toàn bằng code thông qua `Assets/Scripts/Editor/WhereKingdomsGrowSetup.cs` (`BatchSetupProject`).
   - Nếu cần thay đổi thành phần trong Scene, hãy sửa `WhereKingdomsGrowSetup.cs` và chạy lại lệnh batchmode để sinh lại `MainScene.unity`.

### 3.2. Ngôn ngữ, Font & Trải nghiệm Cozy
4. **Ngôn ngữ hiển thị mặc định là Tiếng Việt có dấu chuẩn xác:**
   - Mọi chuỗi hiển thị (tên công trình, tài nguyên, nghề, trạng thái, thông báo) bắt buộc đi qua `Assets/Scripts/Core/Localization/ViLocalization.cs` (sẵn sàng mở rộng đa ngôn ngữ EN sau này).
   - UI dùng uGUI `Text` với dynamic OS font fallback (`Segoe UI`, `Tahoma`, `Arial`) để hiển thị sắc nét mọi dấu Tiếng Việt trên Windows mà không lỗi ô vuông.
5. **Tôn chỉ "Thư giãn & Nhẹ nhàng" (Cozy Guardrails):**
   - Dân làng không bao giờ chết đói/chết cóng đột ngột gây ức chế — nhu cầu thấp làm giảm Hạnh phúc & năng suất và hiện bong bóng cảnh báo trực quan.
   - Trong chế độ Phòng thủ nhẹ, thú dữ/cướp nhỏ luôn có **cảnh báo sớm**, chỉ lấy lượng nhỏ lương thực hoặc làm giảm nhẹ độ bền (`Integrity >= 70%`) tự sửa được — **tuyệt đối không phá hủy vĩnh viễn công trình của người chơi**.
   - Công tắc **Chế độ Hòa bình (`PeacefulMode`)** phải hoạt động tức thì ở mọi thời điểm.

### 3.3. Quy ước Unity 6 & Git
6. **File `.meta`:** Khi tạo file `.cs`/`.shader`/`.asset` mới, Unity batchmode sẽ tự sinh `.meta` — không tự xóa file `.meta` của asset đang tồn tại (sẽ làm mất GUID reference trong Scene/ScriptableObject!).
7. **Không dùng `System.Text.Json`:** Unity 6 mặc định dùng `UnityEngine.JsonUtility` với DTO `[Serializable]` có public fields/lists (`SimulationSaveData`).
8. **Input System:** `ProjectSettings.asset` đang bật `activeInputHandler: 2` (Both), hỗ trợ cả legacy `UnityEngine.Input` lẫn `Unity.InputSystem` và `StandaloneInputModule` cho uGUI.
9. **PowerShell Windows 5.1:** Khi chạy lệnh shell, không dùng `&&`/`||`, hãy dùng `;` và `Start-Process -Wait -PassThru` khi gọi `Unity.exe` (vì `Unity.exe` là GUI app, gọi trực tiếp sẽ không chờ exit code).

---

## 4. Lệnh Kiểm Chứng Bắt Buộc Trước Khi Đánh Dấu Task "Done"

Đường dẫn Unity 6 trên máy phát triển hiện tại:
`C:\Users\Dolphin\Desktop\New folder\6000.0.84f1\Editor\Unity.exe`

### Bước 1: Kiểm tra biên dịch C# + Shader & cập nhật `MainScene.unity`
```powershell
New-Item -ItemType Directory -Force -Path "d:\WhereKingdomsGrow\Logs" | Out-Null
$p = Start-Process -FilePath "C:\Users\Dolphin\Desktop\New folder\6000.0.84f1\Editor\Unity.exe" `
  -ArgumentList @("-batchmode","-nographics","-quit","-projectPath","d:\WhereKingdomsGrow",
                  "-executeMethod","WhereKingdomsGrow.Editor.WhereKingdomsGrowSetup.BatchSetupProject",
                  "-logFile","d:\WhereKingdomsGrow\Logs\setup_batch.log") -Wait -PassThru
Write-Output "UNITY_EXIT_CODE=$($p.ExitCode)"
Select-String -Path "d:\WhereKingdomsGrow\Logs\setup_batch.log" -Pattern "error CS|Shader error|Compilation failed|Aborting batchmode|warning CS"
```
**Yêu cầu đạt:** `UNITY_EXIT_CODE=0`, **0 `error CS`**, **0 `Shader error`**, **0 `warning CS`** trong code dự án.

### Bước 2: Chạy toàn bộ bộ kiểm thử tự động EditMode
```powershell
$p = Start-Process -FilePath "C:\Users\Dolphin\Desktop\New folder\6000.0.84f1\Editor\Unity.exe" `
  -ArgumentList @("-batchmode","-nographics","-projectPath","d:\WhereKingdomsGrow",
                  "-runTests","-testPlatform","EditMode","-testFilter","WhereKingdomsGrow.Tests",
                  "-testResults","d:\WhereKingdomsGrow\Logs\test_results.xml",
                  "-logFile","d:\WhereKingdomsGrow\Logs\test_run.log") -Wait -PassThru
Write-Output "TEST_EXIT_CODE=$($p.ExitCode)"
[xml]$x = Get-Content "d:\WhereKingdomsGrow\Logs\test_results.xml"
$tr = $x.'test-run'
Write-Output "RESULT=$($tr.result) TOTAL=$($tr.total) PASSED=$($tr.passed) FAILED=$($tr.failed)"
```
**Yêu cầu đạt:** `TEST_EXIT_CODE=0` và `FAILED=0`.

---

## 5. Quy Trình Phối Hợp Khi Làm Việc Theo Nhóm (`/teamwork`)

1. **Nhận Task:** Đọc `Docs/TASK_BOARD.md`, chọn đúng task thuộc vai trò của mình đã thỏa mãn điều kiện phụ thuộc (`Depends On`), chuyển trạng thái sang `In Progress`.
2. **Thực thi trong đúng thư mục sở hữu:** Không sửa file ngoài phạm vi. Nếu phát hiện lỗi ở module khác, báo `pm-coordinator` điều phối.
3. **Bàn giao QA:** Chạy 2 lệnh kiểm chứng ở Mục 4, ghi rõ file đã thay đổi và chuyển task sang `In QA`.
4. **Nghiệm thu:** `qa-tester` viết/chạy test tương ứng -> nếu có lỗi ghi vào `Docs/QA_REPORT.md` và trả về `In Progress`; nếu PASS toàn bộ thì `pm-coordinator` xác nhận chuyển sang `Done`.
