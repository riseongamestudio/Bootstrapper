# Loading UI

[Về tổng quan](../../README.md)

Dev đặt BootLoading.prefab hoặc BootLoadingView trực tiếp trong loading scene để hiển thị tiến độ Boot. Scene sở hữu Load/Activate và vòng đời loading scene; Bootstrapper không tạo loading view hoặc giữ cấu hình scene.

Tác giả view dùng uGUI vì loading chỉ vẽ, gán Image Filled, Stage/Percent Text và CanvasGroup; Setup Editor nhận child. BootLoadingView lấy Canvas sorting order từ settings (mặc định 10000). Prefab mẫu có BootLoadingTheme theo Android/iOS, Windows app theme hoặc skin Editor, cập nhật khi đổi. Trên macOS/Linux/WebGL, component giữ nguyên màu prefab; tác giả kế thừa và override `ReadTheme()` trả `true`/`false` khi có nguồn theme riêng, hoặc `null` để tự sở hữu màu. Game bỏ component theme khi tự sở hữu mỹ thuật. Prefab có raycast barrier, không có EventSystem; game cấu hình input khi cần raycast uGUI.

View chỉ ghi field khi giá trị đổi, đọc Snapshot theo Version và smooth bar mỗi frame. Visual không vượt target; Retry hạ bar theo target. Stage bất định ẩn %. Text xoay theo active clock, dừng khi modal/app nền. Waiting/error dùng trạng thái rõ. Không fake creep hay minimum loading.

Dev cấu hình LoadingSceneBinding và BootLoadingExit của Scene để rời loading sau readiness; BootLoadingView không tự kích hoạt hoặc gỡ scene. Đóng view riêng không hủy boot. Game dùng input khác uGUI phải giữ barrier tương ứng.