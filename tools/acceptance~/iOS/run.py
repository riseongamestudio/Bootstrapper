"""Run the native decision regression tests on a dedicated iOS simulator (macOS)."""
from pathlib import Path
import argparse
import json
import shutil
import subprocess
import sys
import traceback


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--work', type=Path, required=True)
    parser.add_argument('--device-type', required=True)
    parser.add_argument('--runtime', required=True)
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[3]
    work = args.work.resolve()
    if work == root or root in work.parents:
        raise ValueError('Use a work directory outside the package repository.')
    work.mkdir(parents=True, exist_ok=True)
    harness = Path(__file__).resolve().parent
    for name in ['main.mm', 'ProbeTests.m', 'UnityInterface.h']:
        shutil.copy2(harness / name, work / name)
    shutil.copytree(harness / 'BootProbe.xcodeproj', work / 'BootProbe.xcodeproj', dirs_exist_ok=True)
    shutil.copy2(root / 'Runtime/Decisions/iOS/RiseOnBoot.mm', work / 'RiseOnBoot.mm')
    device = None
    code = 1
    try:
        device = subprocess.check_output(['xcrun', 'simctl', 'create', 'impl-bootstrapper-regression', args.device_type, args.runtime], text=True, timeout=30).strip()
        subprocess.run(['xcrun', 'simctl', 'boot', device], check=True, timeout=30)
        subprocess.run(['xcrun', 'simctl', 'bootstatus', device, '-b'], check=True, timeout=120)
        command = ['xcodebuild', '-project', str(work / 'BootProbe.xcodeproj'), '-scheme', 'BootProbe', '-configuration', 'Debug', '-destination', 'platform=iOS Simulator,id=' + device, '-derivedDataPath', str(work / 'DerivedData'), '-resultBundlePath', str(work / 'Results'), '-collect-test-diagnostics', 'never', '-parallel-testing-enabled', 'NO', 'test', 'CODE_SIGNING_ALLOWED=NO']
        with (work / 'xcode.log').open('w') as output:
            code = subprocess.run(command, stdout=output, stderr=subprocess.STDOUT, timeout=600).returncode
    finally:
        if device:
            subprocess.run(['xcrun', 'simctl', 'shutdown', device], check=False, timeout=30)
            subprocess.run(['xcrun', 'simctl', 'delete', device], check=True, timeout=30)
        (work / 'exit.json').write_text(json.dumps({'exit': code, 'device': device}, indent=2))
    return code


if __name__ == '__main__':
    try:
        sys.exit(main())
    except Exception:
        traceback.print_exc()
        sys.exit(1)
