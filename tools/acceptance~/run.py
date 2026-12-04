"""Run the Bootstrapper acceptance probes in an isolated, locally copied Unity project."""
from pathlib import Path
import argparse
import json
import os
import shutil
import subprocess


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--project', type=Path, required=True)
    parser.add_argument('--unity', type=Path, required=True)
    parser.add_argument('--case', choices=['lifecycle', 'targets', 'addressables', 'template', 'sandbox', 'settings'], required=True)
    parser.add_argument('--timeout', type=int, default=600)
    args = parser.parse_args()
    project = args.project.resolve()
    root = Path(__file__).resolve().parents[2]
    if project == root or root in project.parents:
        raise ValueError('Use an isolated project outside the package repository.')
    manifest = json.loads((project/'Packages/manifest.json').read_text(encoding='utf-8-sig'))
    location = manifest['dependencies']['com.riseon.bootstrapper']
    if not location.startswith('file:'):
        raise ValueError('Use a sandbox with a local package copy.')
    package = (project/'Packages'/location[5:]).resolve()
    if project not in package.parents:
        raise ValueError('The Bootstrapper package must be copied inside the isolated project.')
    if args.timeout <= 0:
        raise ValueError('Use a positive timeout.')
    cases = {
        'lifecycle': [('LifecycleProbe', 'Run'), ('SceneCancellationProbe', 'Run')],
        'targets': [('PlayerCompileProbe', 'Run'), ('PlayerCompileProbe', 'Run', '-bootIOS')],
        'addressables': [('AddressablesProbe', 'Run')],
        'template': [('TemplateProbe', 'Generate'), ('TemplateProbe', 'Verify')],
        'sandbox': [('SandboxCompileProbe', 'Run')],
        'settings': [('BootBatchProbe', 'Run')],
    }
    steps = cases[args.case]
    scripts = {step[0] + '.cs' for step in steps}
    if args.case == 'lifecycle':
        shutil.copy2(Path(__file__).with_name('LifecycleFixture.cs'), project/'Assets/LifecycleFixture.cs')
    editor = project/'Assets/Editor'
    editor.mkdir(parents=True, exist_ok=True)
    for name in scripts:
        shutil.copy2(Path(__file__).with_name(name), editor/name)
    for index, step in enumerate(steps):
        log = project.parent/(project.name+'-'+args.case+'-'+str(index)+'.log')
        command = [str(args.unity), '-batchmode', '-projectPath', str(project), '-logFile', str(log), '-executeMethod', step[0]+'.'+step[1], *step[2:]]
        if args.case != 'settings':
            command.append('-nographics')
        with log.with_suffix('.stdout.log').open('wb') as output:
            process = subprocess.Popen(command, stdout=output, stderr=subprocess.STDOUT, creationflags=subprocess.CREATE_NO_WINDOW if os.name == 'nt' else 0)
            try:
                code = process.wait(args.timeout)
            except subprocess.TimeoutExpired:
                if os.name == 'nt':
                    subprocess.run(['taskkill', '/PID', str(process.pid), '/T', '/F'], check=False, timeout=30, capture_output=True)
                else:
                    process.kill()
                raise
        print(json.dumps({'case': args.case, 'method': step[0]+'.'+step[1], 'exit': code, 'log': str(log)}), flush=True)
        if code:
            raise SystemExit(code)


if __name__ == '__main__':
    main()
