using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Overcapped_Optimizer.Helpers;
using Overcapped_Optimizer.Models;

namespace Overcapped_Optimizer.Core
{
    public static class GameScanner
    {
        private static readonly string[] IgnoredExeKeywords =
        {
            "unins", "crash", "report", "redist", "vcredist", "dxsetup",
            "easyanticheat", "battleye", "beclient", "beservice", "epicwebhelper",
            "ueprereq", "prereq", "unitycrashhandler", "cleanup", "updater", "installer",
            "eaanticheat", "eadesktop", "eabackground", "ealauncher", "origin",
            "battle.net", "blizzarderror", "agent.exe", "galaxyclient", "gog",
            "gamelaunchhelper", "activationui", "touchup", "support", "benchmark",
            "ubisoftconnect", "uplay", "upc.exe"
        };

        private static readonly string[] IgnoredLauncherAppNames =
        {
            "battle.net", "blizzard battle.net", "ea app", "origin", "ea anticheat",
            "ea javelin", "punkbuster", "gog galaxy", "epic games launcher", "steam",
            "ubisoft connect", "uplay"
        };

        private static readonly string[] ConfigExtensions = { ".ini", ".cfg", ".json", ".xml" };

        private static readonly Dictionary<string, string> BattleNetProductMap = new(StringComparer.OrdinalIgnoreCase)
        {
            ["pro"] = "Pro",
            ["fenris"] = "Fen",
            ["fen"] = "Fen",
            ["wow"] = "WoW",
            ["wow_classic"] = "WoWC",
            ["wowc"] = "WoWC",
            ["wow_classic_era"] = "WoW_classic_era",
            ["osi"] = "OSI",
            ["d3"] = "D3",
            ["diablo3"] = "D3",
            ["s2"] = "S2",
            ["s1"] = "S1",
            ["hero"] = "Hero",
            ["heroes"] = "Hero",
            ["w3"] = "W3",
            ["wtcg"] = "WTCG",
            ["hs"] = "WTCG",
            ["auks"] = "AUKS",
            ["fore"] = "FORE",
            ["lazr"] = "LAZR",
            ["zeus"] = "ZEUS",
            ["vipr"] = "VIPR",
            ["odin"] = "ODIN",
            ["spot"] = "SPOT",
            ["rtro"] = "RTRO",
            ["wlby"] = "WLBY",
            ["anbs"] = "ANBS",
            ["gry"] = "GRY"
        };

        public static List<GameProfile> ScanAllInstalledGames()
        {
            var discovered = new List<GameProfile>();
            discovered.AddRange(ScanSteamGames());
            discovered.AddRange(ScanEpicGames());
            discovered.AddRange(ScanGogGames());
            discovered.AddRange(ScanXboxGames());
            discovered.AddRange(ScanBattleNetGames());
            discovered.AddRange(ScanEaAppGames());
            discovered.AddRange(ScanUbisoftGames());

            return discovered
                .Where(g => !string.IsNullOrWhiteSpace(g.InstallDirectory) && !string.IsNullOrWhiteSpace(g.ExecutableName))
                .GroupBy(g => g.InstallDirectory.TrimEnd('\\'), StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static GameProfile CreateManualProfile(string exePath, string? displayName = null)
        {
            string fullExe = Path.GetFullPath(exePath);
            string installDir = Path.GetDirectoryName(fullExe) ?? string.Empty;

            if (installDir.Contains(@"\Binaries\Win64", StringComparison.OrdinalIgnoreCase))
            {
                DirectoryInfo? dir = new DirectoryInfo(installDir);
                if (dir.Parent?.Parent?.Parent != null)
                    installDir = dir.Parent.Parent.Parent.FullName;
            }

            string name = string.IsNullOrWhiteSpace(displayName)
                ? Path.GetFileNameWithoutExtension(fullExe).Replace("-Win64-Shipping", "", StringComparison.OrdinalIgnoreCase)
                : displayName.Trim();

            return BuildGameProfile(name, installDir, GameLauncherSource.Manual, fullExe);
        }

        private static List<GameProfile> ScanSteamGames()
        {
            var results = new List<GameProfile>();
            string? steamPath = GetSteamInstallPath();
            if (string.IsNullOrWhiteSpace(steamPath) || !Directory.Exists(steamPath))
                return results;

            var libraryRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { steamPath };
            string vdfPath = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");

            if (File.Exists(vdfPath))
            {
                string content = File.ReadAllText(vdfPath);
                foreach (Match match in Regex.Matches(content, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase))
                {
                    string libPath = match.Groups[1].Value.Replace(@"\\", @"\");
                    if (Directory.Exists(libPath)) libraryRoots.Add(libPath);
                }
            }

            foreach (string libRoot in libraryRoots)
            {
                string steamApps = Path.Combine(libRoot, "steamapps");
                if (!Directory.Exists(steamApps)) continue;

                foreach (string acfFile in Directory.GetFiles(steamApps, "appmanifest_*.acf"))
                {
                    try
                    {
                        string acf = File.ReadAllText(acfFile);
                        string name = MatchVdfValue(acf, "name");
                        string installDirName = MatchVdfValue(acf, "installdir");

                        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(installDirName))
                            continue;

                        if (name.Contains("Steamworks Common", StringComparison.OrdinalIgnoreCase) ||
                            name.Contains("Proton ", StringComparison.OrdinalIgnoreCase) ||
                            name.Contains("Steam Linux Runtime", StringComparison.OrdinalIgnoreCase))
                            continue;

                        string fullInstallDir = Path.Combine(steamApps, "common", installDirName);
                        if (!Directory.Exists(fullInstallDir)) continue;
                        string appId = MatchVdfValue(acf, "appid");
                        results.Add(BuildGameProfile(name, fullInstallDir, GameLauncherSource.Steam, null, appId));
                    }
                    catch (Exception ex)
                    {
                        ExceptionHandler.LogError(ex);
                    }
                }
            }

            return results;
        }

        private static List<GameProfile> ScanEpicGames()
        {
            var results = new List<GameProfile>();
            string manifestsDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Epic", "EpicGamesLauncher", "Data", "Manifests");

            if (!Directory.Exists(manifestsDir)) return results;

            foreach (string itemFile in Directory.GetFiles(manifestsDir, "*.item"))
            {
                try
                {
                    using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(itemFile));
                    JsonElement root = doc.RootElement;

                    if (root.TryGetProperty("bIsIncompleteInstall", out JsonElement incomplete) && incomplete.GetBoolean())
                        continue;

                    string? name = root.TryGetProperty("DisplayName", out JsonElement n) ? n.GetString() : null;
                    string? installDir = root.TryGetProperty("InstallLocation", out JsonElement loc) ? loc.GetString() : null;
                    string? launchRel = root.TryGetProperty("LaunchExecutable", out JsonElement exe) ? exe.GetString() : null;

                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir))
                        continue;

                    string? launchExe = !string.IsNullOrWhiteSpace(launchRel)
                        ? Path.Combine(installDir, launchRel)
                        : null;

                    string? epicLaunchId = BuildEpicLaunchId(root);
                    results.Add(BuildGameProfile(name, installDir, GameLauncherSource.Epic, launchExe, epicLaunchId));
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                }
            }

