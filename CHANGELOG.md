# Changelog

Định dạng [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), version theo [Semantic Versioning](https://semver.org/).

## [Unreleased]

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
