# Chẩn đoán Unity batchmode trên Windows

Người bảo trì dùng `trace_unity.py` khi cần kiểm startup, mất IPC với UPM hoặc process thoát trước report. Chạy trên bản chép riêng đã cài các dependency; truyền checkout UPM có `tools/hiddendesk/UnityLifetime.cs`, `tools/riseon/unity_process.py`, `tools/riseon/dotnet_process.py` và `tests/tooling_test_support.py`. Receipt lưu hash launcher và tracer thực tế. Script không tự tải hoặc thay bản tooling.

```powershell
python -I tools/acceptance~/trace_unity.py --unity 'C:/Program Files/Unity/Hub/Editor/6000.3.19f1/Editor/Unity.exe' --project D:/Temp/bootstrapper-check --tooling D:/Unity/Projects/UPM --output D:/Temp/bootstrapper-evidence/edit-001 --timeout 1200 -- -runTests -testPlatform EditMode -testFilter RiseOn.Bootstrapper.Tests -testResults D:/Temp/bootstrapper-evidence/edit-001/tests.xml
```

Mỗi lượt phải có thư mục output mới. Runner đặt `-batchmode -force-d3d11 -debugCodeOptimization -job-worker-count 2`, desktop ẩn riêng và timeout; các argument sau `--` là việc Unity thực hiện. `-runTests` yêu cầu `-testResults` là đường dẫn XML mới; kết quả phải chứa một lượt Passed có test. Không chạy đồng thời hai Unity trên cùng project. Người kiểm giữ cả lượt lỗi và report thiếu; không dùng một lượt xanh thay cho chẩn đoán lượt lỗi.

Người kiểm đọc:

- `receipt.json`: lệnh, thời gian, exit, hash source và guard cài đặt tài khoản. `launch_exit` giữ mã launcher, `unity_exit` giữ mã Unity; `exit` trở thành **126** nếu chúng là 0 nhưng process health hoặc report không đạt. UPM chết sớm/mất IPC không được nhận thành công chỉ vì Unity/XML vẫn xanh. Guard chỉ ghi tên mục thay đổi, không ghi giá trị hoặc khôi phục đè cài đặt chung. Unity khác đang chạy có thể đổi registry session/project; có chênh lệch thì không nhận guard toàn máy là Passed.
- `unity.log`, `upm.log`, XML/proof do lệnh kiểm tạo: startup, compile và kết quả thực tế. Exit 0 chưa đủ thay cho report.
- `hidden.jsonl`: Job Object của hiddendesk, PID Unity, timeout hoặc cleanup sau root exit, quan sát cửa sổ và foreground. Launcher quản lý root riêng; child cleanup dùng process handle và creation time, giữ Licensing Client dùng chung. `unityLogs` trỏ tới log vật lý riêng của mỗi invocation; `unity.log` và `upm.log` là bản chép để đọc thuận tiện.
- `processes.jsonl`: process con của launcher và nested jobs, parent PID, image path, creation/exit FILETIME, native exit status, job notifications và snapshot cuối. Tracer giữ process handle để không nhầm PID tái sử dụng; không thu environment hoặc command line của process khác.
- `upm-console-<pid>.txt`, nếu attach được: tối đa 200 hàng cuối console của UPM là con của Unity. Tracer chỉ detach console của launcher sau khi Unity/UPM đã tạo process, rồi xác nhận mọi console client thuộc job trước khi đọc. Console có client ngoài job bị từ chối. Giữ console handle tới khi UPM kết thúc để thu thêm thông báo native; đây là instrumentation có thể ảnh hưởng timing/lifetime của console host. File trống không chứng minh process không lỗi hoặc stderr đã được thu đủ.

