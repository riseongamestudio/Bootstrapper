# Loading UI

[Về tổng quan](../../README.md)

Dev chọn Loading View Prefab trong Project Settings > RiseOn > Bootstrapper để pack tạo view trong loading scene đã cấu hình. Để trống nếu game đặt BootLoading.prefab hoặc BootLoadingView trong scene; không dùng đồng thời hai cách. Pack giữ một instance qua retry và hủy theo loading scene sau fade khi gameplay sẵn sàng. Chạy thẳng gameplay không tạo loading view.

Tác giả view dùng uGUI vì loading chỉ vẽ, gán Image Filled, Stage/Percent Text và CanvasGroup; Setup Editor nhận child. BootLoadingView lấy Canvas sorting order từ settings (mặc định 10000). Prefab mẫu có BootLoadingTheme theo light/dark OS hoặc skin Editor, cập nhật khi đổi; game bỏ component theme khi tự sở hữu mỹ thuật. Prefab có raycast barrier, không có EventSystem; game cấu hình input khi cần raycast uGUI.

View chỉ ghi field khi giá trị đổi, đọc Snapshot theo Version và smooth bar mỗi frame. Visual không vượt target; Retry hạ bar theo target. Stage bất định ẩn %. Text xoay theo active clock, dừng khi modal/app nền. Waiting/error dùng trạng thái rõ. Không fake creep hay minimum loading.

Activation đợi gameplay qua frame render đầu, fade loading views .2 giây bằng LitMotion rồi gỡ loading. Đóng view riêng không hủy boot. Game dùng input khác uGUI phải giữ barrier tương ứng.