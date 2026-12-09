# Đóng góp Bootstrapper

Tác giả/reviewer đọc bộ luật pack revision 1 tại [UPM CONTRIBUTING](https://github.com/riseongamestudio/upm/blob/15ee0399411f43fb75429b772ec76787bd4f20fe/CONTRIBUTING.md), [code](https://github.com/riseongamestudio/upm/blob/15ee0399411f43fb75429b772ec76787bd4f20fe/docs/standards/code.md), [Editor UI](https://github.com/riseongamestudio/upm/blob/15ee0399411f43fb75429b772ec76787bd4f20fe/docs/standards/editor-ui.md) và [release](https://github.com/riseongamestudio/upm/blob/15ee0399411f43fb75429b772ec76787bd4f20fe/docs/standards/release.md).

Tác giả giữ C# BOM, CRLF, không newline cuối; comment American English, const PascalCase, field private/internal lowerCamelCase. Mọi asmdef gate ODIN_INSPECTOR trừ Requirements. Public chỉ cho consumer hoặc extension thật. API đổi thì migration trực tiếp và semver major, không shim. Không tự init dịch vụ, sửa game, đổi Build Profile hoặc chọn thay người chơi để che lỗi.

## Build generator

Người sửa generator cài **.NET SDK 8.0.408**, chạy từ repo:

```powershell
./tools/build-generator.ps1
./tools/build-generator.ps1 -Check
dotnet restore Generator~/Tests/GeneratorChecks.csproj --locked-mode
dotnet run --project Generator~/Tests/GeneratorChecks.csproj --configuration Release --no-restore
```

Script kiểm SDK đúng version, restore từ lockfile và build netstandard2.0/Roslyn 4.3.1 deterministic, chép DLL vào Runtime/Analyzer. Người sửa commit source, lockfile, DLL và `.meta` có label RoslynAnalyzer. CI build cùng SDK và so SHA-256 DLL. Dev dùng pack không cần .NET SDK. Analyzer thuộc assembly Boot; Unity áp tới assembly tham chiếu Boot. Generator bỏ qua compilation không có contract. Người sửa giữ test ngoài catalog production và kiểm static object, constructor, nested type, enum và factory lỗi.

## Kiểm trước commit

Người kiểm chạy Unity batchmode có timeout trên bản chép ngoài repo, dùng tooling pinned của template:

```powershell
python tools/riseon.py bootstrap
python tools/riseon.py sandbox create --output D:/Temp/bootstrapper-check --source . --profile odin --odin-source C:/licensed/Sirenix --dependency com.unity.mathematics=1.3.2 --unity 'C:/Program Files/Unity/Hub/Editor/6000.3.19f1/Editor/Unity.exe' --timeout 900
python tools/riseon.py sandbox check --project D:/Temp/bootstrapper-check --targets Editor,Android,iOS --timeout 900
python tools/riseon.py check --root . --all --worktree --json-output D:/Temp/bootstrapper-lint.json
```

Người kiểm cài requirements do bootstrap trả về. Test package thêm `testables: ["com.riseon.bootstrapper"]` vào manifest bản chép, chạy `-runTests -testPlatform EditMode` rồi PlayMode với `-testResults` và timeout. Profile no-odin phải chỉ có diagnostic needs Odin Inspector; đây là gate yêu cầu, không phải pack chạy được thiếu Odin. Người kiểm chép meta Unity sinh trong LocalPackages về source, giữ GUID. Không đưa SDK có license, sandbox hay log vào package.

Người kiểm dùng EditMode/PlayMode tests cho vòng đời Boot; kiểm scene reload/activation/cancellation bằng tests của Scene khi cài pack đó. Người kiểm dùng probe trong `tools/acceptance~` cho Player compile và menu tạo hai script. Thư mục này không được Unity import hoặc xuất vào package. Chạy sau khi đã tạo bản chép Odin bằng recipe trên, với package nằm trong LocalPackages của bản chép:

```powershell
python tools/acceptance~/run.py --tooling '<UPM checkout>' --project D:/Temp/bootstrapper-check --unity 'C:/Program Files/Unity/Hub/Editor/6000.3.19f1/Editor/Unity.exe' --case targets --timeout 600
```

Người kiểm truyền tooling có `riseon.unity_process` và `UnityLifetime.cs`. Mọi case dùng helper chung để quản lý lifetime, canonical logs và receipt; case `settings` dùng D3D11 trên desktop ẩn, không SwitchDesktop hoặc mở cửa sổ trên desktop người dùng. Case `template` cần bản chép Odin khác còn trống; `addressables` cần Addressables 2.7.6+; `sandbox` xác nhận đủ DLL sau compile bản chép PackageSandbox. Case `settings` thử chụp trang Bootstrapper bằng batchmode và ghi lý do nếu Unity không tạo SettingsWindow. Người kiểm không chạy probe trên project làm việc thật. Log và JSON nằm ở thư mục cha project, receipt ở `<log>.process.json`. Các probe Editor có reflection chẩn đoán để đọc state nội bộ, được tách khỏi runtime package.

Người kiểm native chạy thiết bị Android/iOS: dialog, callback, Back, pause/resume, stripping IL2CPP, manifest/plist/framework và collection defaults. Editor và compile Player chưa xác nhận native runtime. Chỉ log metadata allowlist; report giữ exception gốc cho chẩn đoán tại chỗ, consumer không gửi nguyên payload lên analytics.

Người phát hành kiểm dependency online và CI trước tag; repo dùng `v<version>`. Triển khai giữ `[Unreleased]`, chỉ push/tag khi được giao phát hành.

## Sorting order

0–9999 UI game; 10000–19999 màn che Scene (mặc định 15000, chỉnh ở Scene); 20000–29999 Debug Unity; 30000–32767 native/OS giả lập Editor. Bootstrapper dùng 32760 cho dialog, chỉ kiểm UI của chính pack.
