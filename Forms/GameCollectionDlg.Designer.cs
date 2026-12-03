using Overcapped_Optimizer.GUI;
using System.Drawing;
using System.Windows.Forms;
using System.Xml.Linq;
using static System.Net.Mime.MediaTypeNames;
using Font = System.Drawing.Font;

namespace Overcapped_Optimizer
{
    partial class GameCollectionDlg
    {
        private System.ComponentModel.IContainer? components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeTileImages();
                if (components != null)
                {
                    components.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            roThemeContainer1 = new ROThemeContainer();
            txtSearch = new ROTextBox();
            cmbLauncherFilter = new ROComboBox();
            btnScanGames = new ROModernButton();
            btnAddGame = new ROModernButton();
            lblCount = new Label();
            flowTiles = new FlowLayoutPanel();
            pnlFooter = new Panel();
            lblSelectedInfo = new Label();
            btnSetCover = new ROModernButton();
            btnRemove = new ROModernButton();
            btnLaunch = new ROModernButton();
            btnSelect = new ROModernButton();
            btnClose = new ROModernButton();
            roThemeContainer1.SuspendLayout();
            pnlFooter.SuspendLayout();
            SuspendLayout();
            // 
            // roThemeContainer1
            // 
            roThemeContainer1.BackColor = Color.FromArgb(9, 9, 12);
            roThemeContainer1.BorderStyle = FormBorderStyle.None;
            roThemeContainer1.Controls.Add(txtSearch);
            roThemeContainer1.Controls.Add(cmbLauncherFilter);
            roThemeContainer1.Controls.Add(btnScanGames);
            roThemeContainer1.Controls.Add(btnAddGame);
            roThemeContainer1.Controls.Add(lblCount);
            roThemeContainer1.Controls.Add(flowTiles);
            roThemeContainer1.Controls.Add(pnlFooter);
            roThemeContainer1.Dock = DockStyle.Fill;
            roThemeContainer1.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            roThemeContainer1.Image = Properties.Resources.OptimizerLogo;
            roThemeContainer1.Location = new Point(0, 0);
            roThemeContainer1.Movable = true;
            roThemeContainer1.Name = "roThemeContainer1";
            roThemeContainer1.Sizable = false;
            roThemeContainer1.Size = new Size(920, 620);
            roThemeContainer1.SmartBounds = true;
            roThemeContainer1.StartPosition = FormStartPosition.CenterParent;
            roThemeContainer1.SubHeader = "Browse, select, launch, or manage your installed PC games";
            roThemeContainer1.TabIndex = 0;
            roThemeContainer1.Text = "Game Collection";
            roThemeContainer1.TransparencyKey = Color.Empty;
            roThemeContainer1.Transparent = false;
            // 
            // txtSearch
            // 
            txtSearch.BackColor = Color.Transparent;
            txtSearch.Location = new Point(16, 56);
            txtSearch.MaxLength = 128;
            txtSearch.Multiline = false;
            txtSearch.Name = "txtSearch";
            txtSearch.ReadOnly = false;
            txtSearch.Size = new Size(340, 32);
            txtSearch.TabIndex = 0;
            txtSearch.TextAlign = HorizontalAlignment.Left;
            txtSearch.UseSystemPasswordChar = false;
            // 
            // cmbLauncherFilter
            // 
            cmbLauncherFilter.BackColor = Color.FromArgb(22, 22, 29);
            cmbLauncherFilter.DrawMode = DrawMode.OwnerDrawFixed;
            cmbLauncherFilter.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbLauncherFilter.Font = new Font("Segoe UI", 9F);
            cmbLauncherFilter.ForeColor = Color.FromArgb(242, 242, 246);
            cmbLauncherFilter.ItemHeight = 26;
            cmbLauncherFilter.Location = new Point(366, 57);
            cmbLauncherFilter.Name = "cmbLauncherFilter";
            cmbLauncherFilter.Size = new Size(164, 32);
            cmbLauncherFilter.TabIndex = 1;
            cmbLauncherFilter.SelectedIndexChanged += cmbLauncherFilter_SelectedIndexChanged;
            // 
            // btnScanGames
            // 
            btnScanGames.AccentColor = Color.FromArgb(214, 28, 52);
            btnScanGames.BackColor = Color.Transparent;
            btnScanGames.CornerRadius = 5;
            btnScanGames.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
            btnScanGames.ForeColor = Color.FromArgb(242, 242, 246);
            btnScanGames.IsPrimaryAction = true;
            btnScanGames.Location = new Point(540, 57);
            btnScanGames.Name = "btnScanGames";
            btnScanGames.Size = new Size(112, 32);
            btnScanGames.TabIndex = 2;
            btnScanGames.Text = "Scan Games";
            btnScanGames.Click += btnScanGames_Click;
            // 
            // btnAddGame
            // 
            btnAddGame.AccentColor = Color.FromArgb(214, 28, 52);
            btnAddGame.BackColor = Color.Transparent;
            btnAddGame.CornerRadius = 5;
            btnAddGame.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
            btnAddGame.ForeColor = Color.FromArgb(242, 242, 246);
            btnAddGame.IsPrimaryAction = false;
            btnAddGame.Location = new Point(660, 57);
            btnAddGame.Name = "btnAddGame";
            btnAddGame.Size = new Size(106, 32);
            btnAddGame.TabIndex = 3;
            btnAddGame.Text = "Add .exe...";
            btnAddGame.Click += btnAddGame_Click;
            // 
            // lblCount
            // 
            lblCount.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            lblCount.ForeColor = Color.FromArgb(162, 162, 176);
            lblCount.Location = new Point(772, 64);
            lblCount.Name = "lblCount";
            lblCount.Size = new Size(132, 20);
            lblCount.TabIndex = 4;
            lblCount.Text = "0 Games";
            lblCount.TextAlign = ContentAlignment.MiddleRight;
            // 
            // flowTiles
            // 
            flowTiles.AutoScroll = true;
            flowTiles.BackColor = Color.FromArgb(13, 13, 18);
            flowTiles.Location = new Point(16, 100);
            flowTiles.Name = "flowTiles";
            flowTiles.Padding = new Padding(10);
            flowTiles.Size = new Size(888, 444);
            flowTiles.TabIndex = 5;
            // 
            // pnlFooter
            // 
            pnlFooter.BackColor = Color.FromArgb(15, 15, 20);
            pnlFooter.Controls.Add(lblSelectedInfo);
            pnlFooter.Controls.Add(btnSetCover);
            pnlFooter.Controls.Add(btnRemove);
            pnlFooter.Controls.Add(btnLaunch);
            pnlFooter.Controls.Add(btnSelect);
            pnlFooter.Controls.Add(btnClose);
            pnlFooter.Location = new Point(16, 554);
            pnlFooter.Name = "pnlFooter";
            pnlFooter.Size = new Size(888, 52);
            pnlFooter.TabIndex = 6;
            // 
            // lblSelectedInfo
            // 
            lblSelectedInfo.AutoEllipsis = true;
            lblSelectedInfo.Font = new Font("Segoe UI", 8.25F);
            lblSelectedInfo.ForeColor = Color.FromArgb(162, 162, 176);
            lblSelectedInfo.Location = new Point(10, 16);
            lblSelectedInfo.Name = "lblSelectedInfo";
            lblSelectedInfo.Size = new Size(340, 20);
            lblSelectedInfo.TabIndex = 0;
            lblSelectedInfo.Text = "Click a game tile to select it, or double-click to apply.";
            lblSelectedInfo.UseMnemonic = false;
            // 
            // btnSetCover
            // 
            btnSetCover.AccentColor = Color.FromArgb(214, 28, 52);
            btnSetCover.BackColor = Color.Transparent;
            btnSetCover.CornerRadius = 5;
            btnSetCover.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnSetCover.ForeColor = Color.FromArgb(242, 242, 246);
            btnSetCover.IsPrimaryAction = false;
            btnSetCover.Location = new Point(358, 10);
            btnSetCover.Name = "btnSetCover";
            btnSetCover.Size = new Size(92, 32);
            btnSetCover.TabIndex = 1;
            btnSetCover.Text = "Set Cover...";
            btnSetCover.Click += btnSetCover_Click;
            // 
            // btnRemove
            // 
            btnRemove.AccentColor = Color.FromArgb(244, 63, 94);
            btnRemove.BackColor = Color.Transparent;
            btnRemove.CornerRadius = 5;
            btnRemove.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnRemove.ForeColor = Color.FromArgb(242, 242, 246);
            btnRemove.IsPrimaryAction = false;
            btnRemove.Location = new Point(458, 10);
            btnRemove.Name = "btnRemove";
            btnRemove.Size = new Size(82, 32);
            btnRemove.TabIndex = 2;
            btnRemove.Text = "Remove";
            btnRemove.Click += btnRemove_Click;
            // 
            // btnLaunch
            // 
            btnLaunch.AccentColor = Color.FromArgb(16, 185, 129);
            btnLaunch.BackColor = Color.Transparent;
            btnLaunch.CornerRadius = 5;
            btnLaunch.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnLaunch.ForeColor = Color.FromArgb(242, 242, 246);
            btnLaunch.IsPrimaryAction = false;
            btnLaunch.Location = new Point(548, 10);
            btnLaunch.Name = "btnLaunch";
            btnLaunch.Size = new Size(106, 32);
            btnLaunch.TabIndex = 3;
            btnLaunch.Text = "Launch Game";
            btnLaunch.Click += btnLaunch_Click;
            // 
            // btnSelect
            // 
            btnSelect.AccentColor = Color.FromArgb(214, 28, 52);
            btnSelect.BackColor = Color.Transparent;
            btnSelect.CornerRadius = 5;
            btnSelect.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
            btnSelect.ForeColor = Color.FromArgb(242, 242, 246);
            btnSelect.IsPrimaryAction = true;
            btnSelect.Location = new Point(662, 10);
            btnSelect.Name = "btnSelect";
            btnSelect.Size = new Size(124, 32);
            btnSelect.TabIndex = 4;
            btnSelect.Text = "Select Game";
            btnSelect.Click += btnSelect_Click;
            // 
            // btnClose
            // 
            btnClose.AccentColor = Color.FromArgb(214, 28, 52);
            btnClose.BackColor = Color.Transparent;
            btnClose.CornerRadius = 5;
            btnClose.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
            btnClose.ForeColor = Color.FromArgb(242, 242, 246);
            btnClose.IsPrimaryAction = false;
            btnClose.Location = new Point(794, 10);
            btnClose.Name = "btnClose";
            btnClose.Size = new Size(84, 32);
            btnClose.TabIndex = 5;
            btnClose.Text = "Close";
            btnClose.Click += btnClose_Click;
            // 
            // GameCollectionDlg
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(9, 9, 12);
            ClientSize = new Size(920, 620);
            Controls.Add(roThemeContainer1);
            Font = new Font("Segoe UI", 9F);
            ForeColor = Color.FromArgb(242, 242, 246);
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "GameCollectionDlg";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Game Collection";
            roThemeContainer1.ResumeLayout(false);
            pnlFooter.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private ROThemeContainer roThemeContainer1;
        private ROTextBox txtSearch;
        private ROComboBox cmbLauncherFilter;
        private ROModernButton btnScanGames;
        private ROModernButton btnAddGame;
        private Label lblCount;
        private FlowLayoutPanel flowTiles;
        private Panel pnlFooter;
        private Label lblSelectedInfo;
        private ROModernButton btnSetCover;
        private ROModernButton btnRemove;
        private ROModernButton btnLaunch;
        private ROModernButton btnSelect;
        private ROModernButton btnClose;
    }
}