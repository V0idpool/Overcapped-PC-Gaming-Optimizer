using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Overcapped_Optimizer.Core;
using Overcapped_Optimizer.Models;

namespace Overcapped_Optimizer.Helpers
{
    public static class GameCoverResolver
    {
        public static (Image? Image, bool IsCoverArt) LoadArtwork(GameProfile game)
        {
            if (game == null) return (null, false);

            if (!string.IsNullOrWhiteSpace(game.CustomCoverPath) && File.Exists(game.CustomCoverPath))
            {
                Image? custom = TryLoadImageUnlocked(game.CustomCoverPath);
                if (custom != null) return (custom, true);
            }

            if (game.Launcher == GameLauncherSource.Steam)
            {
                string? appId = !string.IsNullOrWhiteSpace(game.LauncherAppId)
                    ? game.LauncherAppId
                    : GameScanner.TryResolveSteamAppId(game.InstallDirectory);

                string? steamCover = TryFindSteamLocalCover(appId);
                if (!string.IsNullOrWhiteSpace(steamCover))
                {
                    Image? img = TryLoadImageUnlocked(steamCover);
                    if (img != null) return (img, true);
                }
            }

            if (game.Launcher == GameLauncherSource.Xbox)
            {
                string? xboxCover = TryFindXboxLocalCover(game.InstallDirectory);
                if (!string.IsNullOrWhiteSpace(xboxCover))
                {
                    Image? img = TryLoadImageUnlocked(xboxCover);
                    if (img != null) return (img, true);
                }
            }

            if (game.Launcher == GameLauncherSource.Gog && Directory.Exists(game.InstallDirectory))
            {
                try
                {
                    string? gogIco = Directory.GetFiles(game.InstallDirectory, "goggame-*.ico").FirstOrDefault();
                    if (!string.IsNullOrWhiteSpace(gogIco))
                    {
                        using var ico = new Icon(gogIco, 64, 64);
                        return (ico.ToBitmap(), false);
                    }
                }
                catch { }
            }

            string exePath = !string.IsNullOrWhiteSpace(game.LaunchExecutablePath) && File.Exists(game.LaunchExecutablePath)
                ? game.LaunchExecutablePath
                : game.ExecutablePath;

            if (!string.IsNullOrWhiteSpace(exePath) && File.Exists(exePath))
            {
                try
                {
                    using Icon? icon = Icon.ExtractAssociatedIcon(exePath);
                    if (icon != null)
                        return (icon.ToBitmap(), false);
                }
                catch { }
            }

            return (null, false);
        }

        public static string? SaveCustomCover(GameProfile game, string sourceImagePath)
        {
            if (game == null || string.IsNullOrWhiteSpace(sourceImagePath) || !File.Exists(sourceImagePath))
                return null;

            try
            {
                Directory.CreateDirectory(AppSettings.CoversDirectory);
                string ext = Path.GetExtension(sourceImagePath);
                if (string.IsNullOrWhiteSpace(ext)) ext = ".png";

                string dest = Path.Combine(AppSettings.CoversDirectory, $"{game.Id}{ext.ToLowerInvariant()}");
                File.Copy(sourceImagePath, dest, overwrite: true);
                return dest;
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
                return null;
            }
        }

        private static string? TryFindSteamLocalCover(string? appId)
        {
            if (string.IsNullOrWhiteSpace(appId)) return null;

            string? steamPath = GameScanner.GetSteamInstallPath();
            if (string.IsNullOrWhiteSpace(steamPath)) return null;

            string cacheDir = Path.Combine(steamPath, "appcache", "librarycache");
            if (!Directory.Exists(cacheDir)) return null;

            string perAppDir = Path.Combine(cacheDir, appId);
            if (Directory.Exists(perAppDir))
            {
                string[] preferredNames =
                {
                    "library_600x900.jpg",
                    "library_600x900.png",
                    "library_capsule.jpg",
                    "library_capsule.png",
                    "header.jpg",
                    "header.png"
                };

                foreach (string fileName in preferredNames)
                {
                    string direct = Path.Combine(perAppDir, fileName);
                    if (File.Exists(direct)) return direct;
                }

                try
                {
                    string? nested = Directory.EnumerateFiles(perAppDir, "library_600x900.*", SearchOption.AllDirectories)
                        .Concat(Directory.EnumerateFiles(perAppDir, "library_capsule.*", SearchOption.AllDirectories))
                        .Concat(Directory.EnumerateFiles(perAppDir, "header.*", SearchOption.AllDirectories))
                        .FirstOrDefault();

                    if (!string.IsNullOrWhiteSpace(nested)) return nested;
                }
                catch { }
            }

            string[] flatCandidates =
            {
                Path.Combine(cacheDir, $"{appId}_library_600x900.jpg"),
                Path.Combine(cacheDir, $"{appId}_library_600x900.png"),
                Path.Combine(cacheDir, $"{appId}_library_capsule.jpg"),
                Path.Combine(cacheDir, $"{appId}_header.jpg"),
                Path.Combine(cacheDir, $"{appId}_header.png")
            };

            foreach (string path in flatCandidates)
            {
                if (File.Exists(path)) return path;
            }

            return null;
        }

        private static string? TryFindXboxLocalCover(string installDir)
        {
            if (string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir)) return null;

            try
            {
                string configPath = Path.Combine(installDir, "MicrosoftGame.config");
                string baseDir = installDir;

                if (!File.Exists(configPath))
                {
                    DirectoryInfo? parent = Directory.GetParent(installDir.TrimEnd('\\', '/'));
                    if (parent != null)
                    {
                        string parentCfg = Path.Combine(parent.FullName, "MicrosoftGame.config");
                        if (File.Exists(parentCfg))
                        {
                            configPath = parentCfg;
                            baseDir = parent.FullName;
                        }
                    }
                }

                if (!File.Exists(configPath)) return null;

                XDocument xml = XDocument.Load(configPath);
                XElement? visuals = xml.Descendants("ShellVisuals").FirstOrDefault();
                if (visuals == null) return null;

                string[] attrNames = { "StoreLogo", "Square480x480Logo", "Square150x150Logo", "SplashScreenImage" };
                foreach (string attr in attrNames)
                {
                    string? rel = (string?)visuals.Attribute(attr);
                    if (string.IsNullOrWhiteSpace(rel)) continue;

                    string candidate = Path.Combine(baseDir, rel.Replace('/', '\\'));
                    if (File.Exists(candidate)) return candidate;
                }
            }
            catch { }

            return null;
        }

        private static Image? TryLoadImageUnlocked(string path)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                using var ms = new MemoryStream(bytes);
                using var temp = Image.FromStream(ms);
                return new Bitmap(temp);
            }
            catch
            {
                return null;
            }
        }
    }
}