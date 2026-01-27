using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace AppRestorer
{
    public class WindowInfo
    {
        public string ExePath { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }
        public int H { get; set; }
    }

    public static class WindowService
    {
        public static List<WindowInfo> Capture()
        {
            var list = new List<WindowInfo>();

            EnumWindows((hWnd, _) =>
            {
                if (!IsWindowVisible(hWnd)) return true;

                if (GetWindowTextLength(hWnd) == 0) return true;

                GetWindowRect(hWnd, out RECT r);
                int w = r.Right - r.Left;
                int h = r.Bottom - r.Top;
                if (w <= 50 || h <= 50) return true;

                GetWindowThreadProcessId(hWnd, out uint pid);

                IntPtr hProcess = OpenProcess(
                    PROCESS_QUERY_LIMITED_INFORMATION,
                    false,
                    (int)pid
                );

                if (hProcess == IntPtr.Zero) return true;

                var sb = new System.Text.StringBuilder(1024);
                int size = sb.Capacity;

                if (QueryFullProcessImageName(hProcess, 0, sb, ref size))
                {
                    string exePath = sb.ToString();

                    if (exePath.EndsWith("AppRestorer.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        CloseHandle(hProcess);
                        return true;
                    }
                    
                    if (!IsUserWindow(exePath, w, h))
                    {
                        CloseHandle(hProcess);
                        return true;
                    }

                    list.Add(new WindowInfo
                    {
                        ExePath = exePath,
                        X = r.Left,
                        Y = r.Top,
                        W = w,
                        H = h
                    });
                }

                CloseHandle(hProcess);

                return true;
            }, IntPtr.Zero);

            return list;
        }

        // ===== WinAPI =====
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(
            IntPtr hWnd,
            IntPtr hWndInsertAfter,
            int X, int Y, int cx, int cy,
            uint uFlags
        );

        [DllImport("user32.dll")]
        static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(
            int dwDesiredAccess,
            bool bInheritHandle,
            int dwProcessId
        );

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool QueryFullProcessImageName(
            IntPtr hProcess,
            int dwFlags,
            System.Text.StringBuilder lpExeName,
            ref int lpdwSize
        );

        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr hObject);

        const int PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        static bool IsUserWindow(string exePath, int w, int h)
        {
            if (string.IsNullOrEmpty(exePath)) return false;

            string exe = exePath.ToLower();

            // Blacklist system / host
            if (
                exe.EndsWith("applicationframehost.exe") ||
                exe.EndsWith("textinputhost.exe") ||
                exe.EndsWith("shellexperiencehost.exe") ||
                exe.EndsWith("searchapp.exe") ||
                exe.EndsWith("setup.exe")
            )
                return false;

            // Explorer nhưng là desktop / taskbar
            if (exe.EndsWith("explorer.exe") && w > 3000)
                return false;

            return true;
        }

        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public static void Save(string path)
        {
            var data = Capture();
            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions
            {
                WriteIndented = true
            });

            File.WriteAllText(path, json);
        }

        public static bool Restore(string path)
        {
            if (!File.Exists(path)) return false;

            var json = File.ReadAllText(path);
            var windows = JsonSerializer.Deserialize<List<WindowInfo>>(json);
            bool success = true;

            foreach (var w in windows)
            {
                try
                {
                    var p = Process.Start(w.ExePath);
                    if (p == null) 
                    {
                        success = false;
                        continue;
                    };

                    for (int i = 0; i < 20; i++)
                    {
                        if (p.MainWindowHandle != IntPtr.Zero)
                        {
                            SetWindowPos(
                                p.MainWindowHandle,
                                IntPtr.Zero,
                                w.X, w.Y, w.W, w.H,
                                0x0040 // SWP_SHOWWINDOW
                            );
                            break;
                        }
                        Thread.Sleep(300);
                    }
                }
                catch {
                    success = false;
                }
            }
            return success;
        }
    }
}
