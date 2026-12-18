using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

// Godot may show its window again during a settings test. Never attach it
// to the user's desktop, even if desktop creation or process startup fails.
public static class GreyhavenTestDesktop
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfo
    {
        public int size;
        public string reserved, desktop, title;
        public int x, y, width, height, columns, rows, fill, flags;
        public short show, reservedSize;
        public IntPtr reservedData, stdin, stdout, stderr;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInfo
    {
        public IntPtr process, thread;
        public int processId, threadId;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode,
        uint flags, uint access, IntPtr attributes);
    [DllImport("user32.dll")]
    static extern bool CloseDesktop(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcess(string application, StringBuilder commandLine,
        IntPtr processSecurity, IntPtr threadSecurity, bool inheritHandles, uint flags,
        IntPtr environment, string directory, ref StartupInfo startup, out ProcessInfo child);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetExitCodeProcess(IntPtr handle, out int exitCode);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool TerminateProcess(IntPtr handle, uint code);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);

    public static int Run(string exe, string arguments, uint timeoutMs)
    {
        var startup = new StartupInfo {
            size = Marshal.SizeOf(typeof(StartupInfo)),
            desktop = "GreyhavenTest-" + Guid.NewGuid().ToString("N")
        };
        const uint GENERIC_ALL = 0x10000000;
        const uint CREATE_NO_WINDOW = 0x08000000, BELOW_NORMAL_PRIORITY_CLASS = 0x4000;
        var desktop = CreateDesktop(startup.desktop, IntPtr.Zero, IntPtr.Zero, 0, GENERIC_ALL, IntPtr.Zero);
        if (desktop == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            ProcessInfo child;
            var command = new StringBuilder("\"" + exe + "\" " + arguments);
            if (!CreateProcess(exe, command, IntPtr.Zero, IntPtr.Zero, false,
                CREATE_NO_WINDOW | BELOW_NORMAL_PRIORITY_CLASS, IntPtr.Zero,
                Path.GetDirectoryName(exe), ref startup, out child))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            CloseHandle(child.thread);
            try
            {
                uint result = WaitForSingleObject(child.process, timeoutMs);
                if (result == 258) // WAIT_TIMEOUT
                {
                    if (!TerminateProcess(child.process, 124)) throw new Win32Exception(Marshal.GetLastWin32Error());
                    WaitForSingleObject(child.process, 5000);
                    throw new TimeoutException("Godot UI check timed out.");
                }
                int code;
                if (result != 0 || !GetExitCodeProcess(child.process, out code))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                return code;
            }
            finally { CloseHandle(child.process); }
        }
        finally { CloseDesktop(desktop); }
    }
}
