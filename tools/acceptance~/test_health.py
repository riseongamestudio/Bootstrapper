"""Check the lifetime policy independently of native process timing."""
import copy
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

spec = importlib.util.spec_from_file_location('trace_unity', Path(__file__).with_name('trace_unity.py'))
runner = importlib.util.module_from_spec(spec)
spec.loader.exec_module(runner)


class HealthTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.output = Path(folder.name)
        self.trace = [
            dict(kind='processStarted', pid=10, parentPid=1, image='Unity.exe'),
            dict(kind='processStopped', pid=10, exitKnown=True, timesKnown=True,
                 exitStatus=0, exitedFileTime=200),
            dict(kind='processStarted', pid=20, parentPid=10, image='UnityPackageManager.exe'),
            dict(kind='processStopped', pid=20, exitKnown=True, timesKnown=True,
                 exitStatus=100, exitedFileTime=201)]
        self.summary = dict(kind='summary', rootPid=10, rootExitCode=0,
                            userWindowObservations=0, remainingJobPids=[])

    def assess(self, log=''):
        for name, rows in [('hidden.jsonl', [self.summary]), ('processes.jsonl', self.trace)]:
            (self.output/name).write_text(''.join(json.dumps(dict(data=row))+'\n' for row in rows), encoding='utf-8')
        (self.output/'unity.log').write_text(log, encoding='utf-8')
        return runner.assess(self.output)['result']

    def test_exit_policy_uses_status_acknowledgement_and_native_order(self):
        for status in [0, 1, 7, 100, 0xC0000409]:
            for time in [None, 199, 200, 201]:
                for acknowledged in [False, True]:
                    with self.subTest(status=status, time=time, acknowledged=acknowledged):
                        self.trace[-1].update(exitStatus=status, exitedFileTime=time)
                        expected = (status in (0, 1) and acknowledged) or (status == 100 and time == 201)
                        log = '[Package Manager] Server process was shutdown' if acknowledged else ''
                        self.assertEqual(self.assess(log), 'Passed' if expected else 'Failed')

    def test_ipc_loss_always_overrides_normal_shutdown(self):
        for status in [0, 1, 100]:
            for line in ['IPC stream failed to read (Not connected)',
                         'IPCStream (Upm-10): IPC stream failed to read (Not connected)',
                         'IPCStream (Upm-10): failed to read (Not connected)']:
                with self.subTest(status=status, line=line):
                    self.trace[-1]['exitStatus'] = status
                    self.assertEqual(self.assess('[Package Manager] Server process was shutdown\n'+line), 'Failed')

    def test_missing_native_evidence_cannot_pass(self):
        original = copy.deepcopy(self.trace)
        for index in [1, 3]:
            for field in ['exitKnown', 'timesKnown']:
                with self.subTest(index=index, field=field):
                    self.trace = copy.deepcopy(original)
                    self.trace[index][field] = False
                    self.assertEqual(self.assess(), 'Failed')
        for index in range(4):
            with self.subTest(missing=index):
                self.trace = copy.deepcopy(original)
                del self.trace[index]
                self.assertEqual(self.assess(), 'Failed')

    def test_editor_failure_and_leaked_windows_or_processes_fail(self):
        for field, value in [('rootExitCode', 1), ('userWindowObservations', 1), ('remainingJobPids', [20])]:
            with self.subTest(field=field):
                previous = self.summary[field]
                self.summary[field] = value
                self.assertEqual(self.assess(), 'Failed')
                self.summary[field] = previous

    def test_unrelated_child_failure_does_not_impersonate_upm(self):
        self.trace += [dict(kind='processStarted', pid=30, parentPid=10, image='Worker.exe'),
                       dict(kind='processStopped', pid=30, exitKnown=True, timesKnown=True, exitStatus=7)]
        self.assertEqual(self.assess(), 'Passed')
        self.trace.append(dict(kind='traceError', error='Lost observer evidence'))
        self.assertEqual(self.assess(), 'Failed')

    def test_a_replacement_upm_cannot_hide_a_failed_predecessor(self):
        self.trace += [dict(kind='processStarted', pid=30, parentPid=10, image='UnityPackageManager.exe'),
                       dict(kind='processStopped', pid=30, exitKnown=True, timesKnown=True,
                            exitStatus=100, exitedFileTime=201)]
        for status, time, known in [(0xC0000409, 150, True), (100, 150, True), (0, 150, False)]:
            with self.subTest(status=status, time=time, known=known):
                self.trace[3].update(exitStatus=status, exitedFileTime=time, exitKnown=known)
                self.assertEqual(self.assess('[Package Manager] Server process was shutdown'), 'Failed')
        self.trace[3].update(exitStatus=1, exitedFileTime=150, exitKnown=True)
        self.assertEqual(self.assess('[Package Manager] Server process was shutdown'), 'Passed')


if __name__ == '__main__':
    unittest.main(verbosity=2)
