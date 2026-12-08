# Generator

[Về tổng quan](../README.md)

Người bảo trì chạy tools/build-generator.ps1 với SDK 8.0.408. Project netstandard2.0/Roslyn 4.3.1 deterministic, không đóng gói dependency Roslyn. Unity nạp DLL Runtime/Analyzer có RoslynAnalyzer label. CI -Check so bytes DLL build lại với file commit.

Generator xét concrete BootStep, enum trong Stages trực tiếp và IBootStepEditor của Editor. BOOT001 báo generic/inaccessible, factory thiếu/mơ hồ, enum sai. Static property/field concrete accessible được ưu tiên; tiếp theo là constructor không tham số được cache trì hoãn. Hook đăng ký không dựng bước; lỗi constructor được plan ghi nhận trước execution. Runtime hook và Editor catalog cùng descriptor. Assembly tham chiếu UnityEngine.TestRunner được tách khỏi catalog production; NUnit riêng lẻ không tắt đăng ký bước thật. Metadata stage của test được đăng ký độc lập, không dựng hoặc chạy bước SDK.

Người đổi type/assembly phải cập nhật predecessor IDs trong profile Bootstrapper: ID là assembly:type. Dev chọn predecessor từ catalog chỉ đọc; runtime không quét kiểu.
Generator nhận cả facade trả BootStep cơ sở và gom getter/field theo cùng static storage để dùng đúng singleton SDK. Hai storage khác nhau vẫn là BOOT001. Người bảo trì chạy 18 kiểm tra Generator~/Tests, gồm field nội bộ + facade công khai và ambiguity thật.
