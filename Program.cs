using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Overcapped_Optimizer.Core;
using Overcapped_Optimizer.Helpers;

namespace Overcapped_Optimizer
{
    internal static class Program
    {
        private const string SingleInstanceMutexName = @"Local\OvercappedOptimizer_SingleInstance_v1";
        private const string HandoffArgPrefix = "--handoff-pid=";
        private const int SW_RESTORE = 9;
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        internal static readonly uint WM_SHOW_EXISTING_INSTANCE =
            RegisterWindowMessage("OvercappedOptimizer_ShowExistingInstance_v1");

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            ApplicationConfiguration.Initialize();
            AppSettings.Load();

            int? handoffPid = ParseHandoffPid(args);
            WaitBrieflyForHandoffExit(handoffPid);

            Mutex? instanceMutex = null;
            bool acquired = TryAcquireSingleInstanceMutex(out instanceMutex);
            IntPtr otherWindowHandle = IntPtr.Zero;

            if (!acquired || HasOtherRunningInstance(handoffPid, out otherWindowHandle))
            {
                ReleaseAndDisposeMutex(ref instanceMutex);

                if (WM_SHOW_EXISTING_INSTANCE != 0)
                    PostMessage(HWND_BROADCAST, WM_SHOW_EXISTING_INSTANCE, IntPtr.Zero, IntPtr.Zero);

                if (acquired && otherWindowHandle != IntPtr.Zero)
                {
                    ShowWindow(otherWindowHandle, SW_RESTORE);
                    SetForegroundWindow(otherWindowHandle);
                }

                MessageBox.Show(
                    "Overcapped PC Gaming Optimizer is already running.\n\nThe active Overcapped PC Gaming Optimizer has been brought to the front (or check the system tray).",
                    "Overcapped Optimizer",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            try
            {
                bool skipAutoElevate = Array.Exists(
                    args, a => a.Equals("--no-elevate", StringComparison.OrdinalIgnoreCase));

                if (AppSettings.Current.StartAsAdmin && !skipAutoElevate && !Optimizer.IsAdministrator())
                {
                    ReleaseAndDisposeMutex(ref instanceMutex);

                    if (TryRestartAsAdministrator(args))
                        return;

                    if (!TryAcquireSingleInstanceMutex(out instanceMutex))
                        return;
                }

                Application.Run(new MainFrm());
            }
            finally
            {
                ReleaseAndDisposeMutex(ref instanceMutex);
            }
        }

        private static bool HasOtherRunningInstance(int? ignoredPid, out IntPtr otherMainWindow)
        {
            otherMainWindow = IntPtr.Zero;
            int ownPid = Environment.ProcessId;
            string currentName;

            try
            {
                using Process current = Process.GetCurrentProcess();
                currentName = current.ProcessName;
            }
            catch
            {
                return false;
            }

            Process[] matches = Process.GetProcessesByName(currentName);
            bool foundOther = false;

            foreach (Process p in matches)
            {
                try
                {
                    if (p.Id == ownPid || (ignoredPid.HasValue && p.Id == ignoredPid.Value))
                        continue;

                    if (!p.HasExited)
                    {
                        foundOther = true;
                        if (otherMainWindow == IntPtr.Zero && p.MainWindowHandle != IntPtr.Zero)
                            otherMainWindow = p.MainWindowHandle;
                    }
                }
                catch
                {
                    foundOther = true;
                }
                finally
                {
                    p.Dispose();
                }
            }

            return foundOther;
        }

        private static int? ParseHandoffPid(string[] args)
        {
            foreach (string arg in args)
            {
                if (arg.StartsWith(HandoffArgPrefix, StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(arg[HandoffArgPrefix.Length..], out int pid) &&
                    pid > 0)
                {
                    return pid;
                }
            }
            return null;
        }

        private static void WaitBrieflyForHandoffExit(int? handoffPid)
        {
            if (!handoffPid.HasValue) return;
            try
            {
                using Process parent = Process.GetProcessById(handoffPid.Value);
                parent.WaitForExit(2000);
            }
            catch
            {
                // Already exited
            }
        }

        private static bool TryAcquireSingleInstanceMutex(out Mutex? mutex)
        {
            mutex = null;
            try
            {
                var m = new Mutex(initiallyOwned: true, name: SingleInstanceMutexName, out bool createdNew);
                if (!createdNew)
                {
                    m.Dispose();
                    return false;
                }

                mutex = m;
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                return true;
            }
        }

        private static void ReleaseAndDisposeMutex(ref Mutex? mutex)
        {
            if (mutex == null) return;
            try { mutex.ReleaseMutex(); } catch { }
            try { mutex.Dispose(); } catch { }
            mutex = null;
        }

        private static bool TryRestartAsAdministrator(string[] args)
        {
            try
            {
                string exePath = !string.IsNullOrWhiteSpace(Environment.ProcessPath)
                    ? Environment.ProcessPath
                    : Application.ExecutablePath;

                var forwardedArgs = args
                    .Where(a => !a.StartsWith(HandoffArgPrefix, StringComparison.OrdinalIgnoreCase))
                    .Append($"{HandoffArgPrefix}{Environment.ProcessId}")
                    .Select(a => a.Contains(' ') ? $"\"{a}\"" : a);

                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    WorkingDirectory = AppContext.BaseDirectory,
                    Arguments = string.Join(" ", forwardedArgs),
                    UseShellExecute = true,
                    Verb = "runas"
                };

                Process.Start(psi);
                return true;
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                ExceptionHandler.LogMessage("[Startup] UAC prompt canceled by user, continued in standard mode.");
                return false;
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                return false;
            }
        }
    }
}