Tracer gắn completion port trước khi tạo process con, đồng thời poll job và retained handles. [Windows gửi thông báo qua chuỗi nested job](https://learn.microsoft.com/en-us/windows/win32/procthread/nested-jobs); [thông báo process có thể bị bỏ lỡ](https://learn.microsoft.com/en-us/windows/win32/api/winnt/ns-winnt-jobobject_associate_completion_port). Người kiểm phải đối chiếu Unity/UPM trong `hidden.jsonl` với đủ start/stop trong trace; `processOpenFailed`, `processMembershipUnknown` hoặc thiếu process quan trọng là giới hạn bằng chứng. Lỗi thread tracer được ghi `traceError` và khiến lượt Unity exit 0 được trả thành 126.

Native exit status và timestamp không chỉ ra process nào gọi TerminateProcess. Người kiểm chỉ quy gốc khi có thêm intent của harness/operator, crash evidence hoặc thí nghiệm đối chứng. Timestamp ngoài JSON là lúc quan sát; FILETIME là thời điểm Windows ghi cho process. Tracer không gắn debugger và không tự bật crash dump, audit policy hoặc WMI tracing toàn máy.

Người kiểm phân biệt UPM thoát giữa phiên với UPM được Unity đóng lúc quit. Mã 0/1 cần thông báo shutdown; mã 100 chỉ hợp lệ khi native exit FILETIME của UPM sau Unity. Mất IPC luôn làm lượt kiểm thất bại, kể cả có shutdown acknowledgement hoặc XML Passed. Người kiểm giữ lượt lỗi là Failed ngay cả khi cổng nghiệm thu cho phép phân loại nó riêng; việc phân loại không đổi receipt, XML hoặc process health.

Khi chính sách nghiệm thu cho phép phân loại UPM native fast-fail, người kiểm giữ exception record **hoặc** native exit status **0xC0000409** lấy từ retained process handle, cùng PID/creation FILETIME, ledger đầy đủ không có lệnh dừng nhắm đúng identity đó và receipt **126**. Dump/exception record chỉ được ghi là có khi thật sự thu được; không gọi exit status là exception record. Lượt này không tính vào số lượt đạt: chạy bổ sung trên cùng snapshot cho đủ cổng. Chặn cổng nếu có từ hai lượt fast-fail, lỗi lặp cùng bước/cùng pack, ledger thiếu hoặc còn lượt lỗi chưa phân loại. Mã crash khác vẫn cần bằng chứng tương ứng; không suy nguyên nhân từ mã exit đơn độc.

Với lượt lịch sử từ harness cũ không giữ đủ bằng chứng, người kiểm chỉ đóng theo quyết định nghiệm thu có dẫn nguồn sau khi cơ chế lỗi harness đã được chứng minh và sửa. Ghi rõ “harness cũ, không phân loại lại được”, giữ nguyên log/receipt và không gán hồi tố một nguyên nhân native cụ thể. Không dùng lượt xanh sau đó thay bằng chứng cho lượt cũ.

Người kiểm chạy `guard_user_wide_state(unity=True)` từ snapshot tooling được ghi hash. Guard chỉ bỏ qua đúng tên value project/session Unity tự ghi đã được chính sách chấp nhận, trong đúng key Editor; Environment, profile, chứng chỉ, NuGet, license, Hub và các preference khác vẫn được bảo vệ. Giữ cả tên leaf thay đổi để chẩn đoán, không bỏ qua cả nhánh Unity hoặc khôi phục đè registry. Người kiểm công bố HEAD và hash overlay khi snapshot dùng sửa đổi tooling chưa commit; không gọi snapshot đó là archive thuần của HEAD hay bản đã phát hành.

Người sửa tracer kiểm process thật trước khi chạy Unity, dùng thư mục work mới:

```powershell
python -I tools/acceptance~/test_process_trace.py --tooling D:/Unity/Projects/UPM --work D:/Temp/bootstrapper-trace-tests
```

Ba bài kiểm phân biệt child exit 7 với root exit 0, timeout với exit 124/cleanup job, và phản ví dụ Unity xanh nhưng UPM chết sớm. Các bài kiểm process thật dùng desktop ẩn, `dotnet_env` và `guard_user_wide_state`. Các file trong thư mục `tools/acceptance~` phục vụ người bảo trì, không được Unity import hoặc xuất vào package.

Người bảo trì chạy thêm ma trận policy và contract launcher trên checkout chứa các repo cùng nhóm:

```powershell
python -I tools/acceptance~/test_health.py
python -I tools/acceptance~/test_launch_contract.py --repos-root D:/Unity/Projects --tooling '<UPM checkout>'
```

Ma trận health kiểm thứ tự thoát, bằng chứng thiếu, IPC và shutdown, gồm trường hợp Unity tạo UPM thay thế sau khi UPM trước lỗi. Mọi lifetime UPM phải hợp lệ; server mới khỏe không xóa lỗi server cũ. Contract test gọi entry point thật của Bootstrapper, Audio, Achievement, Data và PowerShell Localization với helper giả, kiểm đường dẫn có dấu cách, graphics qua các phase Prepare, lỗi 124/126 và dừng chuỗi khi lỗi; không dùng nó thay kiểm Unity thật.

Người bảo trì dùng `run.py --tooling '<UPM checkout>' --project '<bản chép>' --unity '<Unity.exe>' --case sandbox` cho các probe compile/targets/template/addressables/settings. Mọi probe đi qua `riseon.unity_process.run_unity`: helper sở hữu lifetime, canonical logs và receipt, không có launcher Unity hoặc taskkill riêng trong caller. Mỗi lượt có `unity-invocations/<id>/process.json` và `<log>.process.json`; lỗi health trả 126, timeout trả 124. Probe settings dùng D3D11 trên desktop ẩn. Người phát hành chỉ đổi pin public khi tooling tương ứng đã được phát hành.
