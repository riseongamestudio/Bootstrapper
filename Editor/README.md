# Cấu hình profile

Dev mở Project Settings > RiseOn > Bootstrapper, tạo settings để lưu. Profiles chọn profile đang sửa; danh sách step từ generator chỉ đọc. Dev chỉnh lịch bằng Undo/deferred save trên Bootstrapper asset. Thao tác sửa tạo asset chuẩn nếu chưa có; mở trang chỉ đọc và không ghi file. Scene profiles giữ scene GUID và profile; Bind active scene không đổi scene đang mở. Build bake GUID sang index trong bản scene đầu; source scene/settings không bị ghi. Issues dẫn tới trường lỗi; Apply profile keys sinh API.

Dev đổi tên key dùng Preview renames rồi Refactor callers and apply keys. CodeRename sửa symbol đã preview và code/mapping trong một giao dịch; preview lỗi thời bị chặn. Revert last keys and callers chỉ phục hồi lần Apply gần nhất khi mọi file còn nguyên sau Apply; Undo settings riêng. Xóa profile có binding/caller bị chặn.

Tác giả pack viết IBootStepEditor để vẽ nghiệp vụ riêng; Draw phải dùng Undo/deferred save của asset pack đó. Lịch không ghi vào owner pack. Editor simulation Normal/Failure/Slow là cấu hình thử cục bộ; report ghi nguồn giả lập.
