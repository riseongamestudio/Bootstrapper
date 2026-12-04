# RiseOn Bootstrapper

Điều phối khởi động ứng dụng bằng bước có kiểu, dependency, trạng thái đọc được bất cứ lúc nào và quyết định phục hồi lỗi. Dev cấu hình tại **Project Settings > RiseOn > Bootstrapper**; phiên boot sống theo ứng dụng và không phụ thuộc scene loading.

Package `com.riseon.bootstrapper`, namespace `RiseOn.Bootstrapper`.
Player hỗ trợ Android và iOS. Editor cho phép cấu hình và giả lập; validator chặn build Player cho nền tảng khác.

## Mục lục

- [Yêu cầu](#yêu-cầu)
- [Cài đặt](#cài-đặt)
- [Tổng quan](#tổng-quan)
- [Hướng dẫn nhanh](#hướng-dẫn-nhanh)
- [Thành phần](#thành-phần)
- [Lịch sử thay đổi](#lịch-sử-thay-đổi)
- [Giấy phép](#giấy-phép)

## Yêu cầu

| Phụ thuộc | Cách có | Dùng cho |
|---|---|---|
| Unity 6000.3 | Cài Unity Hub | Editor và PlayerLoop |
| Odin Inspector | Cài tay từ Asset Store | Các pack RiseOn đều yêu cầu Odin; thiếu Odin chỉ báo lỗi Requirements |
| `com.riseon.utils` 4.0.1 | Tự cài theo `package.json`, registry RiseOn | Controls settings, Undo và deferred save |
| `com.unity.ugui` 2.0.0 | Tự cài theo `package.json`, Unity Registry | Loading prefab và dialog giả lập |
| `com.annulusgames.lit-motion` 2.0.2 | Tự cài theo `package.json`, OpenUPM | Fade loading và dialog Editor |
| `com.unity.modules.androidjni` 1.0.0 | Module có sẵn của Unity | Android AlertDialog |
| `com.unity.modules.imgui` 1.0.0 | Module có sẵn của Unity | Settings UI |
| `com.unity.inputsystem` | Tùy chọn, Unity Registry | Input của dialog Editor khi bật Input System; đã kiểm với 1.19.0 |
| `com.unity.addressables` 2.7.6+ | Tùy chọn, Unity Registry | Bước Addressables tự xuất hiện qua versionDefines |

“Tự cài” là Package Manager tự lấy version trong dependency từ các registry của project, kể cả khi cài bằng Git URL. Dev cài Odin có license trước khi compile pack.

## Cài đặt

Dev thêm registry vào `Packages/manifest.json`:

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.annulusgames", "com.cysharp"] }
  ],
  "dependencies": { "com.riseon.bootstrapper": "1.0.0" }
}
```
<!-- /riseon:self-install -->

Pack đang phát triển, chưa có repo remote hoặc bản registry được xác minh. Dev kiểm bằng đường local bên dưới. Địa chỉ Git của pack: `https://github.com/riseongamestudio/Bootstrapper.git`, hoặc local `"com.riseon.bootstrapper": "file:D:/Unity/Projects/Bootstrapper"`. Người phát hành đọc [CONTRIBUTING](https://github.com/riseongamestudio/Bootstrapper/blob/main/CONTRIBUTING.md).

## Tổng quan

`BootSdk.Snapshot` là ảnh trạng thái bất biến theo `Version`; `BootSdk.Report` gồm các attempt và thời gian, có cả run chưa xong. `await BootSdk.Completed` đợi các bước chặn có outcome hợp lệ; bước nền tiếp tục được theo dõi. Dev đọc outcome/capability sau `await SomeSdk.Boot.WhenReady()`.

Dependency mặc định chỉ mở sau `Succeeded`. Chủ bước có thể xác nhận hậu điều kiện của `Skipped`, `NotApplicable` hoặc `Degraded`. Lỗi chưa được xử lý giữ boot bị chặn. Retry làm lại nhánh phụ thuộc; Retry sau khi vào game chỉ làm lại nhánh nền.

Dialog mặc định dùng Android AlertDialog/iOS UIAlertController. Editor vẽ giả lập trên Game view, sorting order **32760**. Dev chọn class `IBootDecisionWindow` trong settings. Lỗi cửa sổ riêng chuyển sang Native; Native lỗi giữ yêu cầu và ghi lỗi.

## Hướng dẫn nhanh

1. Dev mở trang Bootstrapper, bấm **Create Bootstrapper settings**, lưu `RiseOnBootstrapperSettings.asset` trong `Assets/Resources`.
2. Nếu dùng scene loading, chọn loading đầu Build Profile và scene gameplay. Kéo [prefab loading](Runtime/Loading/BootLoading.prefab) vào loading; game thay art và gán Image/Text vào `BootLoadingView`.
3. Dev chọn chặn/nền, predecessor, trọng số, text và action. Cạnh bắt buộc chỉ đọc. Weight mặc định 1 biểu diễn kế hoạch, không ETA. Loading không in % khi còn giai đoạn bất định.
4. Dev tạo bước bằng **Assets > Create > RiseOn > Boot Step** để tạo hai script bước/settings, tạo settings asset tương ứng trong Resources, rồi triển khai công việc thật; mẫu giữ lỗi NotImplementedException cho tới khi dev hiện thực. Giữ đúng một đối tượng bước static trong SDK; khai dependency bằng `declaration.Requires(OtherSdk.Boot)` và stage bằng enum.
5. Tác giả bước cung cấp domain/code/phase, nội dung và action an toàn khi lỗi. Chỉ khai Retry khi attempt cũ settle/cleanup hoặc chạy lại an toàn. Continue/Skip phải xác minh hậu điều kiện trong `RecoverAsync`.

Trang Bootstrapper chỉnh trực tiếp settings owner, có Undo. **Play from boot scene**, giả lập Normal/Failure/Slow và theme Native preview chỉ lưu trên máy. Validator yêu cầu loading đã chọn đứng đầu danh sách scene hiệu lực.

Play thẳng gameplay chạy boot dịch vụ; hai bước scene trả `Skipped(NotStartedFromLoadingScene)` có hậu điều kiện. Khi tích hợp Ads, dev chọn **Load first scene → Ads launch → Activate first scene**. Ads sở hữu luật privacy/eligibility/claim/show/closed.

Mặc định không minimum loading, timeout toàn boot hay tự Retry. Cờ chậm 10 giây là mốc phản hồi UI theo [Nielsen](https://www.nngroup.com/articles/response-times-3-important-limits/), không deadline SDK. Fade .2 giây là preset presentation của pack, dùng unscaled time. Đồng hồ Boot dừng khi app nền/chờ người chơi. Hủy waiter không hủy phiên.

## Thành phần

| Thành phần | Dành cho |
|---|---|
| [Bước và kết quả](Runtime/Steps/README.md) | Tác giả bước và readiness |
| [Runner](Runtime/Runner/README.md) | Người bảo trì vòng đời và recovery |
| [Settings](Editor/README.md) | Dev cấu hình và inline editor |
| [Loading](Runtime/Loading/README.md) | Dev gán UI và text |
| [Bước dùng chung](Runtime/CommonSteps/README.md) | Dev chọn scene/shader/Addressables |
| [Generator](https://github.com/riseongamestudio/Bootstrapper/blob/main/Generator~/README.md) | Người bảo trì DLL và CI |
| [Harness](Testing/README.md) | Tác giả pack kiểm bước cô lập |

## Lịch sử thay đổi

Người nâng cấp đọc [CHANGELOG.md](CHANGELOG.md).

## Giấy phép

[MIT](LICENSE.md), RiseOn Game Studio.
