# Changelog

Định dạng [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), version theo [Semantic Versioning](https://semver.org/).

## [Unreleased]

- Generator đăng ký BootStep không còn tự chèn assembly attribute linker, tránh trùng khi nhiều RiseOn generator cùng chạy trong một assembly.
- Consumers do not need to declare `AlwaysLinkAssembly`; remove any temporary consumer declaration after upgrading to this version.

## [4.0.1] - 2026-12-09

- Dev dùng theme control chung của Utils cho toàn bộ control con trong view giả lập, kể cả thanh cuộn khi nội dung tràn.

## [4.0.0] - 2026-12-08

### Sửa lỗi

- Dev rời trang với profile thêm, xóa hoặc đổi tên chưa Apply đều nhận xác nhận Apply keys and callers / Discard key edits. Discard phục hồi tên và thành viên đã Apply; profile đã xóa trở lại với lịch mặc định, lịch của profile còn giữ nguyên. Profile mới đang được default/scene tham chiếu phải bỏ gán trước khi Discard; scripts và bindings không bị sửa.


### Thay đổi

- Dev dùng Utils 6.0.0 để Preview/Refactor profile chỉ phân tích assembly liên quan, bao gồm các nhánh conditional. Mapping giữ nguyên khi nạp lại scene đầu và từ chối mapping mâu thuẫn trong cùng phiên.

- Dev cấu hình lịch boot theo profile của Bootstrapper 4.0.0; pack khai mặc định qua `CreateDefaults()` và giữ cấu hình nghiệp vụ riêng.
- Consumer nhận lỗi rõ khi chờ trước kích hoạt hoặc khi profile tắt step; dependency RiseOn khớp các version đã kiểm trong sandbox local.
- Dev dùng Auto mặc định (scene chưa gán dùng Default) hoặc `BootSdk.Start(BootProfileId)`; mỗi phiên app chỉ có một `BootRun`, cùng profile trả lại run đó, khác profile báo lỗi.
- Editor có profile, bảng scene GUID, sinh key có kiểu, Preview/Refactor/Revert qua CodeRename và validator từng profile.
- Build bake GUID sang actual build index vào bản scene đầu; source scene/settings không bị sửa. Generator giữ đúng singleton của SDK cả khi facade trả kiểu BootStep cơ sở.

## [3.1.0] - 2026-12-07

### Thay đổi

- Tác giả bước bàn giao gameplay dùng `BootDeclaration.RequiresBlockingSteps()` để graph tự đợi mọi step đang bật và không Background; dev xem dependency Required trên settings, sửa vòng phụ thuộc hoặc handoff Background trước khi chạy. API bổ sung không đổi contract step hiện có.

## [3.0.1] - 2026-12-07

### Fixed

- Dev cài Bootstrapper từ registry có thể import và dùng `BootLoading.prefab` trong project Unity sạch; prefab giữ newline cuối đúng định dạng YAML.


## [3.0.0] - 2026-12-06

### Changed

- Dev dùng duy nhất `RiseOn.Scene.SceneSdk` cho scene API và cặp Boot Load/Activate; Bootstrapper chỉ điều phối, giữ nguyên contract BootStep/BootDeclaration/BootContext/BootResult.
- Dev tạo settings bằng một nút tại `Assets/RiseOn/Bootstrapper/Resources/RiseOnBootstrapperSettings.asset`; tool không mở native save picker và không di chuyển asset cũ.
- Dev build Android/iOS/desktop/WebGL qua cùng validator cấu hình, không có chặn theo target. Native decision dialog vẫn dành cho Android/iOS; desktop/WebGL dùng Decision View Prefab khi cần hỏi người chơi.
- Dev cài Utils tối thiểu 5.1.1, khớp phiên bản được kiểm cùng đợt.
- Dev chạy loading mẫu và custom Decision View trên Windows theo app theme, không gọi bridge mobile. Tác giả cả hai loại view override `ReadTheme()` để cung cấp theme riêng; `null` giữ nguyên giao diện prefab trên macOS/Linux/WebGL. Dev chỉ đọc `IsDark` khi view có nguồn theme; lỗi đọc OS vẫn được báo.

### Nâng cấp (breaking)

- Dev bỏ `RiseOn.Bootstrapper.SceneSdk`, cài Scene và dùng `RiseOn.Scene.SceneSdk.Boot.Load` / `.Activate` cho predecessor. Dev cấu hình loading/đích/LoadingSceneBinding/BootLoadingExit trong owner Scene trên trang Bootstrapper; không còn scene settings, Loading View Prefab hoặc Play from boot scene của Bootstrapper.
- Dev đặt BootLoadingView prefab trực tiếp trong loading scene nếu cần tiến độ; Scene quản lý việc rời loading. Dev dùng Play Mode Start Scene của Unity khi muốn ép play từ loading.
- Dev chuyển settings cũ từ `Assets/Resources/RiseOnBootstrapperSettings.asset` sang đường dẫn chuẩn bằng Project window, giữ `.meta`; tool không tự chuyển. Tác giả pack tiếp tục dùng nguyên contract BootStep.

## [2.0.0] - 2026-12-05

### Changed

- Dev chọn Decision View Prefab kế thừa BootDecisionView + UIDocument thay type/factory catalog; pack quản lý instance, PanelSettings riêng, revision và cancellation qua contract IBootDecisionWindow hiện có.
- Người chơi tiếp tục dùng native dialog mặc định. Editor dùng UI Toolkit, theo skin đang dùng; bỏ EventSystem tự tạo và Dark native preview lưu trên máy. Android dialog và loading mẫu theo light/dark OS.
- Dev chọn Loading View Prefab hoặc giữ loading scene tự vẽ bằng uGUI. Decision sorting order mặc định 32760, loading 10000; cả hai sửa được trong settings.

### Fixed

- Người chơi iOS nhận dialog revision mới sau khi UIKit đóng dialog cũ; hủy request đang chờ hoặc owner cũ không chọn action và không đóng nhầm revision mới.
- Dev đọc nhãn Startup có dấu rút gọn và tooltip đầy đủ khi trang settings hẹp; các scene/prefab picker và sorting order vẫn sửa được.

### Nâng cấp từ 1.x (breaking)

- Dev thay class window thuần C# bằng component kế thừa BootDecisionView, giữ ShowAsync(BootDecisionRequest, CancellationToken); thêm UIDocument/UXML/USS/PanelSettings trên prefab root đang bật và gán Decision View Prefab trong Project Settings > RiseOn > Bootstrapper. Để trống để tiếp tục dùng Native. Field window cũ và BootCatalog.RegisterWindow đã bỏ; generator không đăng ký IBootDecisionWindow nữa.
- Dev chuyển theme view riêng sang class boot-light/boot-dark hoặc override ApplyTheme(bool), không thêm Canvas/EventSystem vào decision prefab. Theme Editor luôn theo skin; khóa EditorPrefs DarkDialogs cũ không còn được đọc.
- Dev kiểm Loading sorting order 10000 khi đang có BootLoadingView trong scene. Chỉ dùng một cách: gán Loading View Prefab hoặc đặt view trong scene. Bỏ BootLoadingTheme nếu view riêng sở hữu màu mỹ thuật. Package thêm dependency module UI Toolkit và dùng Utils 4.2.0 đã phát hành trên registry RiseOn.


## [1.0.0] - 2026-12-04

### Added

- Phiên boot theo ứng dụng, bước có kiểu, graph, outcome, readiness, PlayerLoop, recovery và timeline.
- Generator đăng ký trực tiếp, DLL analyzer và lệnh build/CI kiểm source parity.
- Trang Bootstrapper, validator, menu tạo bước, Native dialog và giả lập Game view.
- Loading prefab, bước scene/shader/Addressables và harness test dùng lại cho pack.

### Fixed

- Cửa sổ Native giả lập giữ input qua các revision của nhóm lỗi, dọn input sau cửa sổ cuối và giữ nguyên EventSystem do scene sở hữu.
- Thanh tiến độ prefab hiển thị đúng lượng fill; nhóm lỗi cập nhật revision và recovery cho mọi lỗi cùng gốc.
- Undo/Redo làm mới plan/validation; nút lỗi dẫn tới field, asset hoặc Build Profile; báo cáo có timeline chung và chi tiết từng attempt.
- Bộ test chạy với cả project chưa có settings và project đã có settings; tránh callback Reset sai kiểu khi tạo settings tạm.
