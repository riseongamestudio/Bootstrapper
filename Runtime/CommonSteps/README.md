# Bước dùng chung

[Về tổng quan](../../README.md)

Dev chọn scene trên Bootstrapper: SceneSdk.Boot.Load load additive, giữ activation ở .9; SceneSdk.Boot.Activate phụ thuộc Load, mở gate, đợi frame đầu, gỡ loading sau fade. Ngoài scene loading cả hai skip có hậu điều kiện. Không đặt operation cần scene queue sau Load trước Activate vì Unity giữ queue khi activation bị gate.

Dev chọn ShaderVariantCollection để bật ShaderSdk.Boot. Warmup mặc định tắt, lane HeavyLocal, tiến độ theo số collection. Một lần WarmUp vẫn có thể gây frame dài, cần profile collection thực.

Có Addressables 2.7.6+ thì AddressablesSdk.Boot xuất hiện qua versionDefines. Bước giữ/release initialization handle cả khi lỗi/hủy; PercentComplete là tiến độ operation, không bytes.

Có Ads launch thì chọn Load làm predecessor của launch, launch làm predecessor của Activate. Ads sở hữu eligibility/claim/show/closed và skip ngoài loading. Không thêm dependency lên mediation nền.
