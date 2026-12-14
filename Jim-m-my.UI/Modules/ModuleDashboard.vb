Imports System
Imports System.Drawing
Imports System.Linq
Imports System.Windows.Forms
Imports Microsoft.Win32
Imports Jim_m_my.Core

Namespace Jim_m_my.UI.Modules

    ''' <summary>Dashboard module - system info, quick actions, status grid, live log.</summary>
    Public Class ModuleDashboard
        Inherits UserControl

        Private ReadOnly _zeroHook As ZeroHookService
        Private ReadOnly _serviceMgr As ServiceManager
        Private ReadOnly _registryMgr As RegistryTweakManager
        Private ReadOnly _powerPlanMgr As PowerPlanManager
        Private ReadOnly _timerMgr As TimerResolutionManager
        Private ReadOnly _rgbMgr As RGBManager
        Private ReadOnly _perfMonitor As PerformanceMonitor
        Private ReadOnly _processProvider As IProcessProvider
        Private _lastSnapshot As PerformanceSnapshot

        ' UI Elements
        Private pnlSystemInfo As Panel
        Private pnlQuickActions As Panel
        Private pnlStatusGrid As TableLayoutPanel
        Private lstLog As ListBox
        Private tmrRefresh As Timer

        ''' <summary>Initializes a new instance with all required services.</summary>
        Public Sub New(zeroHook As ZeroHookService, serviceMgr As ServiceManager, registryMgr As RegistryTweakManager,
                       powerPlanMgr As PowerPlanManager, timerMgr As TimerResolutionManager, rgbMgr As RGBManager,
                       perfMonitor As PerformanceMonitor, processProvider As IProcessProvider)
            _zeroHook = zeroHook
            _serviceMgr = serviceMgr
            _registryMgr = registryMgr
            _powerPlanMgr = powerPlanMgr
            _timerMgr = timerMgr
            _rgbMgr = rgbMgr
            _perfMonitor = perfMonitor
            _processProvider = processProvider

            InitializeComponent()
            LoadData()
        End Sub

        Private Sub InitializeComponent()
            Me.Dock = DockStyle.Fill
            Me.BackColor = Color.FromArgb(18, 18, 22)
            Me.Padding = New Padding(0)

            ' Main layout: Left (System Info + Quick Actions) | Right (Log)
            Dim pnlMain As New TableLayoutPanel With {
                .Dock = DockStyle.Fill,
                .ColumnCount = 2,
                .RowCount = 1,
                .BackColor = Color.Transparent
            }
            pnlMain.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 60))
            pnlMain.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 40))

            ' Left Panel
            Dim pnlLeft As New Panel With {
                .Dock = DockStyle.Fill,
                .Padding = New Padding(0, 0, 10, 0)
            }

            ' System Info Cards
            pnlSystemInfo = CreateSystemInfoPanel()
            pnlLeft.Controls.Add(pnlSystemInfo)

            ' Quick Actions
            pnlQuickActions = CreateQuickActionsPanel()
            pnlQuickActions.Location = New Point(0, pnlSystemInfo.Bottom + 15)
            pnlLeft.Controls.Add(pnlQuickActions)

            ' Status Grid
            pnlStatusGrid = CreateStatusGrid()
            pnlStatusGrid.Location = New Point(0, pnlQuickActions.Bottom + 15)
            pnlLeft.Controls.Add(pnlStatusGrid)
            AddHandler pnlLeft.ClientSizeChanged, Sub(s, e) ResizeStatusGrid(pnlLeft)
            ResizeStatusGrid(pnlLeft)

            ' Right Panel - Live Log
            Dim pnlRight As New Panel With {
                .Dock = DockStyle.Fill,
                .Padding = New Padding(10, 0, 0, 0)
            }

            Dim lblLogTitle As New Label With {
                .Text = "📋 Live Aktivitätslog",
                .Font = New Font("Segoe UI", 10, FontStyle.Bold),
                .ForeColor = Color.FromArgb(0, 200, 120),
                .Location = New Point(0, 0),
                .AutoSize = True
            }

            lstLog = New ListBox With {
                .Location = New Point(0, 30),
                .Size = New Size(pnlRight.Width - 20, pnlRight.Height - 40),
                .BackColor = Color.FromArgb(12, 12, 16),
                .ForeColor = Color.FromArgb(0, 255, 140),
                .BorderStyle = BorderStyle.FixedSingle,
                .Font = New Font("Consolas", 8.5F),
                .ItemHeight = 16,
                .Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
            }

            pnlRight.Controls.AddRange({lblLogTitle, lstLog})

            pnlMain.Controls.Add(pnlLeft, 0, 0)
            pnlMain.Controls.Add(pnlRight, 1, 0)
            Me.Controls.Add(pnlMain)

            ' Refresh timer
            tmrRefresh = New Timer With {.Interval = 5000}
            AddHandler tmrRefresh.Tick, AddressOf TmrRefresh_Tick
            tmrRefresh.Start()
        End Sub

        ''' <summary>Stretches the status grid to the full width of the left column.</summary>
        Private Sub ResizeStatusGrid(parent As Panel)
            If pnlStatusGrid Is Nothing Then Return
            pnlStatusGrid.Width = Math.Max(200, parent.ClientSize.Width - parent.Padding.Horizontal)
        End Sub

        ''' <summary>Creates the system info panel with CPU, RAM, GPU, Timer, Power Plan, ZeroHook cards.</summary>
        Private Function CreateSystemInfoPanel() As Panel
            Dim pnl = New Panel With {
                .Height = 140,
                .Width = 600,
                .BackColor = Color.Transparent
            }

            Dim cards = New List(Of Tuple(Of String, String, String, Color)) From {
                Tuple.Create("CPU", "—", "Auslastung", Color.FromArgb(0, 170, 90)),
                Tuple.Create("RAM", "—", "Verfügbar / Gesamt", Color.FromArgb(0, 150, 200)),
                Tuple.Create("GPU", "—", "Auslastung / VRAM", Color.FromArgb(200, 120, 0)),
                Tuple.Create("Timer", "—", "Auflösung", Color.FromArgb(180, 0, 180)),
                Tuple.Create("Energieplan", "—", "Aktiver Plan", Color.FromArgb(0, 180, 180)),
                Tuple.Create("ZeroHook", "—", "Blockierte DLLs", Color.FromArgb(255, 180, 0))
            }

            Dim x As Integer = 0
            For Each card In cards
                Dim cardPnl = CreateInfoCard(card.Item1, card.Item2, card.Item3, card.Item4)
                cardPnl.Location = New Point(x, 0)
                cardPnl.Tag = card.Item1
                pnl.Controls.Add(cardPnl)
                x += 205
            Next

            Return pnl
        End Function

        Private Function CreateInfoCard(title As String, value As String, desc As String, accent As Color) As Panel
            Dim pnl = New Panel With {
                .Size = New Size(195, 130),
                .BackColor = Color.FromArgb(24, 24, 30)
            }

            Dim pnlAccent = New Panel With {
                .Height = 4,
                .Dock = DockStyle.Top,
                .BackColor = accent
            }

            Dim lblTitle = New Label With {
                .Text = title,
                .Font = New Font("Segoe UI", 8, FontStyle.Bold),
                .ForeColor = Color.Silver,
                .Location = New Point(12, 18),
                .AutoSize = True
            }

            Dim lblValue = New Label With {
                .Text = value,
                .Font = New Font("Segoe UI", 18, FontStyle.Bold),
                .ForeColor = Color.White,
                .Location = New Point(12, 42),
                .AutoSize = True,
                .Name = "lblValue"
            }

            Dim lblDesc = New Label With {
                .Text = desc,
                .Font = New Font("Segoe UI", 7.5F),
                .ForeColor = Color.DarkGray,
                .Location = New Point(12, 85),
                .AutoSize = True
            }

            pnl.Controls.AddRange({pnlAccent, lblTitle, lblValue, lblDesc})
            Return pnl
        End Function

        Private Function CreateQuickActionsPanel() As Panel
            Dim pnl = New Panel With {
                .Height = 50,
                .Width = 600,
                .BackColor = Color.Transparent
            }

            Dim actions As New List(Of Tuple(Of String, String, EventHandler)) From {
                New Tuple(Of String, String, EventHandler)("ZeroHook Scannen", "Overlay DLLs finden", AddressOf BtnScanHooks_Click),
                New Tuple(Of String, String, EventHandler)("Hooks Pruefen", "Laufende Spiele scannen", AddressOf BtnCheckHooks_Click)
            }

            Dim x As Integer = 0
            For Each action In actions
                Dim btn = New Button With {
                    .Text = action.Item1,
                    .Size = New Size(195, 40),
                    .Location = New Point(x, 0),
                    .FlatStyle = FlatStyle.Flat,
                    .BackColor = Color.FromArgb(30, 30, 38),
                    .ForeColor = Color.White,
                    .Font = New Font("Segoe UI", 9),
                    .Cursor = Cursors.Hand,
                    .Tag = action.Item2
                }
                btn.FlatAppearance.BorderColor = Color.FromArgb(50, 50, 60)
                btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(40, 40, 50)
                AddHandler btn.Click, action.Item3
                pnl.Controls.Add(btn)
                x += 205
            Next

            Return pnl
        End Function

        Private Function CreateStatusGrid() As TableLayoutPanel
            Dim grid = New TableLayoutPanel With {
                .ColumnCount = 4,
                .RowCount = 3,
                .Size = New Size(200, 180),
                .BackColor = Color.Transparent,
                .CellBorderStyle = TableLayoutPanelCellBorderStyle.Single
            }
            grid.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 25))
            grid.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 25))
            grid.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 25))
            grid.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 25))

            Dim categories = New String() {
                "ZeroHook", "Dienste", "Registry", "Energieplan",
                "Timer", "RGB", "Netzwerk", "Game Bar",
                "Autostart", "Prozesse", "Hooks", "Ausschlüsse"
            }

            Dim row As Integer = 0, col As Integer = 0
            For Each cat In categories
                Dim card = CreateStatusCard(cat)
                grid.Controls.Add(card, col, row)
                col += 1
                If col >= 4 Then
                    col = 0
                    row += 1
                End If
            Next

            Return grid
        End Function

        Private Function CreateStatusCard(title As String) As Panel
            Dim pnl = New Panel With {
                .Margin = New Padding(5),
                .BackColor = Color.FromArgb(24, 24, 30)
            }

            Dim lblTitle = New Label With {
                .Text = title,
                .Font = New Font("Segoe UI", 8, FontStyle.Bold),
                .ForeColor = Color.Silver,
                .Location = New Point(8, 6),
                .AutoSize = True,
                .Name = "lblTitle"
            }

            Dim lblStatus = New Label With {
                .Text = "—",
                .Font = New Font("Segoe UI", 9),
                .ForeColor = Color.White,
                .Location = New Point(8, 28),
                .AutoSize = True,
                .Name = "lblStatus"
            }

            pnl.Controls.AddRange({lblTitle, lblStatus})
            Return pnl
        End Function

        Private Async Sub LoadData()
            Await RefreshAllAsync()
        End Sub

        Private Async Sub TmrRefresh_Tick(sender As Object, e As EventArgs)
            Await RefreshAllAsync()
        End Sub

        Private Async Function RefreshAllAsync() As Task
            Try
                ' System Info
                UpdateSystemInfo()

                ' Status Grid
                Await UpdateStatusGridAsync()
            Catch ex As Exception
                AddLog($"[Dashboard Fehler] {ex.Message}")
            End Try
        End Function

        Private Sub UpdateSystemInfo()
            Try
                ' CPU
                Dim cpuPnl = pnlSystemInfo.Controls.Find("CPU", True).FirstOrDefault()
                If cpuPnl IsNot Nothing Then
                    Dim lbl = cpuPnl.Controls.Find("lblValue", True).FirstOrDefault()
                    If lbl IsNot Nothing Then lbl.Text = If(_lastSnapshot Is Nothing, "—", $"{_lastSnapshot.CPUUsage:F1}%")
                End If

                ' RAM
                Dim ramPnl = pnlSystemInfo.Controls.Find("RAM", True).FirstOrDefault()
                If ramPnl IsNot Nothing Then
                    Dim lbl = ramPnl.Controls.Find("lblValue", True).FirstOrDefault()
                    If lbl IsNot Nothing Then
                        Dim total = GetTotalRAMMB()
                        If _lastSnapshot Is Nothing OrElse _lastSnapshot.RAMUsagePercent < 0 OrElse total = 0 Then
                            lbl.Text = "nicht verfügbar"
                        Else
                            lbl.Text = $"{_lastSnapshot.RAMUsageMB:N0} / {total:N0} MB"
                        End If
                    End If
                End If

                ' Timer
                Dim timerPnl = pnlSystemInfo.Controls.Find("Timer", True).FirstOrDefault()
                If timerPnl IsNot Nothing Then
                    Dim lbl = timerPnl.Controls.Find("lblValue", True).FirstOrDefault()
                    If lbl IsNot Nothing Then
                        lbl.Text = $"{_timerMgr.GetCurrentResolution():F3} ms"
                        lbl.ForeColor = If(_timerMgr.IsActive, Color.LimeGreen, Color.White)
                    End If
                End If

                ' Power Plan
                Dim powerPnl = pnlSystemInfo.Controls.Find("Energieplan", True).FirstOrDefault()
                If powerPnl IsNot Nothing Then
                    Dim lbl = powerPnl.Controls.Find("lblValue", True).FirstOrDefault()
                    If lbl IsNot Nothing Then lbl.Text = _powerPlanMgr.GetCurrentPlanName()
                End If

                ' ZeroHook
                Dim zhPnl = pnlSystemInfo.Controls.Find("ZeroHook", True).FirstOrDefault()
                If zhPnl IsNot Nothing Then
                    Dim lbl = zhPnl.Controls.Find("lblValue", True).FirstOrDefault()
                    If lbl IsNot Nothing Then
                        Dim settings = _zeroHook.GetSettings()
                        lbl.Text = settings.BlockedDLLs.Count.ToString()
                    End If
                End If
            Catch
            End Try
        End Sub

        Private Async Function UpdateStatusGridAsync() As Task
            ' ZeroHook
            UpdateStatusCard("ZeroHook", If(_zeroHook.IsAvailable, "✓ Verfügbar", "✗ Nicht gefunden"),
                           If(_zeroHook.IsAvailable, Color.LimeGreen, Color.Red))

            ' Services
            Dim svcStatus = Await Task.Run(Function() _serviceMgr.GetStatus())
            Dim optimized = svcStatus.Values.Where(Function(v) v.IsOptimized).Count()
            UpdateStatusCard("Dienste", $"{optimized}/{svcStatus.Count} optimiert",
                           If(optimized = svcStatus.Count, Color.LimeGreen, Color.Orange))

            ' Registry: count tweaks whose live value already matches the target value.
            Dim regText As String = "nicht verfügbar"
            Dim regColor As Color = Color.Silver
            Try
                Dim regResult = Await Task.Run(Function()
                                                   Dim state = _registryMgr.GetCurrentState()
                                                   Dim applied = 0
                                                   For Each tweak In _registryMgr.Tweaks
                                                       Dim key = $"{tweak.Path}\{tweak.Name}"
                                                       Dim current As Object = Nothing
                                                       If state.TryGetValue(key, current) Then
                                                           Try
                                                               If Convert.ToString(current, Globalization.CultureInfo.InvariantCulture) =
                                                                  Convert.ToString(tweak.Value, Globalization.CultureInfo.InvariantCulture) Then
                                                                   applied += 1
                                                               End If
                                                           Catch
                                                           End Try
                                                       End If
                                                   Next
                                                   Return New Tuple(Of Integer, Integer)(applied, _registryMgr.Tweaks.Count)
                                               End Function)
                regText = $"{regResult.Item1}/{regResult.Item2} gesetzt"
                regColor = If(regResult.Item1 = 0, Color.Silver, Color.LimeGreen)
            Catch
            End Try
            UpdateStatusCard("Registry", regText, regColor)

            ' Power Plan
            Dim powerPlanName = Await Task.Run(Function() _powerPlanMgr.GetCurrentPlanName())
            UpdateStatusCard("Energieplan", powerPlanName,
                           If(powerPlanName.Contains("Ultimate"), Color.LimeGreen, Color.Silver))

            ' Timer: report the real measured resolution, not a label guess.
            Dim timerMs = _timerMgr.GetCurrentResolution()
            UpdateStatusCard("Timer", $"{timerMs:F3} ms",
                           If(_timerMgr.IsActive, Color.LimeGreen, Color.Silver))

            ' RGB
            Dim rgbStatus = Await Task.Run(Function() _rgbMgr.GetRGBStatus())
            Dim running = rgbStatus.Values.Where(Function(v) v).Count()
            UpdateStatusCard("RGB", If(running > 0, $"{running} aktiv", "Keine erkannt"),
                           If(running > 0, Color.Orange, Color.LimeGreen))

            ' Network throttling (real registry value)
            Dim throttling = ReadDword(RegistryHive.LocalMachine,
                                       "SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile",
                                       "NetworkThrottlingIndex")
            If throttling.HasValue AndAlso throttling.Value = -1 Then
                UpdateStatusCard("Netzwerk", "Throttling aus", Color.LimeGreen)
            ElseIf throttling.HasValue Then
                UpdateStatusCard("Netzwerk", $"Throttling: {throttling.Value}", Color.Silver)
            Else
                UpdateStatusCard("Netzwerk", "Nicht gesetzt", Color.Silver)
            End If

            ' Game Bar / Game DVR (real registry values)
            Dim dvr = ReadDword(RegistryHive.CurrentUser, "System\GameConfigStore", "GameDVR_Enabled")
            Dim gameMode = ReadDword(RegistryHive.CurrentUser, "Software\Microsoft\GameBar", "AutoGameModeEnabled")
            If dvr.HasValue AndAlso dvr.Value = 0 Then
                UpdateStatusCard("Game Bar", If(gameMode.HasValue AndAlso gameMode.Value = 1, "Game Mode an, DVR aus", "DVR aus"),
                               Color.LimeGreen)
            ElseIf dvr.HasValue AndAlso dvr.Value = 1 Then
                UpdateStatusCard("Game Bar", "DVR aktiv", Color.Orange)
            Else
                UpdateStatusCard("Game Bar", "Nicht gesetzt", Color.Silver)
            End If

            ' Autostart
            Dim autoRun = Await Task.Run(Function() _zeroHook.IsAutoRunRegistered())
            UpdateStatusCard("Autostart", If(autoRun, "✓ Registriert", "Nicht registriert"),
                           If(autoRun, Color.LimeGreen, Color.Silver))

            ' Prozesse
            Dim processCount = Await Task.Run(Function()
                                                  Return _processProvider.GetProcessCount()
                                              End Function)
            UpdateStatusCard("Prozesse", $"{processCount} laufend", Color.Silver)

            ' Hooks
            UpdateStatusCard("Hooks", "Klicken zum Scannen", Color.Silver)

            ' Exclusions
            Dim zhSettings = Await Task.Run(Function() _zeroHook.GetSettings())
            UpdateStatusCard("Ausschlüsse", $"{zhSettings.ExcludedPaths.Count} Pfade", Color.Silver)
        End Function

        Private Sub UpdateStatusCard(title As String, status As String, color As Color)
            For Each ctrl In pnlStatusGrid.Controls
                Dim pnl = TryCast(ctrl, Panel)
                If pnl IsNot Nothing Then
                    Dim lblTitle = pnl.Controls.Find("lblTitle", False).FirstOrDefault()
                    If lblTitle IsNot Nothing AndAlso lblTitle.Text = title Then
                        Dim lblStatus = pnl.Controls.Find("lblStatus", False).FirstOrDefault()
                        If lblStatus IsNot Nothing Then
                            lblStatus.Text = status
                            lblStatus.ForeColor = color
                        End If
                        Exit For
                    End If
                End If
            Next
        End Sub

        Private Function ReadDword(hive As RegistryHive, subKey As String, valueName As String) As Integer?
            Try
                Using baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default)
                    Using key = baseKey.OpenSubKey(subKey, False)
                        If key Is Nothing Then Return Nothing
                        Dim raw = key.GetValue(valueName, Nothing)
                        If raw Is Nothing Then Return Nothing
                        Return Convert.ToInt32(raw, Globalization.CultureInfo.InvariantCulture)
                    End Using
                End Using
            Catch
                Return Nothing
            End Try
        End Function

        Private Function GetTotalRAMMB() As Long
            Try
                Return CLng(New Microsoft.VisualBasic.Devices.ComputerInfo().TotalPhysicalMemory) \ (1024 * 1024)
            Catch
                Try
                    Return GC.GetGCMemoryInfo().TotalAvailableMemoryBytes \ (1024 * 1024)
                Catch
                    Return 0
                End Try
            End Try
        End Function

        Private Sub BtnScanHooks_Click(sender As Object, e As EventArgs)
            AddLog("[ZeroHook] Starte DLL-Scan...")
            Task.Run(Async Function()
                         Dim result = Await _zeroHook.ApplyBlockAsync(True)
                         Me.Invoke(Sub()
                                       AddLog($"[ZeroHook] Scan: {result.BlockedCount} blockiert, {result.FailedCount} fehlgeschlagen")
                                   End Sub)
                     End Function)
        End Sub

        Private Sub BtnCheckHooks_Click(sender As Object, e As EventArgs)
            AddLog("[ZeroHook] Prüfe laufende Spiele auf Hooks...")
            Task.Run(Async Function()
                         Dim hooks = Await _zeroHook.ScanHooksAsync()
                         Me.Invoke(Sub()
                                       For Each h In hooks
                                           AddLog($"[Hook] {h.ProcessName} (PID: {h.ProcessId}): {h.Hooks.Count} Hook(s)")
                                           For Each hk In h.Hooks
                                               AddLog($"  -> {hk.ModuleName} ({hk.Category})")
                                           Next
                                       Next
                                       If hooks.Count = 0 Then AddLog("[Hook] Keine Hooks in Spielen gefunden")
                                   End Sub)
                     End Function)
        End Sub

        Public Sub UpdateMetrics(snapshot As PerformanceSnapshot)
            Me.Invoke(Sub()
                          _lastSnapshot = snapshot

                          ' Update real-time metrics
                          Dim cpuPnl = pnlSystemInfo.Controls.Find("CPU", True).FirstOrDefault()
                          If cpuPnl IsNot Nothing Then
                              Dim lbl = cpuPnl.Controls.Find("lblValue", True).FirstOrDefault()
                              If lbl IsNot Nothing Then lbl.Text = $"{snapshot.CPUUsage:F1}%"
                          End If

                          Dim ramPnl = pnlSystemInfo.Controls.Find("RAM", True).FirstOrDefault()
                          If ramPnl IsNot Nothing Then
                              Dim lbl = ramPnl.Controls.Find("lblValue", True).FirstOrDefault()
                              If lbl IsNot Nothing Then
                                  Dim total = GetTotalRAMMB()
                                  If snapshot.RAMUsagePercent < 0 OrElse total = 0 Then
                                      lbl.Text = "nicht verfügbar"
                                  Else
                                      lbl.Text = $"{snapshot.RAMUsageMB:N0} / {total:N0} MB ({snapshot.RAMUsagePercent:F1}%)"
                                  End If
                              End If
                          End If
                      End Sub)
        End Sub

        Public Sub AddLog(message As String)
            If lstLog.InvokeRequired Then
                lstLog.Invoke(Sub() AddLog(message))
            Else
                lstLog.Items.Add($"[{DateTime.Now:HH:mm:ss}] {message}")
                lstLog.TopIndex = lstLog.Items.Count - 1
                If lstLog.Items.Count > 500 Then lstLog.Items.RemoveAt(0)
            End If
        End Sub

    End Class

End Namespace