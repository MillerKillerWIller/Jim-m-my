Namespace Jim_m_my.UI

    <Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
    Partial Public Class MainForm
        Inherits System.Windows.Forms.Form

        ' Form overrides dispose to clean up the component list.
        <System.Diagnostics.DebuggerNonUserCode()>
        Protected Overrides Sub Dispose(ByVal disposing As Boolean)
            Try
                If disposing AndAlso components IsNot Nothing Then
                    components.Dispose()
                End If
            Finally
                MyBase.Dispose(disposing)
            End Try
        End Sub

        ' Required by the Windows Form Designer
        Private components As System.ComponentModel.IContainer

        ' NOTE: The following procedure is required by the Windows Form Designer
        ' It can be modified using the Windows Form Designer.
        ' Do not modify it using the code editor.
        <System.Diagnostics.DebuggerStepThrough()>
        Private Sub InitializeComponent()
            components = New ComponentModel.Container()
            Dim resources As System.ComponentModel.ComponentResourceManager = New System.ComponentModel.ComponentResourceManager(GetType(MainForm))
            pnlContent = New System.Windows.Forms.Panel()
            pnlFooter = New System.Windows.Forms.Panel()
            tlpFooter = New System.Windows.Forms.TableLayoutPanel()
            pnlFooterLeft = New System.Windows.Forms.Panel()
            pnlStatusIndicator = New System.Windows.Forms.Panel()
            lblStatus = New System.Windows.Forms.Label()
            pnlFooterRight = New System.Windows.Forms.FlowLayoutPanel()
            btnBoost = New ModernButton()
            btnRestore = New ModernButton()
            pnlSidebar = New System.Windows.Forms.Panel()
            flpSidebarNav = New System.Windows.Forms.FlowLayoutPanel()
            pnlHeader = New System.Windows.Forms.Panel()
            tlpHeader = New System.Windows.Forms.TableLayoutPanel()
            pnlHeaderLeft = New System.Windows.Forms.Panel()
            lblTitle = New System.Windows.Forms.Label()
            lblVersion = New System.Windows.Forms.Label()
            pnlHeaderRight = New System.Windows.Forms.Panel()
            btnMinimize = New ModernButton()
            btnClose = New ModernButton()
            _trayMenu = New System.Windows.Forms.ContextMenuStrip(components)
            trayOpenItem = New System.Windows.Forms.ToolStripMenuItem()
            trayExitItem = New System.Windows.Forms.ToolStripMenuItem()
            _trayIcon = New System.Windows.Forms.NotifyIcon(components)
            pnlFooter.SuspendLayout()
            tlpFooter.SuspendLayout()
            pnlFooterLeft.SuspendLayout()
            pnlFooterRight.SuspendLayout()
            pnlSidebar.SuspendLayout()
            pnlHeader.SuspendLayout()
            tlpHeader.SuspendLayout()
            pnlHeaderLeft.SuspendLayout()
            pnlHeaderRight.SuspendLayout()
            _trayMenu.SuspendLayout()
            SuspendLayout()
            ' 
            ' pnlContent
            ' 
            pnlContent.BackColor = Drawing.Color.FromArgb(CByte(16), CByte(16), CByte(20))
            pnlContent.Dock = System.Windows.Forms.DockStyle.Fill
            pnlContent.Location = New System.Drawing.Point(320, 76)
            pnlContent.Name = "pnlContent"
            pnlContent.Padding = New System.Windows.Forms.Padding(24)
            pnlContent.Size = New System.Drawing.Size(1120, 724)
            pnlContent.TabIndex = 0
            ' 
            ' pnlFooter
            ' 
            pnlFooter.BackColor = Drawing.Color.FromArgb(CByte(22), CByte(22), CByte(28))
            pnlFooter.Controls.Add(tlpFooter)
            pnlFooter.Dock = System.Windows.Forms.DockStyle.Bottom
            pnlFooter.Location = New System.Drawing.Point(320, 800)
            pnlFooter.Name = "pnlFooter"
            pnlFooter.Padding = New System.Windows.Forms.Padding(16)
            pnlFooter.Size = New System.Drawing.Size(1120, 100)
            pnlFooter.TabIndex = 1
            ' 
            ' tlpFooter
            ' 
            tlpFooter.BackColor = Drawing.Color.FromArgb(CByte(22), CByte(22), CByte(28))
            tlpFooter.ColumnCount = 2
            tlpFooter.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F))
            tlpFooter.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle())
            tlpFooter.Controls.Add(pnlFooterLeft, 0, 0)
            tlpFooter.Controls.Add(pnlFooterRight, 1, 0)
            tlpFooter.Dock = System.Windows.Forms.DockStyle.Fill
            tlpFooter.Location = New System.Drawing.Point(16, 16)
            tlpFooter.Name = "tlpFooter"
            tlpFooter.RowCount = 1
            tlpFooter.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F))
            tlpFooter.Size = New System.Drawing.Size(1088, 68)
            tlpFooter.TabIndex = 0
            ' 
            ' pnlFooterLeft
            ' 
            pnlFooterLeft.BackColor = Drawing.Color.Transparent
            pnlFooterLeft.Controls.Add(pnlStatusIndicator)
            pnlFooterLeft.Controls.Add(lblStatus)
            pnlFooterLeft.Dock = System.Windows.Forms.DockStyle.Fill
            pnlFooterLeft.Location = New System.Drawing.Point(0, 0)
            pnlFooterLeft.Margin = New System.Windows.Forms.Padding(0)
            pnlFooterLeft.Name = "pnlFooterLeft"
            pnlFooterLeft.Padding = New System.Windows.Forms.Padding(0)
            pnlFooterLeft.Size = New System.Drawing.Size(600, 68)
            pnlFooterLeft.TabIndex = 0
            ' 
            ' pnlStatusIndicator
            ' 
            pnlStatusIndicator.BackColor = Drawing.Color.FromArgb(CByte(100), CByte(100), CByte(120))
            pnlStatusIndicator.Location = New System.Drawing.Point(0, 29)
            pnlStatusIndicator.Name = "pnlStatusIndicator"
            pnlStatusIndicator.Size = New System.Drawing.Size(10, 10)
            pnlStatusIndicator.TabIndex = 0
            ' 
            ' lblStatus
            ' 
            lblStatus.AutoSize = True
            lblStatus.Font = New System.Drawing.Font("Segoe UI", 13F)
            lblStatus.ForeColor = Drawing.Color.FromArgb(CByte(160), CByte(160), CByte(175))
            lblStatus.Location = New System.Drawing.Point(20, 22)
            lblStatus.Name = "lblStatus"
            lblStatus.Size = New System.Drawing.Size(156, 25)
            lblStatus.TabIndex = 1
            lblStatus.Text = "Status: Bereit"
            ' 
            ' pnlFooterRight
            ' 
            pnlFooterRight.AutoSize = False
            pnlFooterRight.BackColor = Drawing.Color.FromArgb(CByte(22), CByte(22), CByte(28))
            pnlFooterRight.Controls.Add(btnRestore)
            pnlFooterRight.Controls.Add(btnBoost)
            pnlFooterRight.Dock = System.Windows.Forms.DockStyle.Fill
            pnlFooterRight.FlowDirection = System.Windows.Forms.FlowDirection.LeftToRight
            pnlFooterRight.Location = New System.Drawing.Point(600, 0)
            pnlFooterRight.Margin = New System.Windows.Forms.Padding(0)
            pnlFooterRight.Name = "pnlFooterRight"
            pnlFooterRight.Padding = New System.Windows.Forms.Padding(0, 12, 0, 12)
            pnlFooterRight.Size = New System.Drawing.Size(488, 68)
            pnlFooterRight.TabIndex = 1
            pnlFooterRight.WrapContents = False
            ' 
            ' btnBoost
            ' 
            btnBoost.AutoSize = False
            btnBoost.BackColor = Drawing.Color.FromArgb(CByte(0), CByte(200), CByte(120))
            btnBoost.ButtonVariant = ModernTheme.ButtonVariant.Primary
            btnBoost.CornerRadius = 8
            btnBoost.FlatStyle = System.Windows.Forms.FlatStyle.Flat
            btnBoost.Font = New System.Drawing.Font("Segoe UI", 13F)
            btnBoost.ForeColor = Drawing.Color.White
            btnBoost.Icon = Nothing
            btnBoost.IconAlign = Drawing.ContentAlignment.MiddleLeft
            btnBoost.Location = New System.Drawing.Point(248, 12)
            btnBoost.Margin = New System.Windows.Forms.Padding(8, 0, 0, 0)
            btnBoost.Name = "btnBoost"
            btnBoost.Padding = New System.Windows.Forms.Padding(16, 8, 16, 8)
            btnBoost.Size = New System.Drawing.Size(240, 44)
            btnBoost.TabIndex = 0
            btnBoost.Text = "🚀  BOOST STARTEN"
            btnBoost.UseCompatibleTextRendering = True
            btnBoost.UseVisualStyleBackColor = False
            ' 
            ' btnRestore
            ' 
            btnRestore.AutoSize = False
            btnRestore.BackColor = Drawing.Color.FromArgb(CByte(30), CByte(30), CByte(38))
            btnRestore.ButtonVariant = ModernTheme.ButtonVariant.Secondary
            btnRestore.CornerRadius = 8
            btnRestore.Enabled = False
            btnRestore.FlatAppearance.BorderColor = Drawing.Color.FromArgb(CByte(45), CByte(45), CByte(55))
            btnRestore.FlatStyle = System.Windows.Forms.FlatStyle.Flat
            btnRestore.Font = New System.Drawing.Font("Segoe UI", 13F)
            btnRestore.ForeColor = Drawing.Color.FromArgb(CByte(245), CByte(245), CByte(250))
            btnRestore.Icon = Nothing
            btnRestore.IconAlign = Drawing.ContentAlignment.MiddleLeft
            btnRestore.Location = New System.Drawing.Point(0, 12)
            btnRestore.Margin = New System.Windows.Forms.Padding(0)
            btnRestore.Name = "btnRestore"
            btnRestore.Padding = New System.Windows.Forms.Padding(16, 8, 16, 8)
            btnRestore.Size = New System.Drawing.Size(240, 44)
            btnRestore.TabIndex = 1
            btnRestore.Text = "🔄  WIEDERHERSTELLEN"
            btnRestore.UseCompatibleTextRendering = True
            btnRestore.UseVisualStyleBackColor = False
            ' 
            ' pnlSidebar
            ' 
            pnlSidebar.BackColor = Drawing.Color.FromArgb(CByte(22), CByte(22), CByte(28))
            pnlSidebar.Controls.Add(flpSidebarNav)
            pnlSidebar.Dock = System.Windows.Forms.DockStyle.Left
            pnlSidebar.Location = New System.Drawing.Point(0, 76)
            pnlSidebar.MinimumSize = New System.Drawing.Size(320, 0)
            pnlSidebar.Name = "pnlSidebar"
            pnlSidebar.Size = New System.Drawing.Size(320, 824)
            pnlSidebar.TabIndex = 2
            ' 
            ' flpSidebarNav
            ' 
            flpSidebarNav.AutoScroll = True
            flpSidebarNav.BackColor = Drawing.Color.FromArgb(CByte(22), CByte(22), CByte(28))
            flpSidebarNav.Dock = System.Windows.Forms.DockStyle.Fill
            flpSidebarNav.FlowDirection = System.Windows.Forms.FlowDirection.TopDown
            flpSidebarNav.Location = New System.Drawing.Point(0, 0)
            flpSidebarNav.Name = "flpSidebarNav"
            flpSidebarNav.Padding = New System.Windows.Forms.Padding(12)
            flpSidebarNav.Size = New System.Drawing.Size(320, 824)
            flpSidebarNav.TabIndex = 0
            flpSidebarNav.WrapContents = False
            ' 
            ' pnlHeader
            ' 
            pnlHeader.BackColor = Drawing.Color.FromArgb(CByte(22), CByte(22), CByte(28))
            pnlHeader.Controls.Add(tlpHeader)
            pnlHeader.Dock = System.Windows.Forms.DockStyle.Top
            pnlHeader.Location = New System.Drawing.Point(0, 0)
            pnlHeader.Name = "pnlHeader"
            pnlHeader.Padding = New System.Windows.Forms.Padding(16, 8, 16, 8)
            pnlHeader.Size = New System.Drawing.Size(1440, 76)
            pnlHeader.TabIndex = 3
            ' 
            ' tlpHeader
            ' 
            tlpHeader.BackColor = Drawing.Color.Transparent
            tlpHeader.ColumnCount = 2
            tlpHeader.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F))
            tlpHeader.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle())
            tlpHeader.Controls.Add(pnlHeaderLeft, 0, 0)
            tlpHeader.Controls.Add(pnlHeaderRight, 1, 0)
            tlpHeader.Dock = System.Windows.Forms.DockStyle.Fill
            tlpHeader.Location = New System.Drawing.Point(16, 8)
            tlpHeader.Name = "tlpHeader"
            tlpHeader.RowCount = 1
            tlpHeader.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F))
            tlpHeader.Size = New System.Drawing.Size(1408, 60)
            tlpHeader.TabIndex = 0
            ' 
            ' pnlHeaderLeft
            ' 
            pnlHeaderLeft.BackColor = Drawing.Color.Transparent
            pnlHeaderLeft.Controls.Add(lblTitle)
            pnlHeaderLeft.Controls.Add(lblVersion)
            pnlHeaderLeft.Dock = System.Windows.Forms.DockStyle.Fill
            pnlHeaderLeft.Location = New System.Drawing.Point(0, 0)
            pnlHeaderLeft.Margin = New System.Windows.Forms.Padding(0)
            pnlHeaderLeft.Name = "pnlHeaderLeft"
            pnlHeaderLeft.Padding = New System.Windows.Forms.Padding(0)
            pnlHeaderLeft.Size = New System.Drawing.Size(1332, 60)
            pnlHeaderLeft.TabIndex = 0
            ' 
            ' lblTitle
            ' 
            lblTitle.AutoSize = True
            lblTitle.Dock = System.Windows.Forms.DockStyle.Top
            lblTitle.Font = New System.Drawing.Font("Segoe UI", 20F, Drawing.FontStyle.Bold)
            lblTitle.ForeColor = Drawing.Color.FromArgb(CByte(0), CByte(200), CByte(120))
            lblTitle.Location = New System.Drawing.Point(0, 0)
            lblTitle.Name = "lblTitle"
            lblTitle.Size = New System.Drawing.Size(225, 37)
            lblTitle.TabIndex = 0
            lblTitle.Text = "  Jim-m-my"
            ' 
            ' lblVersion
            ' 
            lblVersion.AutoSize = True
            lblVersion.Dock = System.Windows.Forms.DockStyle.Bottom
            lblVersion.Font = New System.Drawing.Font("Segoe UI", 11F)
            lblVersion.ForeColor = Drawing.Color.FromArgb(CByte(100), CByte(100), CByte(120))
            lblVersion.Location = New System.Drawing.Point(0, 39)
            lblVersion.Name = "lblVersion"
            lblVersion.Size = New System.Drawing.Size(192, 21)
            lblVersion.TabIndex = 1
            lblVersion.Text = "v1.0.0  •  Jim-m-my"
            ' 
            ' pnlHeaderRight
            ' 
            pnlHeaderRight.BackColor = Drawing.Color.Transparent
            pnlHeaderRight.Controls.Add(btnMinimize)
            pnlHeaderRight.Controls.Add(btnClose)
            pnlHeaderRight.Dock = System.Windows.Forms.DockStyle.Fill
            pnlHeaderRight.Location = New System.Drawing.Point(1332, 0)
            pnlHeaderRight.Margin = New System.Windows.Forms.Padding(0)
            pnlHeaderRight.Name = "pnlHeaderRight"
            pnlHeaderRight.Padding = New System.Windows.Forms.Padding(0)
            pnlHeaderRight.Size = New System.Drawing.Size(76, 60)
            pnlHeaderRight.TabIndex = 1
            ' 
            ' btnMinimize
            ' 
            btnMinimize.Anchor = System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left
            btnMinimize.BackColor = Drawing.Color.FromArgb(CByte(22), CByte(22), CByte(28))
            btnMinimize.ButtonVariant = ModernTheme.ButtonVariant.Ghost
            btnMinimize.CornerRadius = 8
            btnMinimize.FlatStyle = System.Windows.Forms.FlatStyle.Flat
            btnMinimize.Font = New System.Drawing.Font("Segoe UI", 13F)
            btnMinimize.ForeColor = Drawing.Color.FromArgb(CByte(160), CByte(160), CByte(175))
            btnMinimize.Icon = Nothing
            btnMinimize.IconAlign = Drawing.ContentAlignment.MiddleLeft
            btnMinimize.Location = New System.Drawing.Point(0, 14)
            btnMinimize.Margin = New System.Windows.Forms.Padding(4, 0, 0, 0)
            btnMinimize.Name = "btnMinimize"
            btnMinimize.Size = New System.Drawing.Size(36, 32)
            btnMinimize.TabIndex = 0
            btnMinimize.Text = "─"
            btnMinimize.UseCompatibleTextRendering = True
            btnMinimize.UseVisualStyleBackColor = False
            ' 
            ' btnClose
            ' 
            btnClose.Anchor = System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left
            btnClose.BackColor = Drawing.Color.FromArgb(CByte(220), CByte(70), CByte(70))
            btnClose.ButtonVariant = ModernTheme.ButtonVariant.Danger
            btnClose.CornerRadius = 8
            btnClose.FlatStyle = System.Windows.Forms.FlatStyle.Flat
            btnClose.Font = New System.Drawing.Font("Segoe UI", 13F)
            btnClose.ForeColor = Drawing.Color.White
            btnClose.Icon = Nothing
            btnClose.IconAlign = Drawing.ContentAlignment.MiddleLeft
            btnClose.Location = New System.Drawing.Point(40, 14)
            btnClose.Margin = New System.Windows.Forms.Padding(4, 0, 0, 0)
            btnClose.Name = "btnClose"
            btnClose.Size = New System.Drawing.Size(36, 32)
            btnClose.TabIndex = 1
            btnClose.Text = "✕"
            btnClose.UseCompatibleTextRendering = True
            btnClose.UseVisualStyleBackColor = False
            ' 
            ' _trayMenu
            ' 
            _trayMenu.ImageScalingSize = New System.Drawing.Size(22, 22)
            _trayMenu.Items.AddRange(New System.Windows.Forms.ToolStripItem() {trayOpenItem, trayExitItem})
            _trayMenu.Name = "_trayMenu"
            _trayMenu.Size = New System.Drawing.Size(148, 60)
            ' 
            ' trayOpenItem
            ' 
            trayOpenItem.Name = "trayOpenItem"
            trayOpenItem.Size = New System.Drawing.Size(147, 28)
            trayOpenItem.Text = "Öffnen"
            ' 
            ' trayExitItem
            ' 
            trayExitItem.Name = "trayExitItem"
            trayExitItem.Size = New System.Drawing.Size(147, 28)
            trayExitItem.Text = "Beenden"
            ' 
            ' _trayIcon
            ' 
            _trayIcon.ContextMenuStrip = _trayMenu
            _trayIcon.Icon = CType(resources.GetObject("_trayIcon.Icon"), Drawing.Icon)
            _trayIcon.Text = "Jim-m-my"
            ' 
            ' MainForm
            ' 
            AutoScaleDimensions = New System.Drawing.SizeF(96.0F, 96.0F)
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi
            BackColor = Drawing.Color.FromArgb(CByte(16), CByte(16), CByte(20))
            ClientSize = New System.Drawing.Size(1440, 900)
            Controls.Add(pnlContent)
            Controls.Add(pnlFooter)
            Controls.Add(pnlSidebar)
            Controls.Add(pnlHeader)
            DoubleBuffered = True
            Font = New System.Drawing.Font("Segoe UI", 13F)
            ForeColor = Drawing.Color.FromArgb(CByte(245), CByte(245), CByte(250))
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.None
            KeyPreview = True
            MinimumSize = New System.Drawing.Size(1280, 800)
            Name = "MainForm"
            StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen
            pnlFooter.ResumeLayout(False)
            tlpFooter.ResumeLayout(False)
            tlpFooter.PerformLayout()
            pnlFooterLeft.ResumeLayout(False)
            pnlFooterLeft.PerformLayout()
            pnlFooterRight.ResumeLayout(False)
            pnlFooterRight.PerformLayout()
            pnlSidebar.ResumeLayout(False)
            pnlHeader.ResumeLayout(False)
            tlpHeader.ResumeLayout(False)
            pnlHeaderLeft.ResumeLayout(False)
            pnlHeaderLeft.PerformLayout()
            pnlHeaderRight.ResumeLayout(False)
            _trayMenu.ResumeLayout(False)
            ResumeLayout(False)
        End Sub

        Friend WithEvents pnlSidebar As System.Windows.Forms.Panel
        Friend WithEvents pnlHeader As System.Windows.Forms.Panel
        Friend WithEvents pnlContent As System.Windows.Forms.Panel
        Friend WithEvents pnlFooter As System.Windows.Forms.Panel
        Friend WithEvents tlpFooter As System.Windows.Forms.TableLayoutPanel
        Friend WithEvents pnlFooterLeft As System.Windows.Forms.Panel
        Friend WithEvents pnlFooterRight As System.Windows.Forms.FlowLayoutPanel
        Friend WithEvents tlpHeader As System.Windows.Forms.TableLayoutPanel
        Friend WithEvents pnlHeaderLeft As System.Windows.Forms.Panel
        Friend WithEvents pnlHeaderRight As System.Windows.Forms.Panel
        Friend WithEvents lblTitle As System.Windows.Forms.Label
        Friend WithEvents lblVersion As System.Windows.Forms.Label
        Friend WithEvents btnMinimize As ModernButton
        Friend WithEvents btnClose As ModernButton
        Friend WithEvents lblStatus As System.Windows.Forms.Label
        Friend WithEvents btnBoost As ModernButton
        Friend WithEvents btnRestore As ModernButton
        Friend WithEvents pnlStatusIndicator As System.Windows.Forms.Panel
        Friend WithEvents flpSidebarNav As System.Windows.Forms.FlowLayoutPanel
        Friend WithEvents _trayMenu As System.Windows.Forms.ContextMenuStrip
        Friend WithEvents trayOpenItem As System.Windows.Forms.ToolStripMenuItem
        Friend WithEvents trayExitItem As System.Windows.Forms.ToolStripMenuItem
        Friend WithEvents _trayIcon As System.Windows.Forms.NotifyIcon

    End Class

End Namespace