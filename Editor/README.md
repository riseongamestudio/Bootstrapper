# Settings và extension

[Về tổng quan](../README.md)

Dev mở RiseOn > Bootstrapper > Settings để chọn Decision View Prefab và sorting order, chặn/nền, predecessor, weight/text/action. Required chỉ đọc. Sửa có Undo và DeferredSave trên owner. Use measured active time as weights dùng mẫu Succeeded active hợp lệ; thiếu mẫu giữ weight và báo Console.

Tác giả pack viết IBootStepEditor trong assembly Editor tham chiếu Boot Editor để vẽ trường riêng. Generator dựng editor accessible và đăng ký catalog. Draw ghi Undo/deferred save trực tiếp SettingsOwner.

Dev tạo bước bằng Assets > Create > RiseOn > Boot Step, menu tạo hai script riêng cho bước và settings, để Unity lưu đúng tham chiếu ScriptableObject. Dev tạo asset settings trong Resources và bổ sung công việc thật; bước mẫu báo NotImplementedException cho tới khi được hiện thực. Validator chặn build với dependency chain. Tool không sửa Build Profile hay asset pack khác; Scene sở hữu scene settings và cung cấp editor riêng trên trang này.

Trang owner mở đúng bước bằng `BootSettingsNavigation.Open(OwnerSdk.Boot)` từ assembly Editor tham chiếu `RiseOn.Bootstrapper.Editor`. Nút lỗi mở đúng field trong Bootstrapper, chọn asset cần sửa hoặc mở Build Profiles đang hiệu lực.

Dev đọc Latest run trên cùng trục thời gian để thấy các bước song song; mỗi attempt có tên, chặn/nền, start/end, wall/active/queue/player wait, outcome, nguồn dữ liệu và chi tiết lỗi/root group.