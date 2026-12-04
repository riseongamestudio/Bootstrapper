# Kiểm dialog iOS

Người bảo trì chạy trên macOS có Xcode và iOS Simulator:

```sh
python3 tools/acceptance~/iOS/run.py --work /absolute/path/outside/repo --device-type com.apple.CoreSimulator.SimDeviceType.iPhone-17-Pro --runtime com.apple.CoreSimulator.SimRuntime.iOS-26-5
```

Người bảo trì chọn device type/runtime đã cài bằng `xcrun simctl list`. Mỗi lượt dùng thư mục work mới; runner tạo và xóa simulator riêng, giữ `xcode.log`, `exit.json` và `Results.xcresult` trong work.

Bộ XCTest biên dịch source bridge hiện tại với presenter UIKit thay Unity. Các ca kiểm action, hủy, theme, revision đổi trong lúc present/dismiss, thay/hủy revision đang chờ và owner cũ. Ca revision phải bấm được Retry của dialog mới và nhận đúng owner/index. Đây là kiểm native bridge; Unity Player end-to-end cần kiểm riêng.
