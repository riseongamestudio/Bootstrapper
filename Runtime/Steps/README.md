# Bước có kiểu

[Về tổng quan](../../README.md)

Tác giả pack khai một đối tượng concrete BootStep trong SDK, ví dụ SomeSdk.Boot. Getter chỉ trả đối tượng. Generator dùng chính reference đó; nếu không có static reference, generator giữ một instance qua constructor accessible không tham số.

CreateDefaults() trả cấu hình lịch mới của pack; profile Bootstrapper sở hữu mọi override. Không lưu lịch trong settings nghiệp vụ. Declare chỉ khai Requires(OtherSdk.Boot) và Stages<StageEnum>(). Text/weight có một entry cho mỗi enum member với giá trị duy nhất. ExecuteAsync báo Begin(Stage.X), Progress(0..1) hoặc Indeterminate(). Callback worker báo state qua context; Unity API phải ở Unity thread.

Tác giả bước bàn giao gameplay gọi thêm declaration.RequiresBlockingSteps(). Graph tạo dependency thật tới mọi step khác đang Enabled và không Background, kể cả step khai ở pack khác; settings Bootstrapper hiện từng dòng Required. Dev đặt dữ liệu cần trước gameplay thành blocking, công việc sau gameplay thành Background. Validator chặn handoff Background và vòng phụ thuộc khi một blocking step chờ handoff. Contract không chờ BootSdk.Completed bên trong step.

Consumer gọi SomeSdk.Boot.WhenReady() sau kích hoạt để lấy outcome attempt hiện tại, rồi kiểm capability. Trước kích hoạt hoặc step tắt trong profile thì báo InvalidOperationException ngay. Hủy waiter không hủy step. Sau Retry gọi lại để lấy task attempt mới. API pack khi chưa ready phải trả lỗi rõ.

Tác giả lỗi cung cấp domain/code/phase, title/message và action hợp lệ. Settings chỉ thu hẹp action. Retry cần CanRetry; Continue/Skip gọi RecoverAsync với hậu điều kiện thật. Degraded cần nguồn, Skipped/NotApplicable cần lý do. Exception gốc giữ trong report; consumer không log/upload payload nhạy cảm.
