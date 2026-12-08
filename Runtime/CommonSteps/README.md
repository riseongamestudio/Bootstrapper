# Bước dùng chung

[Về tổng quan](../../README.md)

Dev chọn ShaderVariantCollection trong Bootstrapper settings và bật ShaderSdk.Boot trong profile cần warmup. Warmup mặc định tắt, lane HeavyLocal, tiến độ theo số collection. Dev profile collection thực vì một lần WarmUp có thể gây frame dài.

Dev cài Addressables 2.7.6+ để dùng AddressablesSdk.Boot qua versionDefines. Bước giữ/release initialization handle cả khi lỗi/hủy; dev đọc PercentComplete như tiến độ operation, không phải bytes.

Dev cài RiseOn Scene để dùng scene API và cặp SceneSdk.Boot.Load / Activate. Bootstrapper chỉ điều phối, không đăng ký scene step. Dev đặt mọi thao tác cần Unity scene queue trước Load hoặc sau Activate vì Load giữ native activation gate.