Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms
Imports Jim_m_my.Core

Namespace Jim_m_my.UI.Modules

    ''' <summary>Overlay & Hook Manager (ZeroHook Kernkomponente) - blocks overlay DLLs, scans hooks, manages exclusions.</summary>
    Public Class ModuleOverlayHookManager
        Inherits UserControl

        Private ReadOnly _zeroHook As ZeroHookService
        Private ReadOnly _changeLog As ChangeLogManager

        Public Property ZeroHookEnabled As Boolean = True

        Private dgvDLLs As DataGridView
        Private dgvVulkanLayers As DataGridView
        Private dgvHookDetections As DataGridView
        Private lstLog As ListBox
        Private btnBlockAll As Button
        Private btnUnblockAll As Button
        Private btnScanHooks As Button
        Private btnRefresh As Button
        Private btnManageExclusions As Button
        Private pgbProgress As ProgressBar
        Private lblStatus As Label

        ''' <summary>Initializes a new instance with ZeroHook service and change log.</summary>
        Public Sub New(zeroHook As ZeroHookService, changeLog As ChangeLogManager)
            _zeroHook = zeroHook
            _changeLog = changeLog
            InitializeComponent()
            LoadData()
        End Sub

        Private Sub InitializeComponent()
            Me.Dock = DockStyle.Fill
            Me.BackColor = Color.FromArgb(18, 18, 22)
            Me.Padding = New Padding(20)

            Dim pnlMain As New TableLayoutPanel With {
                .Dock = DockStyle.Fill,
                .ColumnCount = 1,
                .RowCount = 3,
                .BackColor = Color.Transparent
            }
            pnlMain.RowStyles.Add(New RowStyle(SizeType.AutoSize))
            pnlMain.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
            pnlMain.RowStyles.Add(New RowStyle(SizeType.Absolute, 180))

            ' Header with actions
            Dim lblTitle As New Label With {
                .Text = "🛡 Overlay & Hook Manager (ZeroHook Kernkomponente)",
                .Font = New Font("Segoe UI", 12, FontStyle.Bold),
                .ForeColor = Color.FromArgb(255, 180, 0)
            }

            btnBlockAll = CreateActionButton("🛡 ALLES BLOCKIEREN", Color.FromArgb(0, 170, 90), AddressOf BtnBlockAll_Click)

            btnUnblockAll = CreateActionButton("🔓 ALLES FREIGEBEN", Color.FromArgb(180, 70, 70), AddressOf BtnUnblockAll_Click)

            btnScanHooks = CreateActionButton("🔍 HOOKS SCANNEN", Color.FromArgb(60, 40, 80), AddressOf BtnScanHooks_Click)
            btnScanHooks.ForeColor = Color.FromArgb(200, 150, 255)

            btnRefresh = CreateActionButton("🔄 AKTUALISIEREN", Color.FromArgb(60, 60, 75), AddressOf BtnRefresh_Click)

            btnManageExclusions = CreateActionButton("🚫 AUSSCHLÜSSE", Color.FromArgb(60, 60, 75), AddressOf BtnManageExclusions_Click)

            Dim pnlHeader = ModernTheme.CreateModuleHeader(lblTitle,
                New Control() {btnBlockAll, btnUnblockAll, btnScanHooks, btnRefresh, btnManageExclusions})
            pnlMain.Controls.Add(pnlHeader, 0, 0)

            ' Content: Three tabs
            Dim tabControl As New TabControl With {
                .Dock = DockStyle.Fill,
                .Font = New Font("Segoe UI", 9),
                .DrawMode = TabDrawMode.OwnerDrawFixed,
                .ItemSize = New Size(120, 30)
            }
            AddHandler tabControl.DrawItem, AddressOf TabControl_DrawItem

            ' Tab 1: Overlay DLLs
            Dim tabDLLs = New TabPage("Overlay DLLs")
            tabDLLs.BackColor = Color.FromArgb(24, 24, 30)
            dgvDLLs = CreateDataGridView()
            dgvDLLs.Dock = DockStyle.Fill
            dgvDLLs.Columns.AddRange({
                New DataGridViewCheckBoxColumn With {.Name = "Block", .HeaderText = "🛡", .Width = 40, .ReadOnly = False},
                New DataGridViewTextBoxColumn With {.Name = "DLLName", .HeaderText = "DLL Name", .Width = 250, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Category", .HeaderText = "Kategorie", .Width = 150, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Path", .HeaderText = "Pfad", .AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Status", .HeaderText = "Status", .Width = 120, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "BlockedAt", .HeaderText = "Blockiert am", .Width = 140, .ReadOnly = True}
            })
            tabDLLs.Controls.Add(dgvDLLs)
            tabControl.TabPages.Add(tabDLLs)

            ' Tab 2: Vulkan Layers
            Dim tabVulkan = New TabPage("Vulkan Implicit Layers")
            tabVulkan.BackColor = Color.FromArgb(24, 24, 30)
            dgvVulkanLayers = CreateDataGridView()
            dgvVulkanLayers.Dock = DockStyle.Fill
            dgvVulkanLayers.Columns.AddRange({
                New DataGridViewCheckBoxColumn With {.Name = "Block", .HeaderText = "🛡", .Width = 40, .ReadOnly = False},
                New DataGridViewTextBoxColumn With {.Name = "LayerName", .HeaderText = "Layer Name", .Width = 300, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Path", .HeaderText = "Pfad", .AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Status", .HeaderText = "Status", .Width = 120, .ReadOnly = True}
            })
            tabVulkan.Controls.Add(dgvVulkanLayers)
            tabControl.TabPages.Add(tabVulkan)

            ' Tab 3: Live Hook Detection
            Dim tabHooks = New TabPage("Live Hook Detection")
            tabHooks.BackColor = Color.FromArgb(24, 24, 30)
            dgvHookDetections = CreateDataGridView()
            dgvHookDetections.Dock = DockStyle.Fill
            dgvHookDetections.Columns.AddRange({
                New DataGridViewTextBoxColumn With {.Name = "ProcessName", .HeaderText = "Prozess", .Width = 200, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "PID", .HeaderText = "PID", .Width = 80, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "ModuleName", .HeaderText = "Modul", .Width = 200, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Category", .HeaderText = "Typ", .Width = 120, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "BaseAddress", .HeaderText = "Base Addr", .Width = 120, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Path", .HeaderText = "Pfad", .AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, .ReadOnly = True}
            })
            tabHooks.Controls.Add(dgvHookDetections)
            tabControl.TabPages.Add(tabHooks)

            pnlMain.Controls.Add(tabControl, 0, 1)

            ' Footer: Log
            Dim pnlFooter As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(0, 10, 0, 0)}
            Dim lblLogTitle As New Label With {
                .Text = "📋 ZeroHook Log",
                .Font = New Font("Segoe UI", 10, FontStyle.Bold),
                .ForeColor = Color.FromArgb(255, 180, 0),
                .Location = New Point(0, 0),
                .AutoSize = True
            }

            lstLog = New ListBox With {
                .Location = New Point(0, 30),
                .Size = New Size(pnlFooter.Width - 20, pnlFooter.Height - 70),
                .BackColor = Color.FromArgb(12, 12, 16),
                .ForeColor = Color.FromArgb(0, 255, 140),
                .BorderStyle = BorderStyle.FixedSingle,
                .Font = New Font("Consolas", 8.5F),
                .ItemHeight = 16,
                .Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
            }

            pgbProgress = New ProgressBar With {
                .Location = New Point(0, pnlFooter.Height - 30),
                .Size = New Size(300, 6),
                .Style = ProgressBarStyle.Continuous,
                .ForeColor = Color.FromArgb(255, 180, 0),
                .BackColor = Color.FromArgb(30, 30, 38),
                .Visible = False,
                .Anchor = AnchorStyles.Bottom Or AnchorStyles.Left
            }

            lblStatus = New Label With {
                .Text = "Bereit",
                .Font = New Font("Segoe UI", 8),
                .ForeColor = Color.Silver,
                .Location = New Point(310, pnlFooter.Height - 30),
                .AutoSize = True,
                .Anchor = AnchorStyles.Bottom Or AnchorStyles.Left
            }

            pnlFooter.Controls.AddRange({lblLogTitle, lstLog, pgbProgress, lblStatus})
            pnlMain.Controls.Add(pnlFooter, 0, 2)

            Me.Controls.Add(pnlMain)
        End Sub

        ''' <summary>Creates a styled action button.</summary>
        Private Function CreateActionButton(text As String, color As Color, handler As EventHandler) As Button
            Dim btn = New Button With {
                .Text = text,
                .Size = New Size(160, 36),
                .FlatStyle = FlatStyle.Flat,
                .BackColor = color,
                .ForeColor = Color.White,
                .Font = New Font("Segoe UI", 9, FontStyle.Bold),
                .Cursor = Cursors.Hand
            }
            btn.FlatAppearance.BorderSize = 0
            btn.FlatAppearance.MouseOverBackColor = ControlPaint.Light(color)
            AddHandler btn.Click, handler
            Return btn
        End Function

        ''' <summary>Creates a styled DataGridView.</summary>
        Private Function CreateDataGridView() As DataGridView
            Dim dgv = New DataGridView With {
                .BackgroundColor = Color.FromArgb(24, 24, 30),
                .BorderStyle = BorderStyle.None,
                .GridColor = Color.FromArgb(40, 40, 50),
                .EnableHeadersVisualStyles = False,
                .ColumnHeadersDefaultCellStyle = New DataGridViewCellStyle With {
                    .BackColor = Color.FromArgb(30, 30, 38),
                    .ForeColor = Color.White,
                    .Font = New Font("Segoe UI", 9, FontStyle.Bold),
                    .Padding = New Padding(5)
                },
                .DefaultCellStyle = New DataGridViewCellStyle With {
                    .BackColor = Color.FromArgb(24, 24, 30),
                    .ForeColor = Color.White,
                    .Font = New Font("Segoe UI", 8.5F),
                    .Padding = New Padding(5),
                    .SelectionBackColor = Color.FromArgb(0, 170, 90)
                },
                .RowHeadersVisible = False,
                .AllowUserToAddRows = False,
                .AllowUserToDeleteRows = False,
                .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                .MultiSelect = False,
                .AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells
            }
            dgv.AlternatingRowsDefaultCellStyle = New DataGridViewCellStyle With {.BackColor = Color.FromArgb(28, 28, 34)}
            Return dgv
        End Function

        ''' <summary>Custom tab drawing for consistent dark theme.</summary>
        Private Sub TabControl_DrawItem(sender As Object, e As DrawItemEventArgs)
            Dim tabControl = DirectCast(sender, TabControl)
            Dim tabPage = tabControl.TabPages(e.Index)
            Dim rect = tabControl.GetTabRect(e.Index)
            Dim selected = (e.State And DrawItemState.Selected) = DrawItemState.Selected

            Dim backColor = If(selected, Color.FromArgb(0, 170, 90), Color.FromArgb(30, 30, 38))
            Dim textColor = If(selected, Color.White, Color.Silver)

            Using brush As New SolidBrush(backColor)
                e.Graphics.FillRectangle(brush, rect)
            End Using

            Using brush As New SolidBrush(textColor)
                Dim sf As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center}
                e.Graphics.DrawString(tabPage.Text, tabControl.Font, brush, rect, sf)
            End Using
        End Sub

        ''' <summary>Loads all data (DLLs, Vulkan layers, hook detections).</summary>
        Private Async Sub LoadData()
            Await RefreshDLLListAsync()
            Await RefreshVulkanListAsync()
            Await RefreshHookDetectionsAsync()
        End Sub

        ''' <summary>Refreshes the blocked DLL list from ZeroHook settings.</summary>
        Private Async Function RefreshDLLListAsync() As Task
            SetStatus("Lade blockierte DLLs...", True)
            Dim settings = Await Task.Run(Function() _zeroHook.GetSettings())
            Me.Invoke(Sub()
                          dgvDLLs.Rows.Clear()
                          For Each kvp In settings.BlockedDLLs
                              Dim entry = kvp.Value
                              dgvDLLs.Rows.Add(True, entry.DLLName, entry.Category, entry.FilePath,
                                              "Blockiert", entry.BlockedAt.ToString("HH:mm:ss"))
                          Next
                          lblStatus.Text = $"{dgvDLLs.Rows.Count} blockierte DLLs geladen"
                      End Sub)
            SetStatus("Fertig", False)
        End Function

        ''' <summary>Refreshes the Vulkan implicit layer list from blocked files log.</summary>
        Private Async Function RefreshVulkanListAsync() As Task
            ' Vulkan layers are recorded in the blocked-files log.
            Dim blockedFiles = Await Task.Run(Function() _zeroHook.GetBlockedFiles())
            Me.Invoke(Sub()
                          dgvVulkanLayers.Rows.Clear()
                          For Each entry In blockedFiles.Where(Function(e) e.Category = "VulkanLayer")
                              dgvVulkanLayers.Rows.Add(True, entry.DLLName, entry.FilePath, "Blockiert")
                          Next
                      End Sub)
        End Function

        ''' <summary>Refreshes the live hook detection list.</summary>
        Private Async Function RefreshHookDetectionsAsync() As Task
            SetStatus("Scanne Hooks...", True)
            Dim detections = Await Task.Run(Function() _zeroHook.GetHookDetections())
            Me.Invoke(Sub()
                          dgvHookDetections.Rows.Clear()
                          For Each det In detections
                              For Each hk In det.Hooks
                                  dgvHookDetections.Rows.Add(det.ProcessName, det.ProcessId, hk.ModuleName,
                                                             hk.Category, hk.BaseAddress, hk.FilePath)
                              Next
                          Next
                          lblStatus.Text = $"{dgvHookDetections.Rows.Count} Hooks in {detections.Count} Prozessen gefunden"
                      End Sub)
            SetStatus("Fertig", False)
        End Function

        ''' <summary>Applies ZeroHook ACL blocking to all known overlay DLLs.</summary>
        Private Async Sub BtnBlockAll_Click(sender As Object, e As EventArgs)
            btnBlockAll.Enabled = False
            SetStatus("Wende ZeroHook Block an...", True)
            pgbProgress.Visible = True
            pgbProgress.Style = ProgressBarStyle.Marquee

            Dim result = Await _zeroHook.ApplyBlockAsync(True)
            pgbProgress.Visible = False
            pgbProgress.Style = ProgressBarStyle.Continuous
            btnBlockAll.Enabled = True

            If result.Success Then
                AddLog($"[ZeroHook] ✓ {result.BlockedCount} DLLs blockiert, {result.FailedCount} fehlgeschlagen")
                _changeLog.LogChange(New ChangeLogEntry With {.ModuleName = "ZeroHook", .Action = ChangeAction.Blocked, .Target = $"{result.BlockedCount} DLLs", .CanUndo = True})
            Else
                AddLog($"[ZeroHook] ✗ {result.ErrorMessage}", LogLevel.Error)
            End If
            Await RefreshDLLListAsync()
            SetStatus("Fertig", False)
        End Sub

        ''' <summary>Removes all ZeroHook blocks (full restore).</summary>
        Private Async Sub BtnUnblockAll_Click(sender As Object, e As EventArgs)
            If MessageBox.Show("Alle ZeroHook Blöcke entfernen? Dies stellt die Original-Berechtigungen aller DLLs wieder her.", "Bestätigen", MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Return

            btnUnblockAll.Enabled = False
            SetStatus("Entferne ZeroHook Blöcke...", True)
            pgbProgress.Visible = True
            pgbProgress.Style = ProgressBarStyle.Marquee

            Dim result = Await _zeroHook.RemoveBlockAsync()
            pgbProgress.Visible = False
            pgbProgress.Style = ProgressBarStyle.Continuous
            btnUnblockAll.Enabled = True

            If result.Success Then
                AddLog($"[ZeroHook] ✓ {result.BlockedCount} DLLs wiederhergestellt")
            Else
                AddLog($"[ZeroHook] ✗ Fehler", LogLevel.Error)
            End If
            Await RefreshDLLListAsync()
            SetStatus("Fertig", False)
        End Sub

        ''' <summary>Scans running processes for overlay hooks.</summary>
        Private Async Sub BtnScanHooks_Click(sender As Object, e As EventArgs)
            btnScanHooks.Enabled = False
            SetStatus("Scanne laufende Spiele auf Overlay-Hooks...", True)

            Dim detections = Await _zeroHook.ScanHooksAsync()
            AddLog($"[Hook Scan] {detections.Count} Prozesse mit Hooks gefunden")
            For Each det In detections
                AddLog($"  {det.ProcessName} (PID: {det.ProcessId}): {det.Hooks.Count} Hook(s)")
                For Each hk In det.Hooks
                    AddLog($"    -> {hk.ModuleName} [{hk.Category}] @ {hk.BaseAddress}")
                Next
            Next

            Await RefreshHookDetectionsAsync()
            btnScanHooks.Enabled = True
            SetStatus("Scan abgeschlossen", False)
        End Sub

        ''' <summary>Refreshes all data.</summary>
        Private Sub BtnRefresh_Click(sender As Object, e As EventArgs)
            LoadData()
        End Sub

        ''' <summary>Opens the exclusion manager dialog.</summary>
        Private Async Sub BtnManageExclusions_Click(sender As Object, e As EventArgs)
            Using dlg As New ExclusionManagerDialog(_zeroHook)
                dlg.ShowDialog(Me)
            End Using
            Await RefreshDLLListAsync()
        End Sub

        ''' <summary>Updates the status label and progress bar (handle-safe).</summary>
        Private Sub SetStatus(text As String, loading As Boolean)
            Try
                If Me.IsHandleCreated Then
                    Me.BeginInvoke(Sub()
                                       If Not Me.IsDisposed Then
                                           lblStatus.Text = text
                                           pgbProgress.Visible = loading
                                           If loading Then pgbProgress.Style = ProgressBarStyle.Marquee
                                       End If
                                   End Sub)
                End If
            Catch ex As InvalidOperationException
                ' Ignore if handle not created or disposed
            End Try
        End Sub

        ''' <summary>Adds a log entry to the UI log (handle-safe).</summary>
        Public Sub AddLog(message As String, Optional level As LogLevel = LogLevel.Info)
            Try
                If lstLog.IsHandleCreated Then
                    If lstLog.InvokeRequired Then
                        lstLog.BeginInvoke(Sub() AddLog(message, level))
                    Else
                        Dim prefix = If(level = LogLevel.Error, "✗ ", If(level = LogLevel.Warning, "⚠ ", "✓ "))
                        lstLog.Items.Add($"[{DateTime.Now:HH:mm:ss}] {prefix}{message}")
                        lstLog.TopIndex = lstLog.Items.Count - 1
                        If lstLog.Items.Count > 500 Then lstLog.Items.RemoveAt(0)
                    End If
                End If
            Catch ex As InvalidOperationException
                ' Ignore if handle not created or disposed
            End Try
        End Sub

    End Class

    ''' <summary>Dialog for managing ZeroHook exclusion paths.</summary>
    Public Class ExclusionManagerDialog
        Inherits Form

        Private ReadOnly _zeroHook As ZeroHookService
        Private lstExclusions As ListBox
        Private txtPath As TextBox

        ''' <summary>Initializes a new instance with the ZeroHook service.</summary>
        Public Sub New(zeroHook As ZeroHookService)
            _zeroHook = zeroHook
            InitializeComponent()
            LoadExclusions()
        End Sub

        Private Sub InitializeComponent()
            Me.Text = "ZeroHook Ausschlüsse verwalten"
            Me.Size = New Size(600, 450)
            Me.StartPosition = FormStartPosition.CenterParent
            Me.FormBorderStyle = FormBorderStyle.FixedDialog
            Me.MaximizeBox = False
            Me.MinimizeBox = False
            Me.BackColor = Color.FromArgb(24, 24, 30)
            Me.ForeColor = Color.White

            Dim lblTitle As New Label With {
                .Text = "🚫 Ausschluss-Pfade (diese werden nicht gescannt/blockiert)",
                .Font = New Font("Segoe UI", 10, FontStyle.Bold),
                .ForeColor = Color.FromArgb(255, 180, 0),
                .Location = New Point(20, 20),
                .AutoSize = True
            }

            lstExclusions = New ListBox With {
                .Location = New Point(20, 55),
                .Size = New Size(540, 250),
                .BackColor = Color.FromArgb(30, 30, 38),
                .ForeColor = Color.White,
                .BorderStyle = BorderStyle.FixedSingle,
                .Font = New Font("Consolas", 9F)
            }

            txtPath = New TextBox With {
                .Location = New Point(20, 320),
                .Size = New Size(400, 25),
                .BackColor = Color.FromArgb(35, 35, 42),
                .ForeColor = Color.White,
                .BorderStyle = BorderStyle.FixedSingle
            }

            Dim btnAdd = New Button With {
                .Text = "+ Hinzufügen",
                .Location = New Point(430, 319),
                .Size = New Size(130, 27),
                .FlatStyle = FlatStyle.Flat,
                .BackColor = Color.FromArgb(0, 170, 90),
                .ForeColor = Color.White
            }
            AddHandler btnAdd.Click, AddressOf BtnAdd_Click

            Dim btnRemove = New Button With {
                .Text = "🗑 Entfernen",
                .Location = New Point(20, 360),
                .Size = New Size(130, 32),
                .FlatStyle = FlatStyle.Flat,
                .BackColor = Color.FromArgb(180, 70, 70),
                .ForeColor = Color.White
            }
            AddHandler btnRemove.Click, AddressOf BtnRemove_Click

            Dim btnBrowse = New Button With {
                .Text = "📁 Durchsuchen",
                .Location = New Point(160, 360),
                .Size = New Size(130, 32),
                .FlatStyle = FlatStyle.Flat,
                .BackColor = Color.FromArgb(60, 60, 75),
                .ForeColor = Color.White
            }
            AddHandler btnBrowse.Click, AddressOf BtnBrowse_Click

            Me.Controls.AddRange({lblTitle, lstExclusions, txtPath, btnAdd, btnRemove, btnBrowse})
        End Sub

        ''' <summary>Loads exclusions from ZeroHook settings into the list.</summary>
        Private Sub LoadExclusions()
            Dim settings = _zeroHook.GetSettings()
            lstExclusions.Items.Clear()
            For Each path In settings.ExcludedPaths
                lstExclusions.Items.Add(path)
            Next
        End Sub

        ''' <summary>Adds a new exclusion path.</summary>
        Private Async Sub BtnAdd_Click(sender As Object, e As EventArgs)
            Dim path = txtPath.Text.Trim()
            If String.IsNullOrEmpty(path) Then Return
            If Not Directory.Exists(path) AndAlso Not File.Exists(path) Then
                MessageBox.Show("Pfad existiert nicht.", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error)
                Return
            End If
            Dim btn = DirectCast(sender, Button)
            btn.Enabled = False
            Dim added = Await Task.Run(Function() _zeroHook.AddExclusion(path))
            btn.Enabled = True
            If added Then
                lstExclusions.Items.Add(path)
                txtPath.Clear()
            Else
                MessageBox.Show("Ausschluss konnte nicht gespeichert werden. Details im Log.", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End If
        End Sub

        ''' <summary>Removes the selected exclusion path.</summary>
        Private Async Sub BtnRemove_Click(sender As Object, e As EventArgs)
            If lstExclusions.SelectedItem Is Nothing Then Return
            Dim path = lstExclusions.SelectedItem.ToString()
            Dim btn = DirectCast(sender, Button)
            btn.Enabled = False
            Dim removed = Await Task.Run(Function() _zeroHook.RemoveExclusion(path))
            btn.Enabled = True
            If removed Then
                lstExclusions.Items.Remove(path)
            Else
                MessageBox.Show("Ausschluss konnte nicht entfernt werden. Details im Log.", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End If
        End Sub

        ''' <summary>Opens a folder browser dialog to select an exclusion path.</summary>
        Private Sub BtnBrowse_Click(sender As Object, e As EventArgs)
            Using fbd As New FolderBrowserDialog With {.Description = "Ordner für Ausschluss wählen"}
                If fbd.ShowDialog(Me) = DialogResult.OK Then
                    txtPath.Text = fbd.SelectedPath
                End If
            End Using
        End Sub
    End Class

End Namespace