# Harness cho tác giả pack

[Về tổng quan](../README.md)

Tác giả test tham chiếu RiseOn.Bootstrapper.Testing; Editor test thêm RiseOn.Bootstrapper.Testing.Editor. Fixture đặt `[PrebuildSetup("RiseOn.Bootstrapper.Testing.BootTestSetup")]` để marker có trước hooks, kể cả Player test. Marker vào Resources của build test, cleanup bằng post-build/run-finished/error/quitting. Build thường có stale marker bị validator chặn.

Tác giả thêm `com.riseon.bootstrapper` và package đang kiểm vào `testables` trong manifest project test để Unity compile các assembly test/harness. Không đưa cấu hình test này vào manifest phát hành game.

Tạo `new BootHarness(fakeWindow, step, fakeDependency)`, gọi Start, Tick(seconds), Pause và Answer trên request hiện tại. Harness có clock cô lập, Snapshot/Report/Completed/Dispose, không đổi BootSdk. Generator tự đăng ký metadata stage cho test assembly; harness không đăng ký fake steps vào catalog production. Test có thể gọi Catalog.RegisterTests được sinh khi cần kiểm descriptor.

Khi mặc định production tắt bước (như cặp Scene), tác giả test truyền `new BootHarness(window, schedules, steps)` với một `BootStepSettings` cho mỗi step theo cùng thứ tự; harness copy lịch vào profile cô lập, không sửa settings nghiệp vụ hay mặc định của pack.

Fake SDK nằm trong test assembly. Không nhận diện run runtime bằng batchmode, UNITY_INCLUDE_TESTS hay sự hiện diện NUnit. Sau test Play thường phải boot lại.

Người bảo trì kiểm native dialog iOS bằng [bộ XCTest](https://github.com/riseongamestudio/Bootstrapper/blob/v2.0.0/tools/acceptance~/iOS/README.md) trên simulator riêng; các ca revision phải hiển thị và chọn được action mới.
