using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace BootstrapperAcceptance {
    public sealed class ProcessTrace : IDisposable {
        [StructLayout(LayoutKind.Sequential)] struct Completion { public IntPtr key, port; }
        [StructLayout(LayoutKind.Sequential)] struct BasicInfo { public IntPtr status, peb, affinity, priority, pid, parent; }
        [StructLayout(LayoutKind.Sequential)] struct Coord { public short x, y; }
        [StructLayout(LayoutKind.Sequential)] struct ConsoleInfo { public Coord size, cursor; public ushort attributes; public short left, top, right, bottom; public Coord maximum; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateJobObject(IntPtr security, string name);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int kind, ref Completion info, uint length);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool QueryInformationJobObject(IntPtr job, int kind, IntPtr info, uint length, out uint returned);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateIoCompletionPort(IntPtr file, IntPtr port, IntPtr key, uint threads);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetQueuedCompletionStatus(IntPtr port, out uint message, out IntPtr key, out IntPtr value, uint timeout);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetExitCodeProcess(IntPtr process, out uint code);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool IsProcessInJob(IntPtr process, IntPtr job, out bool member);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref uint length);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError = true)] static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
        [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr process, int kind, out BasicInfo info, int length, out int returned);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool AttachConsole(uint pid);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool FreeConsole();
        [DllImport("kernel32.dll", SetLastError = true)] static extern uint GetConsoleProcessList([Out] uint[] processes, uint capacity);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetConsoleScreenBufferInfo(IntPtr console, out ConsoleInfo info);
        [DllImport("kernel32.dll", EntryPoint = "ReadConsoleOutputCharacterW", ExactSpelling = true, SetLastError = true)] static extern bool ReadConsoleOutputCharacter(IntPtr console, IntPtr text, uint count, Coord origin, out uint read);

        sealed class Entry {
            public uint pid;
            public IntPtr handle;
            public bool exited;
            public bool upm;
            public int consoleError;
            public string image;
            public uint parent;
        }

        readonly Dictionary<uint, Entry> processes = new Dictionary<uint, Entry>();
        readonly StreamWriter output;
        readonly JavaScriptSerializer json = new JavaScriptSerializer();
        readonly IntPtr job, port;
        readonly Thread worker;
        readonly uint launcher;
        readonly string directory;
        IntPtr consoleHandle;
        uint consolePid;
        string consoleText;
        bool launcherConsoleDetached;
        volatile bool stopping;
        public bool Failed { get; private set; }

        static Exception Error(string action) { return new Win32Exception(Marshal.GetLastWin32Error(), action); }

        public ProcessTrace(string path) {
            launcher = (uint)Process.GetCurrentProcess().Id;
            directory = Path.GetDirectoryName(Path.GetFullPath(path));
            output = new StreamWriter(path, false, new UTF8Encoding(false));
            output.AutoFlush = true;
            try {
                job = CreateJobObject(IntPtr.Zero, null);
                if (job == IntPtr.Zero) throw Error("CreateJobObject trace");
                port = CreateIoCompletionPort(new IntPtr(-1), IntPtr.Zero, IntPtr.Zero, 1);
                if (port == IntPtr.Zero) throw Error("CreateIoCompletionPort trace");
                var completion = new Completion { key = new IntPtr(1), port = port };
                if (!SetInformationJobObject(job, 7, ref completion, (uint)Marshal.SizeOf(completion))) throw Error("Associate trace port");
                // This observer job sets no limits and never terminates processes.
                if (!AssignProcessToJobObject(job, Process.GetCurrentProcess().Handle)) throw Error("Assign launcher to trace job");
                Write(new { kind = "traceStarted", launcherPid = launcher, source = "job completion port and retained process handles" });
                worker = new Thread(Observe);
                worker.IsBackground = true;
                worker.Start();
            } catch {
                if (port != IntPtr.Zero) CloseHandle(port);
                if (job != IntPtr.Zero) CloseHandle(job);
                output.Dispose();
                throw;
            }
        }

        void Write(object value) {
            output.WriteLine(json.Serialize(new { observedUtc = DateTime.UtcNow.ToString("o"), data = value }));
        }

        void Open(uint pid) {
            if (pid == launcher || processes.ContainsKey(pid)) return;
            IntPtr handle = OpenProcess(0x101000, false, pid);
            if (handle == IntPtr.Zero) {
                Write(new { kind = "processOpenFailed", pid = pid, error = Marshal.GetLastWin32Error() });
                return;
            }
            bool member;
            if (!IsProcessInJob(handle, job, out member) || !member) {
                CloseHandle(handle);
                Write(new { kind = "processMembershipUnknown", pid = pid });
                return;
            }
            // A retained handle prevents this PID from being reused during the run.
            var entry = new Entry { pid = pid, handle = handle };
            processes.Add(pid, entry);
            BasicInfo basic; int returned;
            bool parentKnown = NtQueryInformationProcess(handle, 0, out basic, Marshal.SizeOf(typeof(BasicInfo)), out returned) == 0;
            var image = new StringBuilder(32768); uint length = (uint)image.Capacity;
            bool imageKnown = QueryFullProcessImageName(handle, 0, image, ref length);
            entry.image = imageKnown ? image.ToString() : null;
            entry.parent = unchecked((uint)basic.parent.ToInt64());
            entry.upm = imageKnown && String.Equals(Path.GetFileName(image.ToString()), "UnityPackageManager.exe", StringComparison.OrdinalIgnoreCase);
            long created, exited, kernel, user;
            bool timesKnown = GetProcessTimes(handle, out created, out exited, out kernel, out user);
            Write(new { kind = "processStarted", pid = pid, parentPid = basic.parent.ToInt64(), parentKnown = parentKnown,
                image = imageKnown ? image.ToString() : null, timesKnown = timesKnown, createdFileTime = created, inTraceJob = true });
        }

        void ReadConsole(Entry entry) {
            Entry parent;
            if (!processes.TryGetValue(entry.parent, out parent) || !String.Equals(Path.GetFileName(parent.image), "Unity.exe", StringComparison.OrdinalIgnoreCase)) return;
            if (consolePid == 0 && WaitForSingleObject(entry.handle, 0) != 0) {
                // Detach only after Unity and UPM have inherited their original startup consoles.
                if (!launcherConsoleDetached) {
                    Write(new { kind = "launcherConsoleDetached", success = FreeConsole() });
                    launcherConsoleDetached = true;
                }
                if (!AttachConsole(entry.pid)) {
                    int error = Marshal.GetLastWin32Error();
                    if (error != entry.consoleError) Write(new { kind = "consoleAttachPending", pid = entry.pid, error = error });
                    entry.consoleError = error;
                    return;
                }
                var clients = new uint[256];
                uint clientCount = GetConsoleProcessList(clients, (uint)clients.Length);
                bool ownConsole = clientCount > 0 && clientCount <= clients.Length;
                for (uint i = 0; i < Math.Min(clientCount, (uint)clients.Length); ++i) {
                    if (clients[i] != launcher && !processes.ContainsKey(clients[i])) ownConsole = false;
                }
                if (!ownConsole) {
                    FreeConsole();
                    Write(new { kind = "consoleRejected", pid = entry.pid, reason = "Console contains a process outside this trace job." });
                    return;
                }
                consoleHandle = CreateFile("CONOUT$", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (consoleHandle == new IntPtr(-1)) { consoleHandle = IntPtr.Zero; FreeConsole(); return; }
                consolePid = entry.pid;
                Write(new { kind = "consoleAttached", pid = entry.pid });
            }
            if (consolePid != entry.pid) return;
            ConsoleInfo info;
            if (!GetConsoleScreenBufferInfo(consoleHandle, out info)) return;
            var origin = new Coord { x = 0, y = (short)Math.Max(0, info.cursor.y - 200) };
            uint count = (uint)Math.Min(1048576, info.size.x * (info.cursor.y - origin.y + 1));
            string current; uint read;
            IntPtr text = Marshal.AllocHGlobal(checked((int)count * 2));
            try {
                if (!ReadConsoleOutputCharacter(consoleHandle, text, count, origin, out read)) return;
                if (read > count) throw new InvalidOperationException("Console read exceeded the supplied buffer.");
                current = Marshal.PtrToStringUni(text, (int)read);
            } finally { Marshal.FreeHGlobal(text); }
            if (current == consoleText) return;
            consoleText = current;
            Write(new { kind = "consoleRead", pid = entry.pid, columns = info.size.x, rows = info.size.y,
                cursorX = info.cursor.x, cursorY = info.cursor.y, requested = count, read = read });
            File.WriteAllText(Path.Combine(directory, "upm-console-" + entry.pid + ".txt"), current, new UTF8Encoding(false));
        }

        void DetachConsole() {
            if (consoleHandle != IntPtr.Zero) { CloseHandle(consoleHandle); consoleHandle = IntPtr.Zero; }
            if (consolePid != 0) { FreeConsole(); consolePid = 0; consoleText = null; }
        }

        void Sample() {
            int capacity = 256;
            while (true) {
                int size = 8 + capacity * IntPtr.Size; IntPtr memory = Marshal.AllocHGlobal(size);
                try {
                    uint returned;
                    if (!QueryInformationJobObject(job, 3, memory, (uint)size, out returned)) {
                        if (Marshal.GetLastWin32Error() == 234) { capacity *= 2; continue; }
                        throw Error("Query trace job processes");
                    }
                    int count = Marshal.ReadInt32(memory, 4);
                    for (int i = 0; i < count; ++i) Open(unchecked((uint)Marshal.ReadIntPtr(memory, 8 + i * IntPtr.Size).ToInt64()));
                    break;
                } finally { Marshal.FreeHGlobal(memory); }
            }
            foreach (var entry in processes.Values) {
                if (entry.upm && !entry.exited) ReadConsole(entry);
                if (entry.exited || WaitForSingleObject(entry.handle, 0) != 0) continue;
                uint code; long created, exited, kernel, user;
                bool known = GetExitCodeProcess(entry.handle, out code);
                bool timesKnown = GetProcessTimes(entry.handle, out created, out exited, out kernel, out user);
                entry.exited = true;
                if (consolePid == entry.pid) DetachConsole();
                Write(new { kind = "processStopped", pid = entry.pid, exitKnown = known, exitStatus = code,
                    timesKnown = timesKnown, createdFileTime = created, exitedFileTime = exited });
            }
        }

        void Observe() {
            try {
                do {
                    uint message; IntPtr key, value;
                    if (GetQueuedCompletionStatus(port, out message, out key, out value, 10)) {
                        uint pid = unchecked((uint)value.ToInt64());
                        Write(new { kind = "jobNotification", message = message, pid = pid });
                        if (message == 6) Open(pid);
                    } else if (Marshal.GetLastWin32Error() != 258) throw Error("Read trace completion port");
                    Sample();
                } while (!stopping);
                Sample();
            } catch (Exception error) {
                Failed = true;
                Write(new { kind = "traceError", error = error.ToString() });
            }
        }

        public void Dispose() {
            stopping = true;
            worker.Join();
            DetachConsole();
            foreach (var entry in processes.Values) {
                Write(new { kind = "processFinal", pid = entry.pid, signaled = WaitForSingleObject(entry.handle, 0) == 0, exitObserved = entry.exited });
                CloseHandle(entry.handle);
            }
            Write(new { kind = "traceStopped", launcherPid = launcher, ownedCount = processes.Count });
            CloseHandle(port);
            CloseHandle(job);
            output.Dispose();
        }
    }
}