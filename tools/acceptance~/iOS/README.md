# Check iOS dialog

Maintainer running on macOS with Xcode and iOS Simulator:

 ```sh
python3 tools/acceptance~/iOS/run.py --work /absolute/path/outside/repo --device-type com.apple.CoreSimulator.SimDeviceType.iPhone-17-Pro --runtime com.apple.CoreSimulator.SimRuntime.iOS-26-5
``` 

The maintainer selects the device type/runtime installed using `xcrun simctl list` . Each time a new work folder is used; runner creates and deletes its own simulator, keeping `xcode.log` , `exit.json` and `Results.xcresult` in the work.

The XCTest suite compiles the current source bridge with the UIKit presenter instead of Unity. Cases to check action, cancel, theme, revision changed during present/dismiss, change/cancel pending revision and old owner. The revision case must be able to click Retry of the new dialog and receive the correct owner/index. This is the native bridge check; Unity Player end-to-end requires separate testing.
