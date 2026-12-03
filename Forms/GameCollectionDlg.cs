using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Overcapped_Optimizer.Core;
using Overcapped_Optimizer.GUI;
using Overcapped_Optimizer.Helpers;
using Overcapped_Optimizer.Models;
using System.ComponentModel;

namespace Overcapped_Optimizer
{
    public partial class GameCollectionDlg : Form
    {
        private readonly Dictionary<string, (Image? Image, bool IsCoverArt)> _artCache = new(StringComparer.OrdinalIgnoreCase);
        private readonly ContextMenuStrip _tileMenu;
        private GameProfile? _selectedGame;

        public GameProfile? SelectedGame => _selectedGame;
        public bool LibraryModified { get; private set; }

        public GameCollectionDlg() : this(null) { }

        public GameCollectionDlg(string? initialSelectedGameId)
        {
            InitializeComponent();

            typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) ?.SetValue(flowTiles, true);

            txtSearch.Base.PlaceholderText = "Search games by name, exe, or engine...";
            txtSearch.Base.TextChanged += (_, _) => RebuildTiles();

            cmbLauncherFilter.Items.AddRange(new object[]
            {
                "All Launchers",
                "Steam",
                "Epic",
                "EA App",
                "GOG",
                "Xbox",
                "Battle.net",
                "Ubisoft",
                "Manual"
            });
            cmbLauncherFilter.SelectedIndex = 0;

            _tileMenu = BuildTileContextMenu();

            if (!string.IsNullOrWhiteSpace(initialSelectedGameId))
            {
                _selectedGame = AppSettings.Current.Games.FirstOrDefault(g => g.Id == initialSelectedGameId);
            }
            _selectedGame ??= AppSettings.Current.Games.FirstOrDefault();

            RebuildTiles();
            UpdateSelectionFooter();
        }

        private ContextMenuStrip BuildTileContextMenu()
        {
            var menu = new ContextMenuStrip { Renderer = new ROMenuRenderer() };
            menu.Items.Add("Select Game", null, (_, _) => ConfirmSelection());
            menu.Items.Add("Launch Game", null, (_, _) => LaunchSelected());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Set Custom Cover...", null, (_, _) => SetCoverForSelected());
            menu.Items.Add("Clear Custom Cover", null, (_, _) => ClearCoverForSelected());
            menu.Items.Add("Open Install Folder", null, (_, _) => OpenInstallFolderForSelected());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Remove from Collection", null, (_, _) => RemoveSelected());
            return menu;
        }

