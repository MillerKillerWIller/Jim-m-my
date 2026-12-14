Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.Windows.Forms
Imports Microsoft.Win32
Imports Jim_m_my.Core

Namespace Jim_m_my.UI.Modules

    ''' <summary>
    ''' Module for managing Windows registry tweaks (WinUtil, Sophia, Atlas sources) with apply/revert functionality.
    ''' </summary>
    Public Class ModuleWindowsTweakManager
        Inherits UserControl

        Private ReadOnly _registryMgr As RegistryTweakManager
        Private ReadOnly _changeLog As ChangeLogManager

        Private dgvTweaks As DataGridView
        Private lstLog As ListBox
        Private btnApplySelected As ModernButton
        Private btnRevertSelected As ModernButton
        Private btnApplyAll As ModernButton
        Private btnRevertAll As ModernButton
        Private btnRefresh As ModernButton
        Private cmbCategoryFilter As ComboBox
        Private pgbProgress As ProgressBar
        Private lblStatus As Label

        ''' <summary>
        ''' Initializes a new instance of the <see cref="ModuleWindowsTweakManager"/> class.
        ''' </summary>
        ''' <param name="registryMgr">The registry tweak manager.</param>
        ''' <param name="changeLog">The change log manager for tracking applied tweaks.</param>
        Public Sub New(registryMgr As RegistryTweakManager, changeLog As ChangeLogManager)
            _registryMgr = registryMgr
            _changeLog = changeLog
            InitializeComponent()
            LoadData()
        End Sub

        ''' <summary>
        ''' Initializes the UI components including header, tweaks grid, and footer log area.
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
                .Text = "⚙ Windows Tweak Manager (WinUtil / Sophia / Atlas)",
                .Font = ModernTheme.FontHeadingL,
                .ForeColor = ModernTheme.AccentSecondary
            }

            Dim lblFilter As New Label With {.Text = "Kategorie:", .AutoSize = True, .ForeColor = ModernTheme.TextSecondary}
            cmbCategoryFilter = New ComboBox With {
                .Size = New Size(180, 25),
                .DropDownStyle = ComboBoxStyle.DropDownList,
                .BackColor = ModernTheme.BgTertiary,
                .ForeColor = ModernTheme.TextPrimary,
                .FlatStyle = FlatStyle.Flat
            }
            cmbCategoryFilter.Items.AddRange(New Object() {"Alle", "Network", "Graphics", "Performance", "Telemetry", "UI", "GameMode", "BackgroundApps", "Search", "Bloatware"})
            cmbCategoryFilter.SelectedIndex = 0
            AddHandler cmbCategoryFilter.SelectedIndexChanged, AddressOf CmbCategoryFilter_SelectedIndexChanged

            btnApplySelected = New ModernButton With {
                .Text = "✓ AUSGEWÄHLTE ANWENDEN",
                .ButtonVariant = ModernTheme.ButtonVariant.Primary,
                .Size = New Size(180, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnApplySelected.Click, AddressOf BtnApplySelected_Click

            btnRevertSelected = New ModernButton With {
                .Text = "↩ AUSGEWÄHLTE ZURÜCK",
                .ButtonVariant = ModernTheme.ButtonVariant.Danger,
                .Size = New Size(180, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnRevertSelected.Click, AddressOf BtnRevertSelected_Click

            btnApplyAll = New ModernButton With {
                .Text = "⚡ ALLE ANWENDEN",
                .ButtonVariant = ModernTheme.ButtonVariant.Secondary,
                .Size = New Size(180, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnApplyAll.Click, AddressOf BtnApplyAll_Click

            btnRevertAll = New ModernButton With {
                .Text = "🔄 ALLES ZURÜCKSETZEN",
                .ButtonVariant = ModernTheme.ButtonVariant.Danger,
                .Size = New Size(180, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnRevertAll.Click, AddressOf BtnRevertAll_Click

            btnRefresh = New ModernButton With {
                .Text = "🔄 STATUS PRÜFEN",
                .ButtonVariant = ModernTheme.ButtonVariant.Ghost,
                .Size = New Size(180, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnRefresh.Click, AddressOf BtnRefresh_Click

            Dim pnlHeader = ModernTheme.CreateModuleHeader(lblTitle,
                New Control() {btnApplySelected, btnRevertSelected, btnApplyAll, btnRevertAll, btnRefresh},
                New Control() {lblFilter, cmbCategoryFilter})
            pnlMain.Controls.Add(pnlHeader, 0, 0)

            ' Tweaks Grid
            dgvTweaks = CreateDataGridView()
            dgvTweaks.Dock = DockStyle.Fill
            dgvTweaks.Columns.AddRange({
                New DataGridViewCheckBoxColumn With {.Name = "Select", .HeaderText = "☑", .Width = 40},
                New DataGridViewTextBoxColumn With {.Name = "Category", .HeaderText = "Kategorie", .Width = 120, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Name", .HeaderText = "Tweak Name", .Width = 250, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Description", .HeaderText = "Beschreibung", .AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Path", .HeaderText = "Registry Pfad", .Width = 300, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "ValueName", .HeaderText = "Wertname", .Width = 150, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "TargetValue", .HeaderText = "Zielwert", .Width = 100, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "CurrentValue", .HeaderText = "Aktuell", .Width = 100, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Status", .HeaderText = "Status", .Width = 100, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Source", .HeaderText = "Quelle", .Width = 100, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "RequiresAdmin", .HeaderText = "Admin", .Width = 60, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "RequiresReboot", .HeaderText = "Reboot", .Width = 60, .ReadOnly = True}
            })
            pnlMain.Controls.Add(dgvTweaks, 0, 1)

            ' Footer Log
            Dim pnlFooter As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(0, ModernTheme.Space3, 0, 0)}
            Dim lblLogTitle As New Label With {
                .Text = "📋 Tweak Log",
                .Font = ModernTheme.FontHeadingM,
                .ForeColor = ModernTheme.AccentSecondary,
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
                .ForeColor = ModernTheme.AccentSecondary,
                .BackColor = ModernTheme.BgTertiary,
                .Visible = False,
                .Anchor = AnchorStyles.Bottom Or AnchorStyles.Left
            }
            ModernTheme.StyleProgressBar(pgbProgress, ModernTheme.AccentSecondary)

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
        ''' Creates a styled DataGridView for displaying registry tweaks.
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
                    .SelectionBackColor = ModernTheme.AccentPrimary,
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
        ''' Loads initial tweak data by refreshing the grid.
        ''' </summary>
        Private Async Sub LoadData()
            Await RefreshTweaksGridAsync()
        End Sub

        ''' <summary>
        ''' Refreshes the tweaks grid with current registry state and applies category filter.
        ''' </summary>
        Private Async Function RefreshTweaksGridAsync() As Task
            Dim currentState = Await Task.Run(Function() _registryMgr.GetCurrentState())
            Dim filter = cmbCategoryFilter.SelectedItem?.ToString()

            dgvTweaks.Rows.Clear()
            For Each tweak In _registryMgr.Tweaks
                If filter <> "Alle" AndAlso filter <> tweak.Category Then Continue For

                Dim key = $"{tweak.Path}\{tweak.Name}"
                Dim currentObj = If(currentState.ContainsKey(key), currentState(key), Nothing)
                Dim current = If(currentObj IsNot Nothing, currentObj.ToString(), "Nicht gesetzt")
                Dim targetValueStr = If(tweak.Value IsNot Nothing, tweak.Value.ToString(), "")
                Dim isApplied = current.Equals(targetValueStr, StringComparison.OrdinalIgnoreCase)
                Dim status = If(isApplied, "✓ Angewendet", "○ Inaktiv")
                Dim statusColor = If(isApplied, ModernTheme.Success, ModernTheme.Warning)

                Dim rowIdx = dgvTweaks.Rows.Add(False, tweak.Category, tweak.Name, tweak.Description,
                                                tweak.Path, tweak.Name, targetValueStr,
                                                current, status, tweak.Source,
                                                If(tweak.RequiresAdmin, "✓", ""), If(tweak.RequiresReboot, "✓", ""))
                dgvTweaks.Rows(rowIdx).Cells("Status").Style.ForeColor = statusColor
            Next
        End Function

        ''' <summary>
        ''' Handles category filter change by refreshing the tweaks grid.
        ''' </summary>
        Private Async Sub CmbCategoryFilter_SelectedIndexChanged(sender As Object, e As EventArgs)
            Await RefreshTweaksGridAsync()
        End Sub

        ''' <summary>
        ''' Handles "Apply Selected" button click to apply selected registry tweaks.
        ''' </summary>
        Private Async Sub BtnApplySelected_Click(sender As Object, e As EventArgs)
            Dim selected = GetSelectedTweaks()
            If selected.Count = 0 Then Return

            btnApplySelected.Enabled = False
            pgbProgress.Visible = True
            pgbProgress.Maximum = selected.Count
            pgbProgress.Value = 0
            SetStatus("Wende Tweaks an...", True)

            For i = 0 To selected.Count - 1
                pgbProgress.Value = i + 1
                lblStatus.Text = $"Wende an: {selected(i).Name} ({i + 1}/{selected.Count})"
                Try
                    Await ApplySingleTweak(selected(i))
                Catch ex As Exception
                    AddLog($"[Tweak] ✗ {selected(i).Name}: {ex.Message}", LogLevel.Error)
                End Try
            Next

            pgbProgress.Visible = False
            btnApplySelected.Enabled = True
            Await RefreshTweaksGridAsync()
            SetStatus($"{selected.Count} Tweaks angewendet", False)
        End Sub

        ''' <summary>
        ''' Handles "Revert Selected" button click to revert selected registry tweaks to original values.
        ''' </summary>
        Private Async Sub BtnRevertSelected_Click(sender As Object, e As EventArgs)
            Dim selected = GetSelectedTweaks()
            If selected.Count = 0 Then Return

            btnRevertSelected.Enabled = False
            pgbProgress.Visible = True
            pgbProgress.Maximum = selected.Count
            pgbProgress.Value = 0
            SetStatus("Setze Tweaks zurück...", True)

            For i = 0 To selected.Count - 1
                pgbProgress.Value = i + 1
                lblStatus.Text = $"Setze zurück: {selected(i).Name} ({i + 1}/{selected.Count})"
                Try
                    Await RevertSingleTweak(selected(i))
                Catch ex As Exception
                    AddLog($"[Tweak] ✗ {selected(i).Name}: {ex.Message}", LogLevel.Error)
                End Try
            Next

            pgbProgress.Visible = False
            btnRevertSelected.Enabled = True
            Await RefreshTweaksGridAsync()
            SetStatus($"{selected.Count} Tweaks zurückgesetzt", False)
        End Sub

        ''' <summary>
        ''' Handles "Apply All" button click to apply all registry tweaks via the manager.
        ''' </summary>
        Private Async Sub BtnApplyAll_Click(sender As Object, e As EventArgs)
            Dim allTweaks = _registryMgr.Tweaks.ToList()
            btnApplyAll.Enabled = False
            pgbProgress.Visible = True
            pgbProgress.Maximum = allTweaks.Count
            pgbProgress.Value = 0
            SetStatus("Wende alle Tweaks an...", True)

            Dim result = Await _registryMgr.ApplyAsync()
            pgbProgress.Value = allTweaks.Count

            If result.Success Then
                AddLog($"[Tweaks] ✓ {result.Applied.Count} angewendet")
                _changeLog.LogChange(New ChangeLogEntry With {.ModuleName = "Registry", .Action = ChangeAction.RegistryChanged, .Target = String.Join(", ", result.Applied), .CanUndo = True})
            Else
                For Each errorPair In result.Errors
                    AddLog($"[Tweak] ✗ {errorPair.Key}: {errorPair.Value}", LogLevel.Warning)
                Next
            End If

            pgbProgress.Visible = False
            btnApplyAll.Enabled = True
            Await RefreshTweaksGridAsync()
            SetStatus("Alle Tweaks angewendet", False)
        End Sub

        ''' <summary>
        ''' Handles "Revert All" button click to revert all registry tweaks to original values.
        ''' </summary>
        Private Async Sub BtnRevertAll_Click(sender As Object, e As EventArgs)
            If MessageBox.Show("Alle Registry Tweaks zurücksetzen? Dies stellt die Original-Werte wieder her.", "Bestätigen", MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Return

            btnRevertAll.Enabled = False
            pgbProgress.Visible = True
            SetStatus("Setze alle Tweaks zurück...", True)

            Dim result = Await _registryMgr.RevertAsync()

            If result.Success Then
                AddLog($"[Tweaks] ✓ {result.Reverted.Count} zurückgesetzt")
            Else
                For Each errorPair In result.Errors
                    AddLog($"[Tweak] ✗ {errorPair.Key}: {errorPair.Value}", LogLevel.Warning)
                Next
            End If

            pgbProgress.Visible = False
            btnRevertAll.Enabled = True
            Await RefreshTweaksGridAsync()
            SetStatus("Alle Tweaks zurückgesetzt", False)
        End Sub

        ''' <summary>
        ''' Handles "Refresh" button click to reload tweak status from registry.
        ''' </summary>
        Private Async Sub BtnRefresh_Click(sender As Object, e As EventArgs)
            Await RefreshTweaksGridAsync()
            AddLog("[Tweaks] Status aktualisiert")
        End Sub

        ''' <summary>
        ''' Gets the list of selected tweaks from the DataGridView.
        ''' </summary>
        ''' <returns>List of selected RegistryTweak objects.</returns>
        Private Function GetSelectedTweaks() As List(Of RegistryTweak)
            Dim result As New List(Of RegistryTweak)
            For Each row As DataGridViewRow In dgvTweaks.SelectedRows
                Dim name = row.Cells("Name").Value.ToString()
                Dim tweak = _registryMgr.Tweaks.FirstOrDefault(Function(t) t.Name = name)
                If tweak IsNot Nothing Then result.Add(tweak)
            Next
            Return result
        End Function

        ''' <summary>
        ''' Applies a single registry tweak by writing the target value to the registry.
        ''' </summary>
        Private Async Function ApplySingleTweak(tweak As RegistryTweak) As Task
            Try
                Await Task.Run(Sub()
                                   Dim root = If(tweak.Path.StartsWith("HKLM"), RegistryHive.LocalMachine, RegistryHive.CurrentUser)
                                   Dim subPath = tweak.Path.Substring(tweak.Path.IndexOf("\") + 1)
                                   Using baseKey = RegistryKey.OpenBaseKey(root, RegistryView.Registry64)
                                       Using subKey = baseKey.CreateSubKey(subPath, RegistryKeyPermissionCheck.ReadWriteSubTree)
                                           subKey.SetValue(tweak.Name, tweak.Value, tweak.Type)
                                       End Using
                                   End Using
                               End Sub)
                AddLog($"[Tweak] ✓ {tweak.Name} = {tweak.Value}")
            Catch ex As Exception
                AddLog($"[Tweak] ✗ {tweak.Name}: {ex.Message}", LogLevel.Error)
                Throw
            End Try
        End Function

        ''' <summary>
        ''' Reverts a single registry tweak by restoring its original value in the registry.
        ''' </summary>
        Private Async Function RevertSingleTweak(tweak As RegistryTweak) As Task
            Try
                Await Task.Run(Sub()
                                   Dim root = If(tweak.Path.StartsWith("HKLM"), RegistryHive.LocalMachine, RegistryHive.CurrentUser)
                                   Dim subPath = tweak.Path.Substring(tweak.Path.IndexOf("\") + 1)
                                   Using baseKey = RegistryKey.OpenBaseKey(root, RegistryView.Registry64)
                                       Using subKey = baseKey.OpenSubKey(subPath, RegistryKeyPermissionCheck.ReadWriteSubTree)
                                           If subKey IsNot Nothing Then
                                               subKey.SetValue(tweak.Name, tweak.OriginalValue, tweak.Type)
                                           End If
                                       End Using
                                   End Using
                               End Sub)
                AddLog($"[Tweak] ↩ {tweak.Name} = {tweak.OriginalValue}")
            Catch ex As Exception
                AddLog($"[Tweak] ✗ {tweak.Name}: {ex.Message}", LogLevel.Error)
                Throw
            End Try
        End Function

        ''' <summary>
        ''' Updates the status label and progress bar visibility on the UI thread (handle-safe).
        ''' </summary>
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
            End Try
        End Sub

        ''' <summary>
        ''' Adds a log message to the list box on the UI thread (handle-safe).
        ''' </summary>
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
            End Try
        End Sub

    End Class

End Namespace