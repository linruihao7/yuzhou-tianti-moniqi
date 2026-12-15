# Private-desktop rendering for the test client only. The client saves its own viewport.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string] $Exe,
    [AllowEmptyCollection()][string[]] $Arguments = @(),
    [ValidateRange(1, 86400)][int] $Timeout = 90
)

$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
    throw 'Offscreen rendering requires a Windows desktop. No process was started.'
}
$application = Get-Item -LiteralPath $Exe -ErrorAction Stop
if ($application -isnot [System.IO.FileInfo] -or $application.Extension -ne '.exe') {
    throw 'An existing Windows executable is required.'
}

if (-not ('Cosmos.OffscreenRenderer' -as [type])) {
    Add-Type -Language CSharp -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Cosmos
{
    public static class OffscreenRenderer
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct StartupInfo
        {
            public uint cb;
            public string reserved, desktop, title;
            public uint x, y, width, height, columns, rows, fill, flags;
            public ushort showWindow, reservedSize;
            public IntPtr reservedBytes, stdIn, stdOut, stdErr;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInfo
        {
            public IntPtr process, thread;
            public uint processId, threadId;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetProcessWindowStation();
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetUserObjectInformationW(IntPtr handle, int index, StringBuilder data,
            int bytes, out int requiredBytes);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr devmode,
            uint flags, uint access, IntPtr security);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool CloseDesktop(IntPtr desktop);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcessW(string exe, StringBuilder commandLine,
            IntPtr processSecurity, IntPtr threadSecurity, bool inheritHandles, uint creationFlags,
            IntPtr environment, string directory, ref StartupInfo startup, out ProcessInfo process);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetExitCodeProcess(IntPtr process, out uint code);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateProcess(IntPtr process, uint code);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        private static Exception Failure(string operation)
        {
            var error = new Win32Exception(Marshal.GetLastWin32Error());
            return new InvalidOperationException(operation + " failed (" + error.NativeErrorCode +
                "): " + error.Message, error);
        }

        // Win32 argv quoting. Keep backslashes literal unless followed by a quote.
        private static string Quote(string value)
        {
            if (value == null || value.IndexOf('\0') >= 0)
                throw new ArgumentException("Null argument or embedded NUL.");
            var text = new StringBuilder().Append('"');
            int slashes = 0;
            foreach (char c in value)
            {
                if (c == '\\') { slashes++; continue; }
                text.Append('\\', c == '"' ? 2 * slashes + 1 : slashes).Append(c);
                slashes = 0;
            }
            return text.Append('\\', 2 * slashes).Append('"').ToString();
        }

        public static void Run(string exe, string directory, string[] arguments, int timeout)
        {
            var line = new StringBuilder(Quote(exe));
            foreach (string argument in arguments) line.Append(' ').Append(Quote(argument));
            var station = GetProcessWindowStation();
            if (station == IntPtr.Zero) throw Failure("GetProcessWindowStation");
            var stationName = new StringBuilder(512);
            int bytes;
            const int UOI_NAME = 2;
            if (!GetUserObjectInformationW(station, UOI_NAME, stationName, stationName.Capacity * 2, out bytes))
                throw Failure("GetUserObjectInformationW");
            if (stationName.Length == 0) throw new InvalidOperationException("Window station has no name.");

            string name = "CosmosRender_" + Guid.NewGuid().ToString("N");
            const uint DESKTOP_CREATEWINDOW = 0x0002;
            IntPtr desktop = CreateDesktopW(name, IntPtr.Zero, IntPtr.Zero, 0, DESKTOP_CREATEWINDOW, IntPtr.Zero);
            if (desktop == IntPtr.Zero) throw Failure("CreateDesktopW");
            try
            {
                // Never switch desktops or bind the calling thread to the new one.
                const uint STARTF_USESHOWWINDOW = 1, CREATE_NO_WINDOW = 0x08000000, BELOW_NORMAL = 0x4000;
                var startup = new StartupInfo {
                    cb = (uint)Marshal.SizeOf(typeof(StartupInfo)),
                    desktop = stationName.ToString() + "\\" + name,
                    flags = STARTF_USESHOWWINDOW,
                    showWindow = 0 // SW_HIDE
                };
                ProcessInfo child;
                if (!CreateProcessW(exe, line, IntPtr.Zero, IntPtr.Zero, false,
                        CREATE_NO_WINDOW | BELOW_NORMAL, IntPtr.Zero, directory, ref startup, out child))
                    throw Failure("CreateProcessW on private desktop");

                try
                {
                    const uint WAIT_TIMEOUT = 258, WAIT_OBJECT_0 = 0;
                    uint wait = WaitForSingleObject(child.process, (uint)timeout * 1000);
                    if (wait != WAIT_OBJECT_0)
                    {
                        Exception reason = wait == WAIT_TIMEOUT
                            ? (Exception)new TimeoutException("Offscreen renderer exceeded " + timeout + " seconds.")
                            : Failure("WaitForSingleObject");
                        // Use only the original child handle. A recycled PID cannot affect any other process.
                        if (!TerminateProcess(child.process, WAIT_TIMEOUT) && WaitForSingleObject(child.process, 0) != WAIT_OBJECT_0)
                            throw new InvalidOperationException("Unable to stop the offscreen renderer.", reason);
                        if (WaitForSingleObject(child.process, 5000) != WAIT_OBJECT_0)
                            throw new InvalidOperationException("Renderer termination has not completed.", reason);
                        throw reason;
                    }
                    uint exit;
                    if (!GetExitCodeProcess(child.process, out exit)) throw Failure("GetExitCodeProcess");
                    if (exit != 0)
                        throw new InvalidOperationException("Offscreen renderer exited with " + exit + " (0x" + exit.ToString("X8") + ").");
                }
                finally
                {
                    CloseHandle(child.thread);
                    CloseHandle(child.process);
                }
            }
            finally
            {
                CloseDesktop(desktop);
            }
        }
    }
}
'@
}

[Cosmos.OffscreenRenderer]::Run($application.FullName, $application.DirectoryName, $Arguments, $Timeout)