        private void RebuildTiles()
        {
            string query = txtSearch.Text.Trim();
            string filter = cmbLauncherFilter.SelectedItem?.ToString() ?? "All Launchers";

            IEnumerable<GameProfile> games = AppSettings.Current.Games;

            if (filter != "All Launchers")
            {
                games = games.Where(g => FormatLauncherName(g.Launcher).Equals(filter, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(query))
            {
                games = games.Where(g =>
                    g.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    g.ExecutableName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    g.Engine.ToString().Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    FormatLauncherName(g.Launcher).Contains(query, StringComparison.OrdinalIgnoreCase));
            }

            List<GameProfile> list = games
                .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            lblCount.Text = $"{list.Count} / {AppSettings.Current.Games.Count} Games";

            flowTiles.SuspendLayout();
            try
            {
                flowTiles.Controls.Clear();

                if (list.Count == 0)
                {
                    var emptyLbl = new Label
                    {
                        AutoSize = false,
                        Size = new Size(flowTiles.ClientSize.Width - 36, 120),
                        TextAlign = ContentAlignment.MiddleCenter,
                        ForeColor = ROPalette.TextSecondary,
                        Font = new Font("Segoe UI", 10F, FontStyle.Regular),
                        Text = AppSettings.Current.Games.Count == 0
                            ? "No games in your collection yet.\nClick 'Scan Games' or 'Add .exe...' above to get started."
                            : "No games match your current search or launcher filter."
                    };
                    flowTiles.Controls.Add(emptyLbl);
                    return;
                }

                foreach (GameProfile game in list)
                {
                    var art = GetOrLoadArt(game);
                    var tile = new GameTileCard(game, art.Image, art.IsCoverArt)
                    {
                        Selected = _selectedGame != null && _selectedGame.Id == game.Id,
                        Margin = new Padding(7),
                        ContextMenuStrip = _tileMenu
                    };

                    tile.MouseDown += (_, me) =>
                    {
                        if (me.Button == MouseButtons.Left || me.Button == MouseButtons.Right)
                            SelectTile(game);
                    };

                    tile.DoubleClick += (_, _) =>
                    {
                        SelectTile(game);
                        ConfirmSelection();
                    };

                    flowTiles.Controls.Add(tile);
                }
            }
            finally
            {
                flowTiles.ResumeLayout(true);
            }
        }

        private (Image? Image, bool IsCoverArt) GetOrLoadArt(GameProfile game)
        {
            if (_artCache.TryGetValue(game.Id, out var cached))
                return cached;

            var loaded = GameCoverResolver.LoadArtwork(game);
            _artCache[game.Id] = loaded;
            return loaded;
        }

        private void InvalidateCachedArt(string gameId)
        {
            if (_artCache.TryGetValue(gameId, out var existing))
            {
                existing.Image?.Dispose();
                _artCache.Remove(gameId);
            }
        }

        private void DisposeTileImages()
        {
            foreach (var entry in _artCache.Values)
            {
                try { entry.Image?.Dispose(); } catch { }
            }
            _artCache.Clear();
        }

        private void SelectTile(GameProfile game)
        {
            _selectedGame = game;

            foreach (Control ctrl in flowTiles.Controls)
            {
                if (ctrl is GameTileCard card)
                    card.Selected = card.Game.Id == game.Id;
            }

            UpdateSelectionFooter();
        }

        private void UpdateSelectionFooter()
        {
            bool hasSelection = _selectedGame != null;
            btnSetCover.Enabled = hasSelection;
            btnRemove.Enabled = hasSelection;
            btnLaunch.Enabled = hasSelection;
            btnSelect.Enabled = hasSelection;

            if (_selectedGame == null)
            {
                lblSelectedInfo.Text = "Select a game tile to manage or launch it.";
            }
            else
            {
                lblSelectedInfo.Text = $"{_selectedGame.Name}  |  {FormatLauncherName(_selectedGame.Launcher)}  |  {_selectedGame.ExecutableName}";
            }
        }

        private void cmbLauncherFilter_SelectedIndexChanged(object? sender, EventArgs e)
        {
            RebuildTiles();
        }

        private void btnScanGames_Click(object? sender, EventArgs e)
        {
            var scanned = GameScanner.ScanAllInstalledGames();
            int added = 0;

            foreach (GameProfile found in scanned)
            {
                var existing = AppSettings.Current.Games.FirstOrDefault(
                    g => g.InstallDirectory.Equals(found.InstallDirectory, StringComparison.OrdinalIgnoreCase));

                if (existing == null)
                {
                    AppSettings.Current.Games.Add(found);
                    added++;
                }
                else if (!string.IsNullOrWhiteSpace(found.LauncherAppId) &&
                         (string.IsNullOrWhiteSpace(existing.LauncherAppId) ||
                          (existing.Launcher == GameLauncherSource.Epic && !existing.LauncherAppId.Contains(':'))))
                {
                    existing.LauncherAppId = found.LauncherAppId;
                }
            }

            if (added > 0 || scanned.Count > 0)
            {
                AppSettings.Save();
                LibraryModified = true;
            }

            _selectedGame ??= AppSettings.Current.Games.FirstOrDefault();
            RebuildTiles();
            UpdateSelectionFooter();

            string breakdown = scanned.Count > 0
                ? "\n\nDetected by launcher:\n" + string.Join("\n", scanned
                    .GroupBy(g => g.Launcher)
                    .OrderByDescending(g => g.Count())
                    .Select(g => $"• {FormatLauncherName(g.Key)}: {g.Count()}"))
                : string.Empty;

            MessageBox.Show(
                $"Scan complete! Found {scanned.Count} installed games ({added} newly added).{breakdown}",
                "Game Scanner",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void btnAddGame_Click(object? sender, EventArgs e)
        {
            using var ofd = new OpenFileDialog
            {
                Filter = "Game Executables (*.exe)|*.exe",
                Title = "Select a Game Executable (e.g. Game-Win64-Shipping.exe)"
            };

            if (ofd.ShowDialog(this) != DialogResult.OK) return;

            GameProfile manual = GameScanner.CreateManualProfile(ofd.FileName);
            AppSettings.Current.Games.Add(manual);
            AppSettings.Save();

            LibraryModified = true;
            _selectedGame = manual;
            RebuildTiles();
            UpdateSelectionFooter();
        }

        private void btnSetCover_Click(object? sender, EventArgs e) => SetCoverForSelected();
        private void btnRemove_Click(object? sender, EventArgs e) => RemoveSelected();
        private void btnLaunch_Click(object? sender, EventArgs e) => LaunchSelected();
        private void btnSelect_Click(object? sender, EventArgs e) => ConfirmSelection();

        private void btnClose_Click(object? sender, EventArgs e)
        {
            DialogResult = LibraryModified ? DialogResult.OK : DialogResult.Cancel;
            Close();
        }

        private void ConfirmSelection()
        {
            if (_selectedGame == null) return;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void LaunchSelected()
        {
            if (_selectedGame == null) return;
            TrayHandler.LaunchGame(_selectedGame);
        }

        private void SetCoverForSelected()
        {
            if (_selectedGame == null) return;

            using var ofd = new OpenFileDialog
            {
                Filter = "Image Files (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp",
                Title = $"Choose Cover Image for {_selectedGame.Name}"
            };

            if (ofd.ShowDialog(this) != DialogResult.OK) return;

            string? savedPath = GameCoverResolver.SaveCustomCover(_selectedGame, ofd.FileName);
            if (string.IsNullOrWhiteSpace(savedPath)) return;

            _selectedGame.CustomCoverPath = savedPath;
            AppSettings.Save();
            LibraryModified = true;

            InvalidateCachedArt(_selectedGame.Id);
            RebuildTiles();
        }

        private void ClearCoverForSelected()
        {
            if (_selectedGame == null || string.IsNullOrWhiteSpace(_selectedGame.CustomCoverPath)) return;

            _selectedGame.CustomCoverPath = string.Empty;
            AppSettings.Save();
            LibraryModified = true;

            InvalidateCachedArt(_selectedGame.Id);
            RebuildTiles();
        }

        private void OpenInstallFolderForSelected()
        {
            if (_selectedGame == null || !Directory.Exists(_selectedGame.InstallDirectory)) return;

            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_selectedGame.InstallDirectory}\"")
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                ExceptionHandler.LogError(ex);
            }
        }

        private void RemoveSelected()
        {
            if (_selectedGame == null) return;

            if (MessageBox.Show(
                $"Remove '{_selectedGame.Name}' from Overcapped Optimizer?\n(This does not uninstall the game.)",
                "Remove Game",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            string removedId = _selectedGame.Id;
            AppSettings.Current.Games.Remove(_selectedGame);
            if (AppSettings.Current.ActiveGameId == removedId)
                AppSettings.Current.ActiveGameId = AppSettings.Current.Games.FirstOrDefault()?.Id;

            AppSettings.Save();
            LibraryModified = true;
            InvalidateCachedArt(removedId);

            _selectedGame = AppSettings.Current.Games.FirstOrDefault();
            RebuildTiles();
            UpdateSelectionFooter();
        }

        internal static string FormatLauncherName(GameLauncherSource launcher) => launcher switch
        {
            GameLauncherSource.Steam => "Steam",
            GameLauncherSource.Epic => "Epic",
            GameLauncherSource.EaApp => "EA App",
            GameLauncherSource.Gog => "GOG",
            GameLauncherSource.Xbox => "Xbox",
            GameLauncherSource.BattleNet => "Battle.net",
            GameLauncherSource.Ubisoft => "Ubisoft",
            _ => "Manual"
        };

        
    }
}