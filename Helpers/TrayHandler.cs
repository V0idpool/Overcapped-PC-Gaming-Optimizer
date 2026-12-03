using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Overcapped_Optimizer;
using Overcapped_Optimizer.Core;
using Overcapped_Optimizer.Helpers;
using Overcapped_Optimizer.Models;

namespace Overcapped_Optimizer.Helpers
{
    public static class TrayHandler
    {
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint TOKEN_ASSIGN_PRIMARY = 0x0001;
        private const uint TOKEN_DUPLICATE = 0x0002;
        private const uint TOKEN_QUERY = 0x0008;
        private const uint TOKEN_ADJUST_DEFAULT = 0x0080;
        private const uint TOKEN_ADJUST_SESSIONID = 0x0100;
        private const int SecurityImpersonation = 2;
        private const int TokenPrimary = 1;

        [DllImport("user32.dll")]
        private static extern IntPtr GetShellWindow();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool DuplicateTokenEx(
            IntPtr hExistingToken,
            uint dwDesiredAccess,
            IntPtr lpTokenAttributes,
            int ImpersonationLevel,
            int TokenType,
            out IntPtr phNewToken);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcessWithTokenW(
            IntPtr hToken,
            uint dwLogonFlags,
            string? lpApplicationName,
            string? lpCommandLine,
            uint dwCreationFlags,
            IntPtr lpEnvironment,
            string? lpCurrentDirectory,
            ref STARTUPINFOW lpStartupInfo,
            out PROCESS_INFORMATION lpProcessInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFOW
        {
            public int cb;
            public string? lpReserved;
            public string? lpDesktop;
            public string? lpTitle;
            public int dwX;
            public int dwY;
            public int dwXSize;
            public int dwYSize;
            public int dwXCountChars;
            public int dwYCountChars;
            public int dwFillAttribute;
            public int dwFlags;
            public short wShowWindow;
            public short cbReserved2;
            public IntPtr lpReserved2;
            public IntPtr hStdInput;
            public IntPtr hStdOutput;
            public IntPtr hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public IntPtr hProcess;
            public IntPtr hThread;
            public int dwProcessId;
            public int dwThreadId;
        }

        public static void HideFormToTray()
        {
            if (MainFrm.Instance == null || MainFrm.Instance.sysTrayIcon == null) return;

            MainFrm.Instance.ExitHotkeyOverlayMode();
            MainFrm.Instance.Hide();
            MainFrm.Instance.ShowInTaskbar = false;
            MainFrm.Instance.sysTrayIcon.Visible = true;
            MainFrm.Instance.sysTrayIcon.BalloonTipTitle = "Overcapped Optimizer";
            MainFrm.Instance.sysTrayIcon.BalloonTipText = "Monitoring games and running in the background...";
            MainFrm.Instance.sysTrayIcon.BalloonTipIcon = ToolTipIcon.Info;
            MainFrm.Instance.sysTrayIcon.ShowBalloonTip(3000);
        }

        public static void ShowFormFromTray()
        {
            if (MainFrm.Instance == null) return;

            MainFrm.Instance.ExitHotkeyOverlayMode();
            MainFrm.Instance.Show();
            MainFrm.Instance.WindowState = FormWindowState.Normal;
            MainFrm.Instance.ShowInTaskbar = true;
            if (MainFrm.Instance.sysTrayIcon != null)
                MainFrm.Instance.sysTrayIcon.Visible = false;
            MainFrm.Instance.BringToFront();
            MainFrm.Instance.Activate();
        }

        public static void LaunchGame(GameProfile? game)
        {
            if (game == null)
            {
                MessageBox.Show("Select or scan a game on the Dashboard first.", "No Game Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!string.IsNullOrWhiteSpace(game.ProcessNameWithoutExtension) &&
                Process.GetProcessesByName(game.ProcessNameWithoutExtension).Length > 0)
            {
                MessageBox.Show($"{game.Name} is already running.", "Game Already Running", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                if (TryLaunchViaStorefront(game))
                    return;

                string exeToLaunch = !string.IsNullOrWhiteSpace(game.LaunchExecutablePath) && File.Exists(game.LaunchExecutablePath)
                    ? game.LaunchExecutablePath
                    : game.ExecutablePath;

                if (string.IsNullOrWhiteSpace(exeToLaunch) || !File.Exists(exeToLaunch))
                {
                    MessageBox.Show($"Could not find executable for {game.Name}:\n{exeToLaunch}", "Executable Not Found", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                string workingDir = Path.GetDirectoryName(exeToLaunch) ?? game.InstallDirectory;
                LaunchProcessStandardUser(exeToLaunch, workingDir, game.LaunchArguments);
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                MessageBox.Show($"Failed to launch {game.Name}: {ex.Message}", "Launch Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static bool TryLaunchViaStorefront(GameProfile game)
        {
            string args = game.LaunchArguments?.Trim() ?? string.Empty;

            switch (game.Launcher)
            {
                case GameLauncherSource.Steam:
                    {
                        string? appId = EnsureLauncherAppId(game, () => GameScanner.TryResolveSteamAppId(game.InstallDirectory));
                        if (string.IsNullOrWhiteSpace(appId)) return false;

                        if (!string.IsNullOrEmpty(args))
                        {
                            string? steamDir = GameScanner.GetSteamInstallPath();
                            string steamExe = !string.IsNullOrWhiteSpace(steamDir) ? Path.Combine(steamDir, "steam.exe") : string.Empty;

                            if (File.Exists(steamExe))
                            {
                                LaunchProcessStandardUser(steamExe, steamDir, $"-applaunch {appId} {args}");
                                return true;
                            }
                        }

                        LaunchProcessStandardUser($"steam://rungameid/{appId}");
                        return true;
                    }

                case GameLauncherSource.Epic:
                    {
                        string? appId = EnsureLauncherAppId(game, () => GameScanner.TryResolveEpicAppId(game.InstallDirectory));
                        if (string.IsNullOrWhiteSpace(appId) || !GameScanner.IsUriProtocolRegistered("com.epicgames.launcher"))
                            return false;

                        string epicUri = $"com.epicgames.launcher://apps/{Uri.EscapeDataString(appId)}?action=launch&silent=true";
                        LaunchProcessStandardUser(epicUri);
                        return true;
                    }

                case GameLauncherSource.EaApp:
                    {
                        string? offerIds = EnsureLauncherAppId(game, () => GameScanner.TryResolveEaOfferIds(game.InstallDirectory));
                        if (string.IsNullOrWhiteSpace(offerIds) || !GameScanner.IsUriProtocolRegistered("origin2"))
                            return false;

                        string eaUri = $"origin2://game/launch?offerIds={Uri.EscapeDataString(offerIds)}";
                        if (!string.IsNullOrEmpty(args))
                            eaUri += $"&cmdParams={Uri.EscapeDataString(args)}";

                        LaunchProcessStandardUser(eaUri);
                        return true;
                    }

                case GameLauncherSource.Gog:
                    {
                        string? gameId = EnsureLauncherAppId(game, () => GameScanner.TryResolveGogGameId(game.InstallDirectory));
                        string? galaxyExe = GameScanner.GetGogGalaxyExePath();
                        if (string.IsNullOrWhiteSpace(gameId) || string.IsNullOrWhiteSpace(galaxyExe))
                            return false;

                        string gogArgs = $"/command=runGame /gameId={gameId} /path=\"{game.InstallDirectory}\"";
                        LaunchProcessStandardUser(galaxyExe, Path.GetDirectoryName(galaxyExe), gogArgs);
                        return true;
                    }

                case GameLauncherSource.BattleNet:
                    {
                        string? code = EnsureLauncherAppId(game, () => GameScanner.TryResolveBattleNetCode(game.InstallDirectory, game.Name));
                        string? bnetExe = GameScanner.GetBattleNetExePath();
                        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(bnetExe))
                            return false;

                        LaunchProcessStandardUser(bnetExe, Path.GetDirectoryName(bnetExe), $"--exec=\"launch {code}\"");
                        return true;
                    }

                case GameLauncherSource.Xbox:
                    {
                        string? aumid = EnsureLauncherAppId(game, () => GameScanner.TryResolveXboxAumid(game.InstallDirectory));
                        if (string.IsNullOrWhiteSpace(aumid))
                            return false;

                        Process.Start(new ProcessStartInfo("explorer.exe", $"shell:AppsFolder\\{aumid}")
                        {
                            UseShellExecute = true
                        });
                        return true;
                    }

                case GameLauncherSource.Ubisoft:
                    {
                        string? gameId = game.LauncherAppId?.Trim();
                        if (string.IsNullOrWhiteSpace(gameId) || !GameScanner.IsUriProtocolRegistered("uplay"))
                            return false;

                        LaunchProcessStandardUser($"uplay://launch/{Uri.EscapeDataString(gameId)}/0");
                        return true;
                    }

                default:
                    return false;
            }
        }

        private static string? EnsureLauncherAppId(GameProfile game, Func<string?> resolver)
        {
            if (!string.IsNullOrWhiteSpace(game.LauncherAppId))
                return game.LauncherAppId.Trim();

            string? resolved = resolver();
            if (!string.IsNullOrWhiteSpace(resolved))
            {
                game.LauncherAppId = resolved.Trim();
                AppSettings.Save();
            }

            return resolved;
        }

        public static void LaunchProcessStandardUser(string targetPathOrUri, string? workingDirectory = null, string? arguments = null)
        {
            string safeArgs = arguments?.Trim() ?? string.Empty;

            if (!Optimizer.IsAdministrator())
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = targetPathOrUri,
                    Arguments = safeArgs,
                    WorkingDirectory = !string.IsNullOrWhiteSpace(workingDirectory) && Directory.Exists(workingDirectory)
                        ? workingDirectory
                        : (File.Exists(targetPathOrUri) ? Path.GetDirectoryName(targetPathOrUri) ?? "" : ""),
                    UseShellExecute = true
                });
                return;
            }

            if (!File.Exists(targetPathOrUri))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{targetPathOrUri}\"")
                {
                    UseShellExecute = true
                });
                return;
            }

            string cwd = !string.IsNullOrWhiteSpace(workingDirectory) && Directory.Exists(workingDirectory)
                ? workingDirectory
                : Path.GetDirectoryName(targetPathOrUri) ?? AppContext.BaseDirectory;

            if (TryLaunchViaShellToken(targetPathOrUri, cwd, safeArgs))
                return;

            if (!string.IsNullOrEmpty(safeArgs))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = targetPathOrUri,
                    Arguments = safeArgs,
                    WorkingDirectory = cwd,
                    UseShellExecute = true
                });
                return;
            }

            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{targetPathOrUri}\"")
            {
                UseShellExecute = true
            });
        }

        private static bool TryLaunchViaShellToken(string exePath, string workingDirectory, string arguments)
        {
            IntPtr shellProcess = IntPtr.Zero;
            IntPtr shellToken = IntPtr.Zero;
            IntPtr primaryToken = IntPtr.Zero;

            try
            {
                IntPtr shellWnd = GetShellWindow();
                if (shellWnd == IntPtr.Zero) return false;

                GetWindowThreadProcessId(shellWnd, out uint shellPid);
                if (shellPid == 0) return false;

                shellProcess = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, shellPid);
                if (shellProcess == IntPtr.Zero) return false;

                if (!OpenProcessToken(shellProcess, TOKEN_DUPLICATE | TOKEN_QUERY, out shellToken))
                    return false;

                uint access = TOKEN_QUERY | TOKEN_ASSIGN_PRIMARY | TOKEN_DUPLICATE | TOKEN_ADJUST_DEFAULT | TOKEN_ADJUST_SESSIONID;
                if (!DuplicateTokenEx(shellToken, access, IntPtr.Zero, SecurityImpersonation, TokenPrimary, out primaryToken))
                    return false;

                string cmdLine = string.IsNullOrWhiteSpace(arguments)
                    ? $"\"{exePath}\""
                    : $"\"{exePath}\" {arguments}";

                var si = new STARTUPINFOW { cb = Marshal.SizeOf<STARTUPINFOW>() };
                bool created = CreateProcessWithTokenW(
                    primaryToken,
                    0,
                    exePath,
                    cmdLine,
                    0,
                    IntPtr.Zero,
                    workingDirectory,
                    ref si,
                    out PROCESS_INFORMATION pi);

                if (created)
                {
                    if (pi.hThread != IntPtr.Zero) CloseHandle(pi.hThread);
                    if (pi.hProcess != IntPtr.Zero) CloseHandle(pi.hProcess);
                    return true;
                }

                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (primaryToken != IntPtr.Zero) CloseHandle(primaryToken);
                if (shellToken != IntPtr.Zero) CloseHandle(shellToken);
                if (shellProcess != IntPtr.Zero) CloseHandle(shellProcess);
            }
        }
    }
}