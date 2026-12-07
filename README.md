# RiseOn Bootstrapper

Điều phối khởi động ứng dụng bằng bước có kiểu, dependency, trạng thái đọc được bất cứ lúc nào và quyết định phục hồi lỗi. Dev cấu hình tại **Project Settings > RiseOn > Bootstrapper**; phiên boot sống theo ứng dụng và không phụ thuộc scene loading.

Package `com.riseon.bootstrapper`, namespace `RiseOn.Bootstrapper`.
Dev dùng orchestration trên Android, iOS, desktop và WebGL; validator kiểm cấu hình, không chặn theo nền tảng. Native decision dialog hỗ trợ Android/iOS; dev cấp Decision View Prefab trên desktop/WebGL nếu luồng lỗi cần hỏi người chơi. Editor dùng giả lập UI Toolkit.

## Mục lục

- [Yêu cầu](#yêu-cầu)
- [Cài đặt](#cài-đặt)
- [Tổng quan](#tổng-quan)
- [Hướng dẫn nhanh](#hướng-dẫn-nhanh)
- [Thành phần](#thành-phần)
- [Lịch sử thay đổi](#lịch-sử-thay-đổi)
- [Giấy phép](#giấy-phép)

## Yêu cầu

| Phụ thuộc | Version | Cách có | Dùng cho |
|---|---|---|---|
| Unity | 6000.3 | Cài Unity Hub | Editor và PlayerLoop |
| Odin Inspector | SDK có license | Cài tay từ Asset Store | Các pack RiseOn đều yêu cầu Odin; thiếu Odin chỉ báo lỗi Requirements |
| `com.riseon.utils` | 5.1.1 | Tự cài theo `package.json`, registry RiseOn | Controls settings, Undo và deferred save |
| `com.unity.ugui` | 2.0.0 | Tự cài theo `package.json`, Unity Registry | Loading prefab chỉ vẽ |
| `com.annulusgames.lit-motion` | 2.0.2 | Tự cài theo `package.json`, OpenUPM | Fade loading và dialog Editor |
| `com.unity.modules.androidjni` | 1.0.0 | Module có sẵn của Unity | Android AlertDialog |
| `com.unity.modules.imgui` | 1.0.0 | Module có sẵn của Unity | Settings UI |
| `com.unity.modules.uielements` | 1.0.0 | Module có sẵn của Unity | UIDocument cho dialog Editor và decision prefab |
| `com.unity.addressables` | 2.7.6+ | Tùy chọn, Unity Registry | Bước Addressables tự xuất hiện qua versionDefines |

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
  "dependencies": { "com.riseon.bootstrapper": "3.0.1" }
}
```
<!-- /riseon:self-install -->

Dev cài bằng registry theo cấu hình trên. Địa chỉ Git của pack: `https://github.com/riseongamestudio/Bootstrapper.git`, hoặc local `"com.riseon.bootstrapper": "file:D:/Unity/Projects/Bootstrapper"`. Người phát hành đọc [CONTRIBUTING](https://github.com/riseongamestudio/Bootstrapper/blob/v3.0.1/CONTRIBUTING.md).

## Tổng quan

`BootSdk.Snapshot` là ảnh trạng thái bất biến theo `Version`; `BootSdk.Report` gồm các attempt và thời gian, có cả run chưa xong. `await BootSdk.Completed` đợi các bước chặn có outcome hợp lệ; bước nền tiếp tục được theo dõi. Dev đọc outcome/capability sau `await SomeSdk.Boot.WhenReady()`.

Dependency mặc định chỉ mở sau `Succeeded`. Chủ bước có thể xác nhận hậu điều kiện của `Skipped`, `NotApplicable` hoặc `Degraded`. Lỗi chưa được xử lý giữ boot bị chặn. Retry làm lại nhánh phụ thuộc; Retry sau khi vào game chỉ làm lại nhánh nền.

Dialog mặc định dùng Android AlertDialog/iOS UIAlertController theo light/dark nền tảng. Editor giả lập bằng UI Toolkit trong Game view, theo skin Editor và cập nhật khi skin đổi; không tạo EventSystem. Dev chọn **Decision View Prefab** kế thừa `BootDecisionView` (có `UIDocument`) nếu muốn thay view người chơi thấy trong build thật; để trống dùng native. Pack tạo/hủy instance cho từng request/revision, clone PanelSettings và truyền nguyên `BootDecisionRequest` + cancellation token qua `IBootDecisionWindow.ShowAsync`. Tác giả view trả action thuộc request, dừng khi token hủy và tự hoàn tất animation trước khi trả kết quả. Base cập nhật class `boot-light`/`boot-dark` theo Android/iOS, Windows app theme hoặc skin Editor; tác giả viết USS cho các class này hoặc override `ApplyTheme(bool)`. Trên macOS/Linux/WebGL, base giữ nguyên style do prefab sở hữu. Tác giả view override `ReadTheme()` trả `bool?` để cung cấp theme riêng: `true` tối, `false` sáng, `null` giữ nguyên style; base Update dùng trực tiếp reader này. Dev chỉ đọc `IsDark` khi view cung cấp theme; getter báo lỗi rõ nếu reader trả `null`. Lỗi bridge mobile hoặc đọc Windows registry vẫn được báo, không đổi thành theme sáng.

Dev đặt UXML/USS/PanelSettings trong prefab root đang bật; root có một `BootDecisionView` và một UIDocument, không có Canvas/EventSystem. Pack không sửa PanelSettings asset. Lỗi view riêng vẫn ghi lỗi và chuyển sang Native; Native lỗi giữ yêu cầu, không tự chọn action. Editor stand-in không có picker prefab riêng.

Dev sửa **Decision sorting order** (mặc định **32760**) và **Loading sorting order** (mặc định **10000**) trên trang settings. PanelSettings quyết định thứ tự panel; native dialog dùng OS ordering. Theo [Unity](https://docs.unity.com/en-us/engine/6000.3/manual/uitoolkits/uielements/uie-support-for-runtime-ui/uie-render-runtime-ui/uie-runtime-event-system), UITK chạy riêng không cần EventSystem component; khi game trộn uGUI/UITK, dev cấu hình module/actions phù hợp backend. Game tự gate raw gameplay input khi modal hiện.

## Hướng dẫn nhanh

1. Dev mở trang Bootstrapper, bấm **Create Bootstrapper settings** để tạo `Assets/RiseOn/Bootstrapper/Resources/RiseOnBootstrapperSettings.asset` trong một thao tác. Tool giữ nguyên asset đã tồn tại, không mở save picker.
2. Dev dùng **RiseOn Scene** khi cần chuyển cảnh hoặc loading → gameplay. `RiseOn.Scene.SceneSdk` sở hữu toàn bộ scene API và cặp `SceneSdk.Boot.Load` / `.Activate`; Bootstrapper chỉ điều phối step, không có scene API hay cặp Load/Activate riêng. Dev đặt [prefab loading](Runtime/Loading/BootLoading.prefab) trong loading scene nếu cần UI tiến độ; `BootLoadingView` chỉ vẽ, game thay art và gán Image/Text.
3. Dev chọn chặn/nền, predecessor, trọng số, text và action. Cạnh bắt buộc chỉ đọc. Weight mặc định 1 biểu diễn kế hoạch, không ETA. Loading không in % khi còn giai đoạn bất định.
4. Dev tạo bước bằng **Assets > Create > RiseOn > Boot Step** để tạo hai script bước/settings, tạo settings asset tương ứng trong Resources, rồi triển khai công việc thật; mẫu giữ lỗi NotImplementedException cho tới khi dev hiện thực. Giữ đúng một đối tượng bước static trong SDK; khai dependency bằng `declaration.Requires(OtherSdk.Boot)` và stage bằng enum. Tác giả bước bàn giao gameplay gọi thêm `declaration.RequiresBlockingSteps()` để graph tự đợi mọi step đang bật và không Background; dev xem các dòng Required và lỗi vòng phụ thuộc trên trang settings.
5. Tác giả bước cung cấp domain/code/phase, nội dung và action an toàn khi lỗi. Chỉ khai Retry khi attempt cũ settle/cleanup hoặc chạy lại an toàn. Continue/Skip phải xác minh hậu điều kiện trong `RecoverAsync`.

Trang Bootstrapper chỉnh trực tiếp settings owner, có Undo; không có bản nháp Apply/Revert. Dev chọn giả lập Normal/Failure/Slow trên máy; theme preview theo skin Editor. Dev cấu hình loading/đích và bật cặp scene step trong phần owner Scene trên trang Bootstrapper; Scene kiểm build list và loading binding.

Dev play thẳng gameplay để chạy boot dịch vụ; cặp step của Scene trả `Skipped(NotStartedFromLoadingScene)` có hậu điều kiện. Khi tích hợp Ads, dev đặt Ads launch giữa `RiseOn.Scene.SceneSdk.Boot.Load` và `.Activate`; Ads sở hữu luật privacy/eligibility/claim/show/closed.

Mặc định không minimum loading, timeout toàn boot hay tự Retry. Cờ chậm 10 giây là mốc phản hồi UI theo [Nielsen](https://www.nngroup.com/articles/response-times-3-important-limits/), không deadline SDK. Fade .2 giây là preset presentation của pack, dùng unscaled time. Đồng hồ Boot dừng khi app nền/chờ người chơi. Hủy waiter không hủy phiên.

## Thành phần

| Thành phần | Dành cho |
|---|---|
| [Bước và kết quả](Runtime/Steps/README.md) | Tác giả bước và readiness |
| [Runner](Runtime/Runner/README.md) | Người bảo trì vòng đời và recovery |
| [Settings](Editor/README.md) | Dev cấu hình và inline editor |
| [Loading](Runtime/Loading/README.md) | Dev gán UI và text |
| [Bước dùng chung](Runtime/CommonSteps/README.md) | Dev chọn shader/Addressables |
| [Generator](https://github.com/riseongamestudio/Bootstrapper/blob/v3.0.1/Generator~/README.md) | Người bảo trì DLL và CI |
| [Harness](Testing/README.md) | Tác giả pack kiểm bước cô lập |

## Lịch sử thay đổi

Người nâng cấp đọc [CHANGELOG.md](CHANGELOG.md).

## Giấy phép

[MIT](LICENSE.md), RiseOn Game Studio.