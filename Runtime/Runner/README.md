# Vòng đời và recovery

[Về tổng quan](../../README.md)

Người bảo trì giữ SubsystemRegistration reset registry/task/PlayerLoop, AfterAssembliesLoaded đăng ký, BeforeSceneLoad đóng băng plan, AfterSceneLoad bắt đầu. Scene reload không sở hữu phiên. Marker harness đặt trước hooks tắt app session trong test. Teardown chỉ gỡ PlayerLoop node của Boot.

Runner interleave nhánh độc lập trên Unity thread, một task cho mỗi tên lane và không giữ lane khi chờ dependency. Completed chỉ xét bước chặn. Missing/cycle/background prerequisite/config lỗi chặn execution. Failure ghi ngay; dependent giữ root error.

Snapshot/report chỉ đọc. Report giữ attempts gồm active/wall/queue/user wait, background, source Editor/Player và incomplete runs. Active clock bỏ app nền/modal; timer SDK thuộc SDK.

Người bảo trì chỉ nhận choice đúng request/session/attempt/revision một lần. Retry đợi task cũ settle trước reset nhánh; context cũ bị bỏ. Window riêng lỗi thử Native; Native lỗi giữ request.
