# Vòng đời và recovery

Người bảo trì giữ SubsystemRegistration reset run/readiness/PlayerLoop, AfterAssembliesLoaded đăng ký catalog. Auto AfterSceneLoad chọn profile của active scene rồi gọi đúng cổng BootSdk.Start. Start đóng băng profile, tạo một BootRun và bật runner; cùng profile trả cùng reference, khác profile bị từ chối. Không còn pipeline prepare BeforeSceneLoad riêng.

Runner interleave nhánh độc lập trên Unity thread, một task cho mỗi lane. Completed chỉ xét bước chặn. Cấu hình sai fault Completed và readiness; lỗi SDK giữ failure/dependency/recovery trong Snapshot/Report. Snapshot/report có Profile, Session, attempts, active/wall/queue/user wait, nguồn và công việc nền. Active clock bỏ app nền/modal; timer SDK thuộc SDK.

Người bảo trì nhận choice đúng request/session/attempt/revision một lần. Retry đợi task cũ settle trước reset nhánh; context cũ bị bỏ. Window riêng lỗi được ghi và thử Native; Native lỗi giữ request. Scene reload không sở hữu phiên; teardown chỉ gỡ PlayerLoop node của Boot.