            return results;
        }

        private static string? BuildEpicLaunchId(JsonElement root)
        {
            string? catalogNs = root.TryGetProperty("CatalogNamespace", out JsonElement ns) ? ns.GetString() : null;
            string? catalogItem = root.TryGetProperty("CatalogItemId", out JsonElement item) ? item.GetString() : null;
            string? appName = root.TryGetProperty("AppName", out JsonElement app) ? app.GetString() : null;

            if (!string.IsNullOrWhiteSpace(catalogNs) &&
                !string.IsNullOrWhiteSpace(catalogItem) &&
                !string.IsNullOrWhiteSpace(appName))
            {
                return $"{catalogNs}:{catalogItem}:{appName}";
            }

            return appName;
        }

        private static List<GameProfile> ScanGogGames()
        {
            var results = new List<GameProfile>();
            string[] gogKeys =
            {
                @"SOFTWARE\WOW6432Node\GOG.com\Games",
                @"SOFTWARE\GOG.com\Games"
            };

            foreach (string keyPath in gogKeys)
            {
                try
                {
                    using RegistryKey? gamesRoot = Registry.LocalMachine.OpenSubKey(keyPath);
                    if (gamesRoot == null) continue;

                    foreach (string subName in gamesRoot.GetSubKeyNames())
                    {
                        try
                        {
                            using RegistryKey? gameKey = gamesRoot.OpenSubKey(subName);
                            if (gameKey == null) continue;

                            string? dependsOn = gameKey.GetValue("dependsOn") as string;
                            if (!string.IsNullOrWhiteSpace(dependsOn)) continue;

                            string? name = (gameKey.GetValue("gameName") ?? gameKey.GetValue("GAMENAME")) as string;
                            string? installDir = (gameKey.GetValue("path") ?? gameKey.GetValue("PATH")) as string;
                            string? exePath = (gameKey.GetValue("exe") ?? gameKey.GetValue("EXE")) as string;
                            string? gameId = (gameKey.GetValue("gameID") ?? gameKey.GetValue("gameId") ?? subName)?.ToString();

                            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir))
                                continue;

                            if (!string.IsNullOrWhiteSpace(exePath) && !Path.IsPathRooted(exePath))
                                exePath = Path.Combine(installDir, exePath);

                            results.Add(BuildGameProfile(name.Trim(), installDir.TrimEnd('\\'), GameLauncherSource.Gog, exePath, gameId?.Trim()));
                        }
                        catch (Exception ex)
                        {
                            ExceptionHandler.LogError(ex);
                        }
                    }
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                }
            }

            return results;
        }

        private static List<GameProfile> ScanXboxGames()
        {
            var results = new List<GameProfile>();
            var xboxRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                try
                {
                    if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;

                    string rootPath = drive.RootDirectory.FullName;
                    string defaultXboxDir = Path.Combine(rootPath, "XboxGames");
                    if (Directory.Exists(defaultXboxDir))
                        xboxRoots.Add(defaultXboxDir);

                    string gamingRootFile = Path.Combine(rootPath, ".GamingRoot");
                    if (File.Exists(gamingRootFile))
                    {
                        byte[] bytes = File.ReadAllBytes(gamingRootFile);
                        if (bytes.Length > 10)
                        {
                            string decoded = Encoding.Unicode.GetString(bytes, 8, bytes.Length - 8);
                            foreach (string segment in decoded.Split('\0', StringSplitOptions.RemoveEmptyEntries))
                            {
                                string cleaned = segment.Trim().TrimStart('\\');
                                if (string.IsNullOrWhiteSpace(cleaned)) continue;
                                string candidate = Path.Combine(rootPath, cleaned);
                                if (Directory.Exists(candidate))
                                    xboxRoots.Add(candidate);
                            }
                        }
                    }
                }
                catch { }
            }

            foreach (string rootDir in xboxRoots)
            {
                try
                {
                    foreach (string gameDir in Directory.EnumerateDirectories(rootDir))
                    {
                        try
                        {
                            string contentDir = Directory.Exists(Path.Combine(gameDir, "Content"))
                                ? Path.Combine(gameDir, "Content")
                                : gameDir;

                            string configPath = Path.Combine(contentDir, "MicrosoftGame.config");
                            if (!File.Exists(configPath))
                                configPath = Path.Combine(gameDir, "MicrosoftGame.config");

                            string displayName = Path.GetFileName(gameDir);
                            string? explicitExe = null;

                            if (File.Exists(configPath))
                            {
                                try
                                {
                                    XDocument xml = XDocument.Load(configPath);
                                    string? xmlDisplayName = xml.Descendants("ShellVisuals")
                                        .Select(x => (string?)x.Attribute("DefaultDisplayName"))
                                        .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));

                                    if (!string.IsNullOrWhiteSpace(xmlDisplayName) &&
                                        !xmlDisplayName.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
                                    {
                                        displayName = xmlDisplayName.Trim();
                                    }

                                    string? exeRel = xml.Descendants("Executable")
                                        .Select(x => (string?)x.Attribute("Name"))
                                        .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s) && s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));

                                    if (!string.IsNullOrWhiteSpace(exeRel))
                                    {
                                        string candidate = Path.Combine(contentDir, exeRel);
                                        if (File.Exists(candidate))
                                            explicitExe = candidate;
                                    }
                                }
                                catch { }
                            }

                            string? aumid = TryResolveXboxAumid(contentDir);
                            var profile = BuildGameProfile(displayName, contentDir, GameLauncherSource.Xbox, explicitExe, aumid);
                            if (!string.IsNullOrWhiteSpace(profile.ExecutablePath))
                                results.Add(profile);
                        }
                        catch (Exception ex)
                        {
                            ExceptionHandler.LogError(ex);
                        }
                    }
                }
                catch { }
            }

            return results;
        }

        private static List<GameProfile> ScanBattleNetGames()
        {
            var results = new List<GameProfile>();
            string[] uninstallRoots =
            {
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"
            };

            foreach (string rootPath in uninstallRoots)
            {
                try
                {
                    using RegistryKey? uninstall = Registry.LocalMachine.OpenSubKey(rootPath);
                    if (uninstall == null) continue;

                    foreach (string subName in uninstall.GetSubKeyNames())
                    {
                        try
                        {
                            using RegistryKey? appKey = uninstall.OpenSubKey(subName);
                            if (appKey == null) continue;

                            string? publisher = appKey.GetValue("Publisher") as string;
                            string? uninstallStr = appKey.GetValue("UninstallString") as string;
                            bool isBlizzard =
                                (!string.IsNullOrWhiteSpace(publisher) && publisher.Contains("Blizzard", StringComparison.OrdinalIgnoreCase)) ||
                                (!string.IsNullOrWhiteSpace(uninstallStr) && uninstallStr.Contains("Battle.net", StringComparison.OrdinalIgnoreCase));

                            if (!isBlizzard) continue;

                            string? name = appKey.GetValue("DisplayName") as string;
                            string? installDir = appKey.GetValue("InstallLocation") as string;

                            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir))
                                continue;

                            if (IsIgnoredLauncherApp(name)) continue;

                            string? productCode = TryResolveBattleNetCode(installDir, name.Trim(), uninstallStr);
                            var profile = BuildGameProfile(name.Trim(), installDir.TrimEnd('\\'), GameLauncherSource.BattleNet, null, productCode);
                            if (!string.IsNullOrWhiteSpace(profile.ExecutablePath))
                                results.Add(profile);
                        }
                        catch (Exception ex)
                        {
                            ExceptionHandler.LogError(ex);
                        }
                    }
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                }
            }

            return results;
        }

        private static List<GameProfile> ScanEaAppGames()
        {
            var results = new List<GameProfile>();

            string[] eaRoots =
            {
                @"SOFTWARE\WOW6432Node\EA Games",
                @"SOFTWARE\EA Games",
                @"SOFTWARE\WOW6432Node\Electronic Arts",
                @"SOFTWARE\Electronic Arts"
            };

            foreach (string rootPath in eaRoots)
            {
                try
                {
                    using RegistryKey? eaRoot = Registry.LocalMachine.OpenSubKey(rootPath);
                    if (eaRoot == null) continue;

                    foreach (string subName in eaRoot.GetSubKeyNames())
                    {
                        try
                        {
                            using RegistryKey? gameKey = eaRoot.OpenSubKey(subName);
                            if (gameKey == null) continue;

                            string? installDir = (gameKey.GetValue("Install Dir") ?? gameKey.GetValue("InstallDir") ?? gameKey.GetValue("InstallLocation")) as string;
                            if (string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir))
                                continue;

                            string name = (gameKey.GetValue("DisplayName") as string)?.Trim() ?? subName.Trim();
                            if (IsIgnoredLauncherApp(name)) continue;

                            string cleanDir = installDir.TrimEnd('\\');
                            string? offerIds = TryResolveEaOfferIds(cleanDir);
                            var profile = BuildGameProfile(name, cleanDir, GameLauncherSource.EaApp, null, offerIds);
                            if (!string.IsNullOrWhiteSpace(profile.ExecutablePath))
                                results.Add(profile);
                        }
                        catch (Exception ex)
                        {
                            ExceptionHandler.LogError(ex);
                        }
                    }
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                }
            }

            string[] uninstallRoots =
            {
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"
            };

            foreach (string rootPath in uninstallRoots)
            {
                try
                {
                    using RegistryKey? uninstall = Registry.LocalMachine.OpenSubKey(rootPath);
                    if (uninstall == null) continue;

                    foreach (string subName in uninstall.GetSubKeyNames())
                    {
                        try
                        {
                            using RegistryKey? appKey = uninstall.OpenSubKey(subName);
                            if (appKey == null) continue;

                            string? publisher = appKey.GetValue("Publisher") as string;
                            if (string.IsNullOrWhiteSpace(publisher) ||
                                !publisher.Contains("Electronic Arts", StringComparison.OrdinalIgnoreCase))
                                continue;

                            string? name = appKey.GetValue("DisplayName") as string;
                            string? installDir = appKey.GetValue("InstallLocation") as string;

                            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir))
                                continue;

                            if (IsIgnoredLauncherApp(name)) continue;

                            string cleanDir = installDir.TrimEnd('\\');
                            string? offerIds = TryResolveEaOfferIds(cleanDir);
                            var profile = BuildGameProfile(name.Trim(), cleanDir, GameLauncherSource.EaApp, null, offerIds);
                            if (!string.IsNullOrWhiteSpace(profile.ExecutablePath))
                                results.Add(profile);
                        }
                        catch (Exception ex)
                        {
                            ExceptionHandler.LogError(ex);
                        }
                    }
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                }
            }

            return results;
        }

        private static List<GameProfile> ScanUbisoftGames()
        {
            var results = new List<GameProfile>();
            string[] ubisoftRoots =
            {
                @"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs",
                @"SOFTWARE\Ubisoft\Launcher\Installs"
            };

            foreach (string rootPath in ubisoftRoots)
            {
                try
                {
                    using RegistryKey? ubiRoot = Registry.LocalMachine.OpenSubKey(rootPath);
                    if (ubiRoot == null) continue;

                    foreach (string gameId in ubiRoot.GetSubKeyNames())
                    {
                        try
                        {
                            using RegistryKey? gameKey = ubiRoot.OpenSubKey(gameId);
                            if (gameKey == null) continue;

                            string? rawDir = gameKey.GetValue("InstallDir") as string;
                            if (string.IsNullOrWhiteSpace(rawDir)) continue;

                            string installDir = rawDir.Replace('/', '\\').TrimEnd('\\');
                            if (!Directory.Exists(installDir)) continue;

                            string name = ResolveUbisoftDisplayName(gameId) ?? Path.GetFileName(installDir);
                            if (string.IsNullOrWhiteSpace(name) || IsIgnoredLauncherApp(name)) continue;

                            var profile = BuildGameProfile(name.Trim(), installDir, GameLauncherSource.Ubisoft, null, gameId.Trim());
                            if (!string.IsNullOrWhiteSpace(profile.ExecutablePath))
                                results.Add(profile);
                        }
                        catch (Exception ex)
                        {
                            ExceptionHandler.LogError(ex);
                        }
                    }
                }
                catch (Exception ex)
                {
                    ExceptionHandler.LogError(ex);
                }
            }

            return results;
        }

        private static string? ResolveUbisoftDisplayName(string gameId)
        {
            string[] uninstallPaths =
            {
                $@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Uplay Install {gameId}",
                $@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Uplay Install {gameId}"
            };

            foreach (string path in uninstallPaths)
            {
                try
                {
                    using RegistryKey? key = Registry.LocalMachine.OpenSubKey(path);
                    if (key?.GetValue("DisplayName") is string dn && !string.IsNullOrWhiteSpace(dn))
                        return dn.Trim();
                }
                catch { }
            }

            return null;
        }

        private static bool IsIgnoredLauncherApp(string name)
        {
            return IgnoredLauncherAppNames.Any(n => name.Contains(n, StringComparison.OrdinalIgnoreCase));
        }

        private static GameProfile BuildGameProfile(string name, string installDir, GameLauncherSource launcher, string? explicitExePath, string? launcherAppId = null)
        {
            GameEngineType engine = DetectEngine(installDir);
            (string targetExe, string launchExe) = ResolveExecutables(installDir, engine, explicitExePath);
            string configDir = ResolveConfigDirectory(name, installDir, engine, targetExe);

            var profile = new GameProfile
            {
                Name = name,
                InstallDirectory = installDir,
                Launcher = launcher,
                LauncherAppId = launcherAppId ?? string.Empty,
                Engine = engine,
                ExecutablePath = targetExe,
                ExecutableName = string.IsNullOrEmpty(targetExe) ? string.Empty : Path.GetFileName(targetExe),
                LaunchExecutablePath = launchExe,
                ConfigDirectory = configDir
            };

            var matchedPack = JsonProfilePackManager.FindMatchingPack(profile);
            if (matchedPack != null)
            {
                profile.JsonPackId = matchedPack.PackId;
                if (string.IsNullOrWhiteSpace(profile.ConfigDirectory) && !string.IsNullOrWhiteSpace(matchedPack.RelativeConfigPath))
                {
                    string resolved = JsonProfilePackManager.ResolvePackConfigPath(profile, matchedPack);
                    if (!string.IsNullOrWhiteSpace(resolved))
                        profile.ConfigDirectory = Path.GetDirectoryName(resolved) ?? installDir;
                }
            }

            return profile;
        }

        private static GameEngineType DetectEngine(string installDir)
        {
            try
            {
                if (Directory.Exists(Path.Combine(installDir, "Engine", "Binaries")))
                    return GameEngineType.UnrealEngine;

                if (Directory.EnumerateFiles(installDir, "*-Win64-Shipping.exe", SearchOption.AllDirectories).Any())
                    return GameEngineType.UnrealEngine;

                if (File.Exists(Path.Combine(installDir, "UnityPlayer.dll")) ||
                    Directory.EnumerateDirectories(installDir, "*_Data", SearchOption.TopDirectoryOnly).Any())
                    return GameEngineType.Unity;

                if (File.Exists(Path.Combine(installDir, "bin", "tier0.dll")) ||
                    File.Exists(Path.Combine(installDir, "game", "bin", "win64", "engine2.dll")))
                    return GameEngineType.Source;
            }
            catch { }

            return GameEngineType.Generic;
        }

        private static (string TargetExe, string LaunchExe) ResolveExecutables(string installDir, GameEngineType engine, string? explicitExePath)
        {
            string targetExe = string.Empty;
            string launchExe = (!string.IsNullOrWhiteSpace(explicitExePath) && File.Exists(explicitExePath)) ? explicitExePath : string.Empty;

            try
            {
                var rootExes = Directory.EnumerateFiles(installDir, "*.exe", SearchOption.TopDirectoryOnly)
                    .Where(p => !IsIgnoredExe(p))
                    .ToList();

                string? eacLauncher = rootExes.FirstOrDefault(p =>
                    Path.GetFileName(p).Equals("start_protected_game.exe", StringComparison.OrdinalIgnoreCase));

                string? clientExe = rootExes.FirstOrDefault(p =>
                    Path.GetFileNameWithoutExtension(p).EndsWith("Client", StringComparison.OrdinalIgnoreCase));

                if (clientExe != null)
                {
                    string stem = Path.GetFileNameWithoutExtension(clientExe)[..^6];
                    string? pairedLauncher = rootExes.FirstOrDefault(p =>
                        Path.GetFileNameWithoutExtension(p).Equals(stem, StringComparison.OrdinalIgnoreCase));

                    if (pairedLauncher != null)
                        return (clientExe, string.IsNullOrWhiteSpace(launchExe) ? pairedLauncher : launchExe);
                }

                if (engine == GameEngineType.UnrealEngine)
                {
                    var shippingExes = Directory.EnumerateFiles(installDir, "*-Win64-Shipping.exe", SearchOption.AllDirectories)
                        .Where(p => !IsIgnoredExe(p))
                        .OrderByDescending(p => new FileInfo(p).Length)
                        .ToList();

                    if (shippingExes.Count > 0)
                    {
                        targetExe = shippingExes[0];
                        if (string.IsNullOrWhiteSpace(launchExe))
                            launchExe = eacLauncher ?? rootExes.FirstOrDefault() ?? targetExe;

                        return (targetExe, launchExe);
                    }
                }

                if (!string.IsNullOrWhiteSpace(launchExe) &&
                    !Path.GetFileName(launchExe).Equals("start_protected_game.exe", StringComparison.OrdinalIgnoreCase))
                {
                    return (launchExe, launchExe);
                }

                var candidates = rootExes
                    .Where(p => !Path.GetFileName(p).Equals("start_protected_game.exe", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(p => new FileInfo(p).Length)
                    .ToList();

                if (candidates.Count > 0)
                {
                    targetExe = candidates[0];
                    string finalLaunch = !string.IsNullOrWhiteSpace(launchExe)
                        ? launchExe
                        : (eacLauncher ?? targetExe);

                    return (targetExe, finalLaunch);
                }

                var subCandidates = EnumerateExesShallow(installDir, maxDepth: 2)
                    .Where(p => !IsIgnoredExe(p) &&
                                !Path.GetFileName(p).Equals("start_protected_game.exe", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(p => new FileInfo(p).Length)
                    .ToList();

                if (subCandidates.Count > 0)
                {
                    targetExe = subCandidates[0];
                    string finalLaunch = !string.IsNullOrWhiteSpace(launchExe)
                        ? launchExe
                        : (eacLauncher ?? targetExe);

                    return (targetExe, finalLaunch);
                }

                if (eacLauncher != null)
                    return (eacLauncher, eacLauncher);
            }
            catch { }

            return (targetExe, launchExe);
        }

        private static IEnumerable<string> EnumerateExesShallow(string rootDir, int maxDepth)
        {
            var queue = new Queue<(string Dir, int Depth)>();
            queue.Enqueue((rootDir, 0));

            while (queue.Count > 0)
            {
                var (currentDir, depth) = queue.Dequeue();

                string[] files;
                try { files = Directory.GetFiles(currentDir, "*.exe"); }
                catch { continue; }

                foreach (string f in files)
                    yield return f;

                if (depth >= maxDepth) continue;

                string[] subDirs;
                try { subDirs = Directory.GetDirectories(currentDir); }
                catch { continue; }

                foreach (string sub in subDirs)
                    queue.Enqueue((sub, depth + 1));
            }
        }

        public static string ResolveConfigDirectory(string gameName, string installDir, GameEngineType engine, string targetExe)
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string myDocs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            string exeStem = string.IsNullOrWhiteSpace(targetExe)
                ? string.Empty
                : Path.GetFileNameWithoutExtension(targetExe).Replace("-Win64-Shipping", "", StringComparison.OrdinalIgnoreCase);

            string cleanName = Regex.Replace(gameName ?? string.Empty, @"[™®©:]", "").Trim();
            var candidateFolderNames = new[]
            {
                exeStem,
                cleanName,
                cleanName.Replace(" ", ""),
                gameName ?? string.Empty
            }
            .Where(s => !string.IsNullOrWhiteSpace(s) && s.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

            if (engine == GameEngineType.UnrealEngine)
            {
                string[] subPaths =
                {
                    Path.Combine("Saved", "Config", "Windows"),
                    Path.Combine("Saved", "Config", "WindowsNoEditor"),
                    Path.Combine("Saved", "Config", "WinGDK")
                };

                foreach (string folderName in candidateFolderNames)
                {
                    foreach (string sub in subPaths)
                    {
                        string path = Path.Combine(localAppData, folderName, sub);
                        if (Directory.Exists(path)) return path;
                    }
                }
            }

            if (engine == GameEngineType.Unity)
            {
                string localLow = UnityEngineModule.ResolveLocalLowConfigDirectory(
                    installDir, string.IsNullOrWhiteSpace(targetExe) ? null : Path.GetFileName(targetExe));
                if (!string.IsNullOrWhiteSpace(localLow))
                    return localLow;

                string installCfg = Path.Combine(installDir, "cfg");
                if (Directory.Exists(installCfg) && HasConfigFiles(installCfg))
                    return installCfg;
            }

            if (engine == GameEngineType.Source)
            {
                string sourceCfg = SourceEngineModule.ResolveCfgDirectory(installDir);
                if (!string.IsNullOrWhiteSpace(sourceCfg))
                    return sourceCfg;
            }

            string[] baseRoots =
            {
                Path.Combine(myDocs, "My Games"),
                myDocs,
                Path.Combine(userProfile, "Saved Games"),
                localAppData,
                appData
            };

            string[] commonSubDirs = { "settings", "config", "cfg", "Saved" };

            foreach (string root in baseRoots.Where(Directory.Exists))
            {
                foreach (string folderName in candidateFolderNames)
                {
                    string basePath = Path.Combine(root, folderName);
                    if (!Directory.Exists(basePath)) continue;

                    foreach (string sub in commonSubDirs)
                    {
                        string subPath = Path.Combine(basePath, sub);
                        if (Directory.Exists(subPath) && HasConfigFiles(subPath))
                            return subPath;
                    }

                    if (HasConfigFiles(basePath))
                        return basePath;
                }
            }

            return string.Empty;
        }

        private static bool HasConfigFiles(string directory)
        {
            try
            {
                return Directory.EnumerateFiles(directory, "*.*", SearchOption.TopDirectoryOnly)
                    .Any(f => ConfigExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase));
            }
            catch
            {
                return false;
            }
        }

        private static bool IsIgnoredExe(string path)
        {
            string file = Path.GetFileName(path);
            return IgnoredExeKeywords.Any(k => file.Contains(k, StringComparison.OrdinalIgnoreCase));
        }

        public static string? GetSteamInstallPath()
        {
            using RegistryKey? key64 = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam");
            if (key64?.GetValue("InstallPath") is string path64 && !string.IsNullOrWhiteSpace(path64))
                return path64;

            using RegistryKey? key32 = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Valve\Steam");
            if (key32?.GetValue("InstallPath") is string path32 && !string.IsNullOrWhiteSpace(path32))
                return path32;

            return null;
        }

        public static string? GetGogGalaxyExePath()
        {
            string[] paths =
            {
                @"SOFTWARE\WOW6432Node\GOG.com\GalaxyClient\paths",
                @"SOFTWARE\GOG.com\GalaxyClient\paths"
            };

            foreach (string regPath in paths)
            {
                try
                {
                    using RegistryKey? key = Registry.LocalMachine.OpenSubKey(regPath);
                    if (key?.GetValue("client") is string dir && !string.IsNullOrWhiteSpace(dir))
                    {
                        string exe = Path.Combine(dir, "GalaxyClient.exe");
                        if (File.Exists(exe)) return exe;
                    }
                }
                catch { }
            }

            string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "GOG Galaxy", "GalaxyClient.exe");
            return File.Exists(fallback) ? fallback : null;
        }

        public static string? GetBattleNetExePath()
        {
            string[] uninstallPaths =
            {
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Battle.net",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Battle.net"
            };

            foreach (string regPath in uninstallPaths)
            {
                try
                {
                    using RegistryKey? key = Registry.LocalMachine.OpenSubKey(regPath);
                    if (key?.GetValue("InstallLocation") is string dir && !string.IsNullOrWhiteSpace(dir))
                    {
                        string exe = Path.Combine(dir, "Battle.net.exe");
                        if (File.Exists(exe)) return exe;
                    }
                }
                catch { }
            }

            string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Battle.net", "Battle.net.exe");
            return File.Exists(fallback) ? fallback : null;
        }

        public static bool IsUriProtocolRegistered(string scheme)
        {
            if (string.IsNullOrWhiteSpace(scheme)) return false;
            try
            {
                using RegistryKey? key = Registry.ClassesRoot.OpenSubKey(scheme);
                return key != null;
            }
            catch
            {
                return false;
            }
        }

        private static string MatchVdfValue(string content, string key)
        {
            Match m = Regex.Match(content, $"\"{Regex.Escape(key)}\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : string.Empty;
        }

        public static string? TryResolveSteamAppId(string installDir)
        {
            if (string.IsNullOrWhiteSpace(installDir)) return null;

            try
            {
                string trimmed = installDir.TrimEnd('\\', '/');
                string folderName = Path.GetFileName(trimmed);
                DirectoryInfo? commonDir = Directory.GetParent(trimmed);
                DirectoryInfo? steamAppsDir = commonDir?.Parent;

                if (steamAppsDir == null || !steamAppsDir.Exists) return null;

                foreach (string acfFile in Directory.GetFiles(steamAppsDir.FullName, "appmanifest_*.acf"))
                {
                    string acf = File.ReadAllText(acfFile);
                    string installDirName = MatchVdfValue(acf, "installdir");
                    if (installDirName.Equals(folderName, StringComparison.OrdinalIgnoreCase))
                    {
                        string appId = MatchVdfValue(acf, "appid");
                        if (!string.IsNullOrWhiteSpace(appId)) return appId;
                    }
                }
            }
            catch { }

            return null;
        }

        public static string? TryResolveEpicAppId(string installDir)
        {
            if (string.IsNullOrWhiteSpace(installDir)) return null;

            try
            {
                string target = installDir.TrimEnd('\\', '/');
                string manifestsDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Epic", "EpicGamesLauncher", "Data", "Manifests");

                if (!Directory.Exists(manifestsDir)) return null;

                foreach (string itemFile in Directory.GetFiles(manifestsDir, "*.item"))
                {
                    using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(itemFile));
                    JsonElement root = doc.RootElement;
                    string? loc = root.TryGetProperty("InstallLocation", out JsonElement l) ? l.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(loc) &&
                        loc.TrimEnd('\\', '/').Equals(target, StringComparison.OrdinalIgnoreCase))
                    {
                        return BuildEpicLaunchId(root);
                    }
                }
            }
            catch { }

            return null;
        }

        public static string? TryResolveEaOfferIds(string installDir)
        {
            if (string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir)) return null;

            try
            {
                string xmlPath = Path.Combine(installDir, "__Installer", "installerdata.xml");
                if (!File.Exists(xmlPath)) return null;

                XDocument doc = XDocument.Load(xmlPath);
                var ids = doc.Descendants()
                    .Where(e => e.Name.LocalName.Equals("contentID", StringComparison.OrdinalIgnoreCase))
                    .Select(e => e.Value?.Trim())
                    .Where(v => !string.IsNullOrWhiteSpace(v))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (ids.Count > 0)
                    return string.Join(",", ids);
            }
            catch { }

            return null;
        }

        public static string? TryResolveGogGameId(string installDir)
        {
            if (string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir)) return null;

            try
            {
                foreach (string infoFile in Directory.GetFiles(installDir, "goggame-*.info"))
                {
                    using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(infoFile));
                    if (doc.RootElement.TryGetProperty("gameId", out JsonElement idEl))
                    {
                        string? id = idEl.ValueKind == JsonValueKind.String ? idEl.GetString() : idEl.ToString();
                        if (!string.IsNullOrWhiteSpace(id)) return id.Trim();
                    }
                }
            }
            catch { }

            return null;
        }

        public static string? TryResolveBattleNetCode(string installDir, string? gameName = null, string? uninstallString = null)
        {
            if (!string.IsNullOrWhiteSpace(uninstallString))
            {
                Match uidMatch = Regex.Match(uninstallString, @"--uid=([A-Za-z0-9_\-]+)", RegexOptions.IgnoreCase);
                if (uidMatch.Success)
                {
                    string uid = uidMatch.Groups[1].Value.Trim();
                    if (BattleNetProductMap.TryGetValue(uid, out string? mapped))
                        return mapped;
                }
            }

            if (!string.IsNullOrWhiteSpace(installDir) && Directory.Exists(installDir))
            {
                try
                {
                    string buildInfo = Path.Combine(installDir, ".build.info");
                    if (!File.Exists(buildInfo))
                    {
                        DirectoryInfo? parent = Directory.GetParent(installDir.TrimEnd('\\', '/'));
                        if (parent != null)
                        {
                            string parentBuildInfo = Path.Combine(parent.FullName, ".build.info");
                            if (File.Exists(parentBuildInfo)) buildInfo = parentBuildInfo;
                        }
                    }

                    if (File.Exists(buildInfo))
                    {
                        string[] lines = File.ReadAllLines(buildInfo);
                        if (lines.Length >= 2)
                        {
                            string[] headers = lines[0].Split('|');
                            int prodCol = Array.FindIndex(headers, h => h.StartsWith("Product!", StringComparison.OrdinalIgnoreCase));
                            if (prodCol >= 0)
                            {
                                for (int i = 1; i < lines.Length; i++)
                                {
                                    string[] cols = lines[i].Split('|');
                                    if (prodCol < cols.Length)
                                    {
                                        string token = cols[prodCol].Trim();
                                        if (BattleNetProductMap.TryGetValue(token, out string? mapped))
                                            return mapped;
                                    }
                                }
                            }
                        }
                    }
                }
                catch { }
            }

            if (!string.IsNullOrWhiteSpace(gameName))
            {
                string n = gameName.ToLowerInvariant();
                if (n.Contains("overwatch")) return "Pro";
                if (n.Contains("diablo iv") || n.Contains("diablo 4")) return "Fen";
                if (n.Contains("diablo ii")) return "OSI";
                if (n.Contains("diablo iii") || n.Contains("diablo 3")) return "D3";
                if (n.Contains("world of warcraft") && n.Contains("classic")) return "WoWC";
                if (n.Contains("world of warcraft")) return "WoW";
                if (n.Contains("hearthstone")) return "WTCG";
                if (n.Contains("starcraft ii")) return "S2";
                if (n.Contains("starcraft")) return "S1";
                if (n.Contains("heroes of the storm")) return "Hero";
                if (n.Contains("warcraft iii")) return "W3";
                if (n.Contains("call of duty")) return "AUKS";
            }

            return null;
        }

        public static string? TryResolveXboxAumid(string installDir)
        {
            if (string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir)) return null;

            try
            {
                string configPath = Path.Combine(installDir, "MicrosoftGame.config");
                if (!File.Exists(configPath))
                {
                    DirectoryInfo? parent = Directory.GetParent(installDir.TrimEnd('\\', '/'));
                    if (parent != null)
                        configPath = Path.Combine(parent.FullName, "MicrosoftGame.config");
                }

                if (!File.Exists(configPath)) return null;

                XDocument xml = XDocument.Load(configPath);
                string? identityName = xml.Descendants("Identity")
                    .Select(x => (string?)x.Attribute("Name"))
                    .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));

                if (string.IsNullOrWhiteSpace(identityName)) return null;

                string? appId = xml.Descendants("Executable")
                    .Select(x => (string?)x.Attribute("Id"))
                    .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));

                if (string.IsNullOrWhiteSpace(appId))
                {
                    string appxPath = Path.Combine(installDir, "AppxManifest.xml");
                    if (File.Exists(appxPath))
                    {
                        try
                        {
                            XDocument appx = XDocument.Load(appxPath);
                            appId = appx.Descendants()
                                .Where(x => x.Name.LocalName.Equals("Application", StringComparison.OrdinalIgnoreCase))
                                .Select(x => (string?)x.Attribute("Id"))
                                .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));
                        }
                        catch { }
                    }
                }

                appId = string.IsNullOrWhiteSpace(appId) ? "Game" : appId.Trim();

                using RegistryKey? pkgRoot = Registry.CurrentUser.OpenSubKey(
                    @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages");

                if (pkgRoot == null) return null;

                string prefix = identityName.Trim() + "_";
                foreach (string subName in pkgRoot.GetSubKeyNames())
                {
                    if (!subName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        continue;

                    int lastUnderscore = subName.LastIndexOf('_');
                    if (lastUnderscore <= 0 || lastUnderscore >= subName.Length - 1)
                        continue;

                    string publisherId = subName[(lastUnderscore + 1)..];
                    return $"{identityName.Trim()}_{publisherId}!{appId}";
                }
            }
            catch { }

            return null;
        }
    }
}