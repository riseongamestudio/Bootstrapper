# Changelog

Định dạng [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), version theo [Semantic Versioning](https://semver.org/).

## [Unreleased]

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