# Loading UI

[Về tổng quan](../../README.md)

Dev kéo BootLoading.prefab vào loading hoặc gắn BootLoadingView lên UI riêng; gán Image Filled, Stage/Percent Text và CanvasGroup. Setup Editor nhận các child này. Game sở hữu art/EventSystem. Prefab có raycast barrier toàn màn, sorting order 0.

View chỉ ghi field khi giá trị đổi, đọc Snapshot theo Version và smooth bar mỗi frame. Visual không vượt target; Retry hạ bar theo target. Stage bất định ẩn %. Text xoay theo active clock, dừng khi modal/app nền. Waiting/error dùng trạng thái rõ. Không fake creep hay minimum loading.

Activation đợi gameplay qua frame render đầu, fade loading views .2 giây bằng LitMotion rồi gỡ loading. Đóng view riêng không hủy boot. Game dùng input khác uGUI phải giữ barrier tương ứng.
