Imports System
Imports System.Drawing
Imports System.Windows.Forms
Imports Jim_m_my.Core

Namespace Jim_m_my.UI.Modules

    ''' <summary>Main gaming optimization module - applies ZeroHook, services, registry tweaks, power plan, timer, RGB.</summary>
    Public Class ModuleGamingOptimizer
        Inherits UserControl

        Private ReadOnly _zeroHook As ZeroHookService
        Private ReadOnly _serviceMgr As ServiceManager
        Private ReadOnly _registryMgr As RegistryTweakManager
        Private ReadOnly _powerPlanMgr As PowerPlanManager
        Private ReadOnly _timerMgr As TimerResolutionManager
        Private ReadOnly _rgbMgr As RGBManager
        Private ReadOnly _changeLog As ChangeLogManager

        ''' <summary>Enable ZeroHook ACL blocking.</summary>
        Public Property ZeroHookEnabled As Boolean = True
        ''' <summary>Enable service optimization.</summary>
        Public Property ServicesEnabled As Boolean = True
        ''' <summary>Enable registry tweaks.</summary>
        Public Property TweaksEnabled As Boolean = True
        ''' <summary>Enable power plan optimization.</summary>
        Public Property PowerPlanEnabled As Boolean = True
        ''' <summary>Enable 1ms timer resolution.</summary>
        Public Property TimerEnabled As Boolean = True
        ''' <summary>Enable RGB software stop.</summary>
        Public Property RGBEnabled As Boolean = True
        ''' <summary>Enable guard mode.</summary>
        Public Property GuardModeEnabled As Boolean = True

        Private pnlOptions As Panel
        Private ReadOnly _optionRows As New List(Of Panel)
        Private ReadOnly _optionDescLabels As New List(Of Label)
        Private lstLog As ListBox
        Private btnApply As Button
        Private btnRevert As Button
        Private pgbProgress As ProgressBar
        Private lblProgress As Label

        ''' <summary>Initializes a new instance with all required services.</summary>
        Public Sub New(zeroHook As ZeroHookService, serviceMgr As ServiceManager, registryMgr As RegistryTweakManager,
                       powerPlanMgr As PowerPlanManager, timerMgr As TimerResolutionManager, rgbMgr As RGBManager,
                       changeLog As ChangeLogManager)
            _zeroHook = zeroHook
            _serviceMgr = serviceMgr
            _registryMgr = registryMgr
            _powerPlanMgr = powerPlanMgr
            _timerMgr = timerMgr
            _rgbMgr = rgbMgr
            _changeLog = changeLog

            InitializeComponent()
            LoadSettings()
        End Sub

        Private Sub InitializeComponent()
            Me.Dock = DockStyle.Fill
            Me.BackColor = Color.FromArgb(18, 18, 22)
            Me.Padding = New Padding(20)

            Dim pnlMain As New TableLayoutPanel With {
                .Dock = DockStyle.Fill,
                .ColumnCount = 2,
                .RowCount = 1,
                .BackColor = Color.Transparent
            }
            pnlMain.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 65))
            pnlMain.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 35))

            ' Left: Options
            pnlOptions = New Panel With {
                .Dock = DockStyle.Fill,
                .AutoScroll = True,
                .Padding = New Padding(0, 0, 15, 0)
            }
            BuildOptionsPanel()
            AddHandler pnlOptions.ClientSizeChanged, AddressOf OptionsPanel_SizeChanged
            pnlMain.Controls.Add(pnlOptions, 0, 0)

            ' Right: Log + Actions
            Dim pnlRight As New Panel With {
                .Dock = DockStyle.Fill,
                .Padding = New Padding(15, 0, 0, 0)
            }

            Dim lblLogTitle As New Label With {
                .Text = "📋 Optimierungs-Log",
                .Font = New Font("Segoe UI", 10, FontStyle.Bold),
                .ForeColor = Color.FromArgb(0, 200, 120),
                .Location = New Point(0, 0),
                .AutoSize = True
            }

            lstLog = New ListBox With {
                .Location = New Point(0, 35),
                .Size = New Size(380, 400),
                .BackColor = Color.FromArgb(12, 12, 16),
                .ForeColor = Color.FromArgb(0, 255, 140),
                .BorderStyle = BorderStyle.FixedSingle,
                .Font = New Font("Consolas", 8.5F),
                .ItemHeight = 16,
                .Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
            }

            ' Progress
            pgbProgress = New ProgressBar With {
                .Location = New Point(0, 450),
                .Size = New Size(380, 8),
                .Style = ProgressBarStyle.Continuous,
                .ForeColor = Color.FromArgb(0, 170, 90),
                .BackColor = Color.FromArgb(30, 30, 38),
                .Visible = False,
                .Anchor = AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
            }

            lblProgress = New Label With {
                .Text = "Bereit",
                .Font = New Font("Segoe UI", 8),
                .ForeColor = Color.Silver,
                .Location = New Point(0, 462),
                .AutoSize = True,
                .Anchor = AnchorStyles.Bottom Or AnchorStyles.Left
            }

            ' Action Buttons
            Dim pnlActions As New Panel With {
                .Location = New Point(0, 485),
                .Size = New Size(380, 50),
                .Anchor = AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
            }

            btnApply = New Button With {
                .Text = "⚡ OPTIMIERUNG ANWENDEN",
                .Size = New Size(185, 44),
                .Location = New Point(0, 0),
                .FlatStyle = FlatStyle.Flat,
                .BackColor = Color.FromArgb(0, 170, 90),
                .ForeColor = Color.White,
                .Font = New Font("Segoe UI", 10, FontStyle.Bold),
                .Cursor = Cursors.Hand
            }
            btnApply.FlatAppearance.BorderSize = 0
            AddHandler btnApply.Click, AddressOf BtnApply_Click

            btnRevert = New Button With {
                .Text = "↩ ZURÜCKSETZEN",
                .Size = New Size(185, 44),
                .Location = New Point(195, 0),
                .FlatStyle = FlatStyle.Flat,
                .BackColor = Color.FromArgb(70, 70, 85),
                .ForeColor = Color.White,
                .Font = New Font("Segoe UI", 10),
                .Cursor = Cursors.Hand,
                .Enabled = False
            }
            btnRevert.FlatAppearance.BorderSize = 0
            AddHandler btnRevert.Click, AddressOf BtnRevert_Click

            pnlActions.Controls.AddRange({btnApply, btnRevert})
            pnlRight.Controls.AddRange({lblLogTitle, lstLog, pgbProgress, lblProgress, pnlActions})
            pnlMain.Controls.Add(pnlRight, 1, 0)

            Me.Controls.Add(pnlMain)
        End Sub

        Private Sub BuildOptionsPanel()
            Dim y As Integer = 0
            Dim categories = New List(Of Tuple(Of String, List(Of Tuple(Of String, String, String, Boolean)))) From {
                Tuple.Create("🛡 ZeroHook (Kernkomponente)", New List(Of Tuple(Of String, String, String, Boolean)) From {
                    Tuple.Create("ZeroHookEnabled", "ACL-basierte DLL-Blockierung", "Blockiert 59+ Overlay-DLLs via DENY ACE (INTERACTIVE SID). ZeroHook Kernfeature.", True),
                    Tuple.Create("AutoBlockOnLogon", "Auto-Block bei Anmeldung", "Registriert Task Scheduler für automatisches Blockieren beim Login.", False)
                }),
                Tuple.Create("⚙ Windows Dienste", New List(Of Tuple(Of String, String, String, Boolean)) From {
                    Tuple.Create("ServicesEnabled", "Dienste optimieren", "Stoppt SysMain, WSearch, DiagTrack, Telemetry, Xbox Services etc. und setzt Startup auf Disabled/Manual.", True),
                    Tuple.Create("OnlyNonCritical", "Nur nicht-kritische Dienste", "Überspringt Dienste mit RiskLevel >= Medium.", False)
                }),
                Tuple.Create("📝 Registry Tweaks (WinUtil/Sophia/Atlas)", New List(Of Tuple(Of String, String, String, Boolean)) From {
                    Tuple.Create("TweaksEnabled", "Gaming Tweaks anwenden", "NetworkThrottlingIndex, SystemResponsiveness, HAGS, GameMode, Telemetry, Prefetch, Visual Effects, Background Apps, IPv6.", True),
                    Tuple.Create("TweaksCategory_Network", "Netzwerk Tweaks", "NetworkThrottlingIndex, Delivery Optimization, IPv6.", True),
                    Tuple.Create("TweaksCategory_Graphics", "Grafik Tweaks", "HAGS, GameMode.", True),
                    Tuple.Create("TweaksCategory_Performance", "Performance Tweaks", "Prefetch, Superfetch, SystemResponsiveness, Priority.", True),
                    Tuple.Create("TweaksCategory_Telemetry", "Telemetry deaktivieren", "AllowTelemetry, WER, DiagTrack Tasks.", True),
                    Tuple.Create("TweaksCategory_UI", "UI Tweaks", "Visual Effects (Best Performance), Widgets, Consumer Features, Background Apps.", True)
                }),
                Tuple.Create("⚡ Energie & Timer", New List(Of Tuple(Of String, String, String, Boolean)) From {
                    Tuple.Create("PowerPlanEnabled", "Ultimate Performance Plan", "Setzt Energieplan auf 'Ultimate Performance' (Atlas GUID) oder Fallback 'High Performance'.", True),
                    Tuple.Create("TimerEnabled", "1ms Timer-Auflösung", "NtSetTimerResolution / timeBeginPeriod für reduzierten Input-Lag.", True)
                }),
                Tuple.Create("🎨 RGB & Peripherie", New List(Of Tuple(Of String, String, String, Boolean)) From {
                    Tuple.Create("RGBEnabled", "RGB-Software stoppen", "Beendet Razer Synapse, Logitech G-Hub, iCUE, SteelSeries, MSI Center, ASUS Aura, OpenRGB, SignalRGB etc.", True)
                }),
                Tuple.Create("👁 Wächter-Modus", New List(Of Tuple(Of String, String, String, Boolean)) From {
                    Tuple.Create("GuardModeEnabled", "Auto-Re-Block alle 3s", "Hintergrund-Thread prüft und blockiert neu gestartete Overlay-Prozesse und DLLs.", True)
                })
            }

            For Each cat In categories
                y = AddCategory(pnlOptions, y, cat.Item1, cat.Item2)
            Next

            pnlOptions.Height = y + 20
        End Sub

        ''' <summary>Adds a category with checkbox options to the options panel.</summary>
        Private Function AddCategory(parent As Panel, y As Integer, title As String, items As List(Of Tuple(Of String, String, String, Boolean))) As Integer
            Dim lblCat = New Label With {
                .Text = title,
                .Font = New Font("Segoe UI", 10, FontStyle.Bold),
                .ForeColor = Color.FromArgb(0, 200, 120),
                .Location = New Point(0, y),
                .AutoSize = True
            }
            parent.Controls.Add(lblCat)
            y += 30

            For Each item In items
                Dim pnlItem = New Panel With {
                    .Size = New Size(GetOptionRowWidth(), 55),
                    .Location = New Point(10, y),
                    .BackColor = Color.FromArgb(24, 24, 30),
                    .Tag = item.Item1
                }

                Dim chk = New CheckBox With {
                    .Name = "chk_" & item.Item1,
                    .Text = item.Item2,
                    .Font = New Font("Segoe UI", 9),
                    .ForeColor = Color.White,
                    .Location = New Point(12, 8),
                    .AutoSize = True,
                    .Checked = item.Item4
                }
                AddHandler chk.CheckedChanged, AddressOf Option_CheckedChanged

                Dim lblDesc = New Label With {
                    .Text = item.Item3,
                    .Font = New Font("Segoe UI", 7.5F),
                    .ForeColor = Color.DarkGray,
                    .Location = New Point(12, 30),
                    .Size = New Size(pnlItem.Width - 24, 20)
                }

                _optionRows.Add(pnlItem)
                _optionDescLabels.Add(lblDesc)
                pnlItem.Controls.AddRange({chk, lblDesc})
                parent.Controls.Add(pnlItem)
                y += 60
            Next

            Return y + 10
        End Function

        ''' <summary>Width for an option row so it fills the available options column.</summary>
        Private Function GetOptionRowWidth() As Integer
            Return Math.Max(160, pnlOptions.ClientSize.Width - 20)
        End Function

        ''' <summary>Stretches option rows and descriptions to the current options panel width.</summary>
        Private Sub OptionsPanel_SizeChanged(sender As Object, e As EventArgs)
            Dim rowWidth = GetOptionRowWidth()
            For i = 0 To _optionRows.Count - 1
                _optionRows(i).Width = rowWidth
                _optionDescLabels(i).Width = Math.Max(120, rowWidth - 24)
            Next
        End Sub

        ''' <summary>Syncs checkbox state to the corresponding property.</summary>
        Private Sub Option_CheckedChanged(sender As Object, e As EventArgs)
            Dim chk = DirectCast(sender, CheckBox)
            Dim propName = chk.Name.Replace("chk_", "")
            Dim prop = Me.GetType().GetProperty(propName)
            If prop IsNot Nothing AndAlso prop.PropertyType = GetType(Boolean) Then
                prop.SetValue(Me, chk.Checked)
            End If
        End Sub

        ''' <summary>Applies all enabled optimizations sequentially.</summary>
        Private Async Sub BtnApply_Click(sender As Object, e As EventArgs)
            btnApply.Enabled = False
            btnRevert.Enabled = False
            pgbProgress.Visible = True
            pgbProgress.Value = 0
            lblProgress.Text = "Initialisiere..."

            AddLog("═══════════════════════════════════")
            AddLog("⚡ GAMING OPTIMIERUNG GESTARTET")
            AddLog("═══════════════════════════════════")

            Try
                Dim steps As New List(Of Func(Of Task))
                If ZeroHookEnabled Then steps.Add(AddressOf ApplyZeroHookAsync)
                If ServicesEnabled Then steps.Add(AddressOf ApplyServicesAsync)
                If TweaksEnabled Then steps.Add(AddressOf ApplyTweaksAsync)
                If PowerPlanEnabled Then steps.Add(AddressOf ApplyPowerPlanAsync)
                If TimerEnabled Then steps.Add(AddressOf ApplyTimerAsync)
                If RGBEnabled Then steps.Add(AddressOf ApplyRGBAsync)

                For i = 0 To steps.Count - 1
                    lblProgress.Text = $"Schritt {i + 1}/{steps.Count}..."
                    pgbProgress.Value = CInt((i / steps.Count) * 100)
                    Await steps(i)()
                Next

                pgbProgress.Value = 100
                lblProgress.Text = "Abgeschlossen"
                AddLog("═══════════════════════════════════")
                AddLog("✅ ALLE OPTIMIERUNGEN ANGEWENDET")
                AddLog("═══════════════════════════════════")

                btnRevert.Enabled = True
            Catch ex As Exception
                AddLog($"[FEHLER] {ex.Message}", LogLevel.Error)
            Finally
                btnApply.Enabled = True
            End Try
        End Sub

        ''' <summary>Reverts all applied optimizations.</summary>
        Private Async Sub BtnRevert_Click(sender As Object, e As EventArgs)
            btnApply.Enabled = False
            btnRevert.Enabled = False
            pgbProgress.Visible = True
            pgbProgress.Value = 0
            lblProgress.Text = "Stelle wieder her..."

            AddLog("═══════════════════════════════════")
            AddLog("↩ ZURÜCKSETZUNG GESTARTET")
            AddLog("═══════════════════════════════════")

            Try
                Await _zeroHook.RemoveBlockAsync()
                AddLog("[ZeroHook] Blöcke entfernt")

                Await _serviceMgr.RestoreAsync()
                AddLog("[Services] Wiederhergestellt")

                Await _registryMgr.RevertAsync()
                AddLog("[Registry] Zurückgesetzt")

                Await _powerPlanMgr.SetPlanAsync("Balanced")
                AddLog("[PowerPlan] Balanced")

                Await _timerMgr.SetResolutionAsync(False)
                AddLog("[Timer] Standard")

                Await _rgbMgr.RestoreRGBAsync()
                AddLog("[RGB] Manuelle Neustart nötig")

                pgbProgress.Value = 100
                lblProgress.Text = "Fertig"
                AddLog("═══════════════════════════════════")
                AddLog("✅ ZURÜCKSETZUNG ABGESCHLOSSEN")
                AddLog("═══════════════════════════════════")
            Catch ex As Exception
                AddLog($"[FEHLER] {ex.Message}", LogLevel.Error)
            Finally
                btnApply.Enabled = True
            End Try
        End Sub

        ''' <summary>Applies ZeroHook ACL blocking.</summary>
        Private Async Function ApplyZeroHookAsync() As Task
            AddLog("[ZeroHook] Wende ACL-Blockierung an...")
            Dim result = Await _zeroHook.ApplyBlockAsync()
            If result.Success Then
                AddLog($"[ZeroHook] ✓ {result.BlockedCount} DLLs blockiert, {result.FailedCount} fehlgeschlagen")
                _changeLog.LogChange(New ChangeLogEntry With {.ModuleName = "ZeroHook", .Action = ChangeAction.Blocked, .Target = $"{result.BlockedCount} DLLs", .CanUndo = True})
            Else
                AddLog($"[ZeroHook] ✗ Fehler: {result.ErrorMessage}", LogLevel.Error)
            End If
        End Function

        ''' <summary>Optimizes Windows services for gaming.</summary>
        Private Async Function ApplyServicesAsync() As Task
            AddLog("[Services] Optimiere Dienste...")
            Dim result = Await _serviceMgr.OptimizeAsync()
            If result.Success Then
                AddLog($"[Services] ✓ {result.Stopped.Count} gestoppt, {result.Changed.Count} Startup geändert")
                _changeLog.LogChange(New ChangeLogEntry With {.ModuleName = "Services", .Action = ChangeAction.ServiceStopped, .Target = String.Join(", ", result.Stopped), .CanUndo = True})
            Else
                For Each errorPair In result.Errors
                    AddLog($"[Services] ✗ {errorPair.Key}: {errorPair.Value}", LogLevel.Warning)
                Next
            End If
        End Function

        ''' <summary>Applies registry tweaks for gaming.</summary>
        Private Async Function ApplyTweaksAsync() As Task
            AddLog("[Registry] Wende Gaming Tweaks an...")
            Dim result = Await _registryMgr.ApplyAsync()
            If result.Success Then
                AddLog($"[Registry] ✓ {result.Applied.Count} Tweaks angewendet")
                _changeLog.LogChange(New ChangeLogEntry With {.ModuleName = "Registry", .Action = ChangeAction.RegistryChanged, .Target = String.Join(", ", result.Applied), .CanUndo = True})
            Else
                For Each errorPair In result.Errors
                    AddLog($"[Registry] ✗ {errorPair.Key}: {errorPair.Value}", LogLevel.Warning)
                Next
            End If
        End Function

        ''' <summary>Sets Ultimate Performance power plan.</summary>
        Private Async Function ApplyPowerPlanAsync() As Task
            AddLog("[PowerPlan] Setze Ultimate Performance...")
            If Await _powerPlanMgr.SetPlanAsync("UltimatePerformance") Then
                AddLog("[PowerPlan] ✓ Ultimate Performance aktiv")
                _changeLog.LogChange(New ChangeLogEntry With {.ModuleName = "PowerPlan", .Action = ChangeAction.PowerPlanChanged, .Target = "Ultimate Performance", .CanUndo = True})
            Else
                AddLog("[PowerPlan] ✗ Fehlgeschlagen", LogLevel.Error)
            End If
        End Function

        ''' <summary>Sets 1ms timer resolution.</summary>
        Private Async Function ApplyTimerAsync() As Task
            AddLog("[Timer] Setze 1ms Auflösung...")
            If Await _timerMgr.SetResolutionAsync(True) Then
                AddLog("[Timer] ✓ 1ms aktiv (Input-Lag reduziert)")
                _changeLog.LogChange(New ChangeLogEntry With {.ModuleName = "Timer", .Action = ChangeAction.TimerResolutionChanged, .Target = "1ms", .CanUndo = True})
            Else
                AddLog("[Timer] ✗ Fehlgeschlagen", LogLevel.Error)
            End If
        End Function

        ''' <summary>Stops RGB software processes.</summary>
        Private Async Function ApplyRGBAsync() As Task
            AddLog("[RGB] Stoppe RGB-Software...")
            Dim result = Await _rgbMgr.StopRGBAsync()
            If result.Success Then
                AddLog($"[RGB] ✓ {result.Stopped.Count} Prozesse gestoppt")
                _changeLog.LogChange(New ChangeLogEntry With {.ModuleName = "RGB", .Action = ChangeAction.RGBStopped, .Target = String.Join(", ", result.Stopped), .CanUndo = True})
            Else
                For Each errorPair In result.Errors
                    AddLog($"[RGB] ✗ {errorPair.Key}: {errorPair.Value}", LogLevel.Warning)
                Next
            End If
        End Function

        ''' <summary>Loads settings (toggles use defaults, not persisted yet).</summary>
        Private Sub LoadSettings()
            ' Optimization toggles intentionally use their defaults; they are not persisted yet.
        End Sub

        ''' <summary>Adds a log entry to the UI log.</summary>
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