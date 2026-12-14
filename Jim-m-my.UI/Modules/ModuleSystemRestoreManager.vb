Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.Management
Imports System.Windows.Forms
Imports Jim_m_my.Core

Namespace Jim_m_my.UI.Modules

    ''' <summary>
    ''' Module for viewing and managing the change log, undoing changes, exporting logs, and creating system restore points.
    ''' </summary>
    Public Class ModuleSystemRestoreManager
        Inherits UserControl

        Private ReadOnly _changeLog As ChangeLogManager
        Private ReadOnly _zeroHook As ZeroHookService
        Private ReadOnly _serviceMgr As ServiceManager
        Private ReadOnly _registryMgr As RegistryTweakManager
        Private ReadOnly _powerPlanMgr As PowerPlanManager
        Private ReadOnly _timerMgr As TimerResolutionManager
        Private ReadOnly _rgbMgr As RGBManager

        Private dgvChanges As DataGridView
        Private lstLog As ListBox
        Private btnUndoLast As ModernButton
        Private btnUndoSelected As ModernButton
        Private btnClearLog As ModernButton
        Private btnExportLog As ModernButton
        Private btnCreateRestorePoint As ModernButton
        Private cmbModuleFilter As ComboBox
        Private pgbProgress As ProgressBar
        Private lblStatus As Label
        Private lblStats As Label

        ''' <summary>
        ''' Initializes a new instance of the <see cref="ModuleSystemRestoreManager"/> class.
        ''' </summary>
        ''' <param name="changeLog">The change log manager.</param>
        ''' <param name="zeroHook">ZeroHook service for undo operations.</param>
        ''' <param name="serviceMgr">Service manager for undo operations.</param>
        ''' <param name="registryMgr">Registry manager for undo operations.</param>
        ''' <param name="powerPlanMgr">Power plan manager for undo operations.</param>
        ''' <param name="timerMgr">Timer resolution manager for undo operations.</param>
        ''' <param name="rgbMgr">RGB manager for undo operations.</param>
        Public Sub New(changeLog As ChangeLogManager, zeroHook As ZeroHookService, serviceMgr As ServiceManager,
                       registryMgr As RegistryTweakManager, powerPlanMgr As PowerPlanManager,
                       timerMgr As TimerResolutionManager, rgbMgr As RGBManager)
            _changeLog = changeLog
            _zeroHook = zeroHook
            _serviceMgr = serviceMgr
            _registryMgr = registryMgr
            _powerPlanMgr = powerPlanMgr
            _timerMgr = timerMgr
            _rgbMgr = rgbMgr
            InitializeComponent()
            LoadChanges()
        End Sub

        ''' <summary>
        ''' Initializes the UI components including header, changes grid, and footer log area.
        ''' </summary>
        Private Sub InitializeComponent()
            Me.Dock = DockStyle.Fill
            Me.BackColor = ModernTheme.BgPrimary
            Me.Padding = New Padding(ModernTheme.Space5)

            Dim pnlMain As New TableLayoutPanel With {
                .Dock = DockStyle.Fill,
                .ColumnCount = 1,
                .RowCount = 3,
                .BackColor = Color.Transparent
            }
            pnlMain.RowStyles.Add(New RowStyle(SizeType.AutoSize))
            pnlMain.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
            pnlMain.RowStyles.Add(New RowStyle(SizeType.Absolute, 160))

            ' Header
            Dim lblTitle As New Label With {
                .Text = "⏪ System Restore & Change Manager",
                .Font = ModernTheme.FontHeadingL,
                .ForeColor = ModernTheme.AccentWarning
            }

            Dim lblFilter As New Label With {.Text = "Modul:", .AutoSize = True, .ForeColor = ModernTheme.TextSecondary}
            cmbModuleFilter = New ComboBox With {
                .Size = New Size(150, 25),
                .DropDownStyle = ComboBoxStyle.DropDownList,
                .BackColor = ModernTheme.BgTertiary,
                .ForeColor = ModernTheme.TextPrimary,
                .FlatStyle = FlatStyle.Flat
            }
            cmbModuleFilter.Items.AddRange(New Object() {"Alle", "ZeroHook", "Services", "Registry", "PowerPlan", "Timer", "RGB", "Processes", "Exclusions"})
            cmbModuleFilter.SelectedIndex = 0
            AddHandler cmbModuleFilter.SelectedIndexChanged, AddressOf CmbModuleFilter_SelectedIndexChanged

            Dim pnlFilterRow As New FlowLayoutPanel With {
                .AutoSize = True,
                .AutoSizeMode = AutoSizeMode.GrowAndShrink,
                .FlowDirection = FlowDirection.LeftToRight,
                .WrapContents = False,
                .Margin = New Padding(0),
                .BackColor = Color.Transparent
            }
            pnlFilterRow.Controls.AddRange({lblFilter, cmbModuleFilter})

            Dim pnlFilterStack As New FlowLayoutPanel With {
                .AutoSize = True,
                .AutoSizeMode = AutoSizeMode.GrowAndShrink,
                .FlowDirection = FlowDirection.TopDown,
                .WrapContents = False,
                .Margin = New Padding(0),
                .BackColor = Color.Transparent
            }
            pnlFilterStack.Controls.Add(pnlFilterRow)

            btnUndoLast = New ModernButton With {
                .Text = "↩ LETZTE RÜCKGÄNGIG",
                .ButtonVariant = ModernTheme.ButtonVariant.Secondary,
                .Size = New Size(180, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnUndoLast.Click, AddressOf BtnUndoLast_Click

            btnUndoSelected = New ModernButton With {
                .Text = "↩ AUSGEWÄHLTE RÜCKGÄNGIG",
                .ButtonVariant = ModernTheme.ButtonVariant.Danger,
                .Size = New Size(200, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnUndoSelected.Click, AddressOf BtnUndoSelected_Click

            btnClearLog = New ModernButton With {
                .Text = "🗑 LOG LEEREN",
                .ButtonVariant = ModernTheme.ButtonVariant.Ghost,
                .Size = New Size(160, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnClearLog.Click, AddressOf BtnClearLog_Click

            btnExportLog = New ModernButton With {
                .Text = "📤 EXPORTIEREN",
                .ButtonVariant = ModernTheme.ButtonVariant.Secondary,
                .Size = New Size(160, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnExportLog.Click, AddressOf BtnExportLog_Click

            btnCreateRestorePoint = New ModernButton With {
                .Text = "💾 RESTORE POINT",
                .ButtonVariant = ModernTheme.ButtonVariant.Primary,
                .Size = New Size(180, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnCreateRestorePoint.Click, AddressOf BtnCreateRestorePoint_Click

            lblStats = New Label With {
                .Text = "Gesamt: 0 | Rückgängig: 0 | Fehlgeschlagen: 0",
                .Font = ModernTheme.FontCaption,
                .ForeColor = ModernTheme.TextSecondary,
                .AutoSize = True,
                .Margin = New Padding(0, 2, 0, 0)
            }
            pnlFilterStack.Controls.Add(lblStats)

            Dim pnlHeader = ModernTheme.CreateModuleHeader(lblTitle,
                New Control() {btnUndoLast, btnUndoSelected, btnClearLog, btnExportLog, btnCreateRestorePoint},
                New Control() {pnlFilterStack})
            pnlMain.Controls.Add(pnlHeader, 0, 0)

            ' Changes Grid
            dgvChanges = CreateDataGridView()
            dgvChanges.Dock = DockStyle.Fill
            dgvChanges.Columns.AddRange({
                New DataGridViewCheckBoxColumn With {.Name = "Select", .HeaderText = "☑", .Width = 40},
                New DataGridViewTextBoxColumn With {.Name = "Timestamp", .HeaderText = "Zeitstempel", .Width = 150, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Module", .HeaderText = "Modul", .Width = 100, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Action", .HeaderText = "Aktion", .Width = 130, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Target", .HeaderText = "Ziel", .Width = 300, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "PreviousState", .HeaderText = "Vorher", .Width = 200, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "NewState", .HeaderText = "Nachher", .Width = 200, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "CanUndo", .HeaderText = "Rückgängig", .Width = 80, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "UndoStatus", .HeaderText = "Undo Status", .Width = 120, .ReadOnly = True}
            })
            pnlMain.Controls.Add(dgvChanges, 0, 1)

            ' Footer Log
            Dim pnlFooter As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(0, ModernTheme.Space3, 0, 0)}
            Dim lblLogTitle As New Label With {
                .Text = "📋 Restore Log",
                .Font = ModernTheme.FontHeadingM,
                .ForeColor = ModernTheme.AccentWarning,
                .Location = New Point(0, 0),
                .AutoSize = True
            }

            lstLog = New ListBox With {
                .Location = New Point(0, 30),
                .Size = New Size(pnlFooter.Width - 20, pnlFooter.Height - 70),
                .BackColor = ModernTheme.BgPrimary,
                .ForeColor = ModernTheme.AccentPrimary,
                .BorderStyle = BorderStyle.FixedSingle,
                .Font = ModernTheme.FontMonoSm,
                .ItemHeight = 20,
                .Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
            }

            pgbProgress = New ProgressBar With {
                .Location = New Point(0, pnlFooter.Height - 30),
                .Size = New Size(300, 6),
                .Style = ProgressBarStyle.Continuous,
                .ForeColor = ModernTheme.AccentWarning,
                .BackColor = ModernTheme.BgTertiary,
                .Visible = False,
                .Anchor = AnchorStyles.Bottom Or AnchorStyles.Left
            }
            ModernTheme.StyleProgressBar(pgbProgress, ModernTheme.AccentWarning)

            lblStatus = New Label With {
                .Text = "Bereit",
                .Font = ModernTheme.FontCaption,
                .ForeColor = ModernTheme.TextSecondary,
                .Location = New Point(310, pnlFooter.Height - 30),
                .AutoSize = True,
                .Anchor = AnchorStyles.Bottom Or AnchorStyles.Left
            }

            pnlFooter.Controls.AddRange({lblLogTitle, lstLog, pgbProgress, lblStatus})
            pnlMain.Controls.Add(pnlFooter, 0, 2)

            Me.Controls.Add(pnlMain)
        End Sub

        ''' <summary>
        ''' Creates a styled DataGridView for displaying changes.
        ''' </summary>
        ''' <returns>A configured DataGridView instance.</returns>
        Private Function CreateDataGridView() As DataGridView
            Dim dgv = New DataGridView With {
                .BackgroundColor = ModernTheme.BgSecondary,
                .BorderStyle = BorderStyle.None,
                .GridColor = ModernTheme.BorderSubtle,
                .EnableHeadersVisualStyles = False,
                .ColumnHeadersDefaultCellStyle = New DataGridViewCellStyle With {
                    .BackColor = ModernTheme.BgSecondary,
                    .ForeColor = ModernTheme.TextPrimary,
                    .Font = ModernTheme.FontHeadingS,
                    .Padding = New Padding(ModernTheme.Space3, ModernTheme.Space2, ModernTheme.Space3, ModernTheme.Space2),
                    .SelectionBackColor = ModernTheme.BgSecondary,
                    .SelectionForeColor = ModernTheme.TextPrimary
                },
                .DefaultCellStyle = New DataGridViewCellStyle With {
                    .BackColor = ModernTheme.BgPrimary,
                    .ForeColor = ModernTheme.TextPrimary,
                    .Font = ModernTheme.FontBodyS,
                    .Padding = New Padding(ModernTheme.Space2, ModernTheme.Space2, ModernTheme.Space2, ModernTheme.Space2),
                    .SelectionBackColor = ModernTheme.AccentWarning,
                    .SelectionForeColor = ModernTheme.TextOnAccent
                },
                .RowHeadersVisible = False,
                .AllowUserToAddRows = False,
                .AllowUserToDeleteRows = False,
                .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                .MultiSelect = True,
                .AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells
            }
            dgv.AlternatingRowsDefaultCellStyle = New DataGridViewCellStyle With {.BackColor = ModernTheme.BgSecondary}
            ModernTheme.StyleDataGridView(dgv)
            Return dgv
        End Function

        ''' <summary>
        ''' Loads and displays changes from the change log, applying the current module filter.
        ''' </summary>
        Private Sub LoadChanges()
            dgvChanges.Rows.Clear()
            Dim changes = _changeLog.Changes
            Dim filter = cmbModuleFilter.SelectedItem?.ToString()

            Dim total = 0, canUndo = 0, failed = 0
            For Each change In changes
                If filter <> "Alle" AndAlso filter <> change.ModuleName Then Continue For
                total += 1
                If change.CanUndo Then canUndo += 1
                If change.UndoStatus = "Failed" Then failed += 1

                Dim rowIdx = dgvChanges.Rows.Add(False, change.Timestamp.ToString("dd.MM.yyyy HH:mm:ss"),
                                                 change.ModuleName, change.Action.ToString(),
                                                 change.Target, change.PreviousState, change.NewState,
                                                 If(change.CanUndo, "✓", "✗"), change.UndoStatus)
                dgvChanges.Rows(rowIdx).Tag = change.Id
                If change.UndoStatus = "Failed" Then
                    dgvChanges.Rows(rowIdx).DefaultCellStyle.ForeColor = ModernTheme.ErrorColor
                ElseIf change.UndoStatus = "Undone" Then
                    dgvChanges.Rows(rowIdx).DefaultCellStyle.ForeColor = ModernTheme.TextMuted
                End If
            Next

            lblStats.Text = $"Gesamt: {total} | Rückgängig: {canUndo} | Fehlgeschlagen: {failed}"
        End Sub

        ''' <summary>
        ''' Handles module filter change by reloading the changes grid.
        ''' </summary>
        Private Sub CmbModuleFilter_SelectedIndexChanged(sender As Object, e As EventArgs)
            LoadChanges()
        End Sub

        ''' <summary>
        ''' Handles "Undo Last" button click to undo the most recent change for the selected module filter.
        ''' </summary>
        Private Sub BtnUndoLast_Click(sender As Object, e As EventArgs)
            Dim filter = cmbModuleFilter.SelectedItem?.ToString()
            Dim moduleFilter = If(filter = "Alle", Nothing, filter)

            If _changeLog.UndoLast(moduleFilter) Then
                AddLog("[Restore] ✓ Letzte Änderung rückgängig gemacht")
                LoadChanges()
            Else
                AddLog("[Restore] ✗ Nichts zum Rückgängigmachen gefunden", LogLevel.Warning)
            End If
        End Sub

        ''' <summary>
        ''' Handles "Undo Selected" button click to undo multiple selected changes.
        ''' </summary>
        Private Sub BtnUndoSelected_Click(sender As Object, e As EventArgs)
            If dgvChanges.SelectedRows.Count = 0 Then Return
            If MessageBox.Show($" {dgvChanges.SelectedRows.Count} ausgewählte Änderung(en) rückgängig machen?",
                               "Bestätigen", MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Return

            btnUndoSelected.Enabled = False
            Dim undone = 0, failed = 0
            Try
                For Each row As DataGridViewRow In dgvChanges.SelectedRows
                    Dim changeId = TryCast(row.Tag, String)
                    If String.IsNullOrEmpty(changeId) Then Continue For
                    If _changeLog.UndoById(changeId) Then
                        undone += 1
                    Else
                        failed += 1
                    End If
                Next
            Finally
                btnUndoSelected.Enabled = True
            End Try

            AddLog($"[Restore] {undone} Änderung(en) rückgängig gemacht, {failed} fehlgeschlagen",
                   If(failed > 0, LogLevel.Warning, LogLevel.Info))
            LoadChanges()
        End Sub

        ''' <summary>
        ''' Handles "Clear Log" button click to delete the entire change log.
        ''' </summary>
        Private Sub BtnClearLog_Click(sender As Object, e As EventArgs)
            If MessageBox.Show("Gesamtes Change-Log wirklich löschen?", "Bestätigen", MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Return

            _changeLog.ClearLog()
            LoadChanges()
            AddLog("[Restore] Log geleert")
        End Sub

        ''' <summary>
        ''' Handles "Export Log" button click to save the change log as JSON or CSV.
        ''' </summary>
        Private Sub BtnExportLog_Click(sender As Object, e As EventArgs)
            Using sfd As New SaveFileDialog With {
                .Filter = "JSON Datei (*.json)|*.json|CSV Datei (*.csv)|*.csv",
                .FileName = $"Jim-m-my_ChangeLog_{DateTime.Now:yyyyMMdd_HHmmss}.json"
            }
                If sfd.ShowDialog(Me) = DialogResult.OK Then
                    Try
                        Dim changes = _changeLog.Changes
                        Dim json = Newtonsoft.Json.JsonConvert.SerializeObject(changes, Newtonsoft.Json.Formatting.Indented)
                        IO.File.WriteAllText(sfd.FileName, json, System.Text.Encoding.UTF8)
                        AddLog($"[Restore] ✓ Log exportiert: {sfd.FileName}")
                    Catch ex As Exception
                        AddLog($"[Restore] ✗ Export fehlgeschlagen: {ex.Message}", LogLevel.Error)
                    End Try
                End If
            End Using
        End Sub

        ''' <summary>
        ''' Handles "Create Restore Point" button click to create a Windows system restore point via WMI.
        ''' </summary>
        Private Sub BtnCreateRestorePoint_Click(sender As Object, e As EventArgs)
            btnCreateRestorePoint.Enabled = False
            pgbProgress.Visible = True
            pgbProgress.Style = ProgressBarStyle.Marquee
            SetStatus("Erstelle Systemwiederherstellungspunkt...", True)

            Try
                ' Use WMI to create restore point
                Dim scope = New ManagementScope("\\.\root\default")
                Dim path = New ManagementPath("SystemRestore")
                Dim classInstance = New ManagementClass(scope, path, Nothing)
                Dim inParams = classInstance.GetMethodParameters("CreateRestorePoint")
                inParams("Description") = "Jim-m-my Pre-Optimization Restore Point"
                inParams("RestorePointType") = 0 ' APPLICATION_INSTALL
                inParams("EventType") = 100 ' BEGIN_SYSTEM_CHANGE

                Dim outParams = classInstance.InvokeMethod("CreateRestorePoint", inParams, Nothing)
                Dim sequenceNumber = outParams("SequenceNumber")

                AddLog($"[Restore] ✓ Wiederherstellungspunkt erstellt (Seq: {sequenceNumber})")
                _changeLog.LogChange(New ChangeLogEntry With {
                    .ModuleName = "SystemRestore", .Action = ChangeAction.RegistryChanged,
                    .Target = $"Restore Point Seq:{sequenceNumber}", .CanUndo = False
                })
            Catch ex As Exception
                AddLog($"[Restore] ✗ Restore Point fehlgeschlagen: {ex.Message} (Admin/WMIC erforderlich)", LogLevel.Error)
            Finally
                pgbProgress.Visible = False
                pgbProgress.Style = ProgressBarStyle.Continuous
                btnCreateRestorePoint.Enabled = True
                SetStatus("Fertig", False)
            End Try
        End Sub

        ''' <summary>
        ''' Updates the status label and progress bar visibility on the UI thread.
        ''' </summary>
        Private Sub SetStatus(text As String, loading As Boolean)
            Me.Invoke(Sub()
                          lblStatus.Text = text
                          pgbProgress.Visible = loading
                          If loading Then pgbProgress.Style = ProgressBarStyle.Marquee
                      End Sub)
        End Sub

        ''' <summary>
        ''' Adds a log message to the list box on the UI thread.
        ''' </summary>
        Public Sub AddLog(message As String, Optional level As LogLevel = LogLevel.Info)
            If lstLog.InvokeRequired Then
                lstLog.Invoke(Sub() AddLog(message, level))
            Else
                Dim prefix = If(level = LogLevel.Error, "✗ ", If(level = LogLevel.Warning, "⚠ ", "✓ "))
                lstLog.Items.Add($"[{DateTime.Now:HH:mm:ss}] {prefix}{message}")
                lstLog.TopIndex = lstLog.Items.Count - 1
                If lstLog.Items.Count > 500 Then lstLog.Items.RemoveAt(0)
            End If
        End Sub

    End Class

End Namespace