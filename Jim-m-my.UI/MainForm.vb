Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.Threading
Imports System.Windows.Forms
Imports Jim_m_my.Core
Imports Jim_m_my.UI.Modules

Namespace Jim_m_my.UI

    ''' <summary>
    ''' Main application window hosting all modules (Dashboard, Gaming Optimizer, Overlay & Hook Manager, etc.),
    ''' managing the boost/restore workflow, system tray integration, and guard mode.
    ''' </summary>
    Partial Public Class MainForm

        ' Dynamic Navigation & Modules
        Private ReadOnly navButtons As New Dictionary(Of String, ModernButton)
        Private ReadOnly modules As New Dictionary(Of String, UserControl)

        ' Services
        Private ReadOnly _zeroHook As New ZeroHookService()
        Private ReadOnly _serviceMgr As New ServiceManager()
        Private ReadOnly _registryMgr As New RegistryTweakManager()
        Private ReadOnly _powerPlanMgr As New PowerPlanManager()
        Private ReadOnly _timerMgr As New TimerResolutionManager()
        Private ReadOnly _rgbMgr As New RGBManager()
        Private ReadOnly _profileMgr As New GameProfileManager()
        Private _changeLog As ChangeLogManager
        Private ReadOnly _perfMonitor As New PerformanceMonitor()
        Private _minimizeToTray As Boolean
        Private _startMinimized As Boolean
        Private _guardIntervalMs As Integer = 3000
        Private _exitRequested As Boolean
        Private _autoBoostPending As Boolean

        ' State
        Private _isBoostActive As Boolean = False
        Private _currentModule As String = "Dashboard"
        Private _guardThread As Thread
        Private _guardRunning As Boolean = False

        ''' <summary>
        ''' Initializes a new instance of the <see cref="MainForm"/> class.
        ''' Sets up designer UI, services, dynamic modules, navigation, and loads settings.
        ''' </summary>
        Public Sub New()
            InitializeComponent()
            InitializeServices()
            InitializeModules()
            InitializeNavigation()
            LoadSettings()
            SwitchModule("Dashboard") ' Show initial module
            UpdateUIState()
            PerformLayout()
            FitToWorkingArea()
        End Sub

        ' ========== RUNTIME INITIALIZATION (DYNAMIC UI & SERVICES) ==========
        ''' <summary>
        ''' Initializes all backend services and wires up logging events.
        ''' </summary>
        Private Sub InitializeServices()
            ' Change log needs the live services for real undo operations
            _changeLog = New ChangeLogManager(_zeroHook, _serviceMgr, _registryMgr, _powerPlanMgr, _timerMgr, _rgbMgr)

            ' Wire up logging
            AddHandler _zeroHook.LogMessage, AddressOf OnServiceLog
            AddHandler _serviceMgr.LogMessage, AddressOf OnServiceLog
            AddHandler _registryMgr.LogMessage, AddressOf OnServiceLog
            AddHandler _powerPlanMgr.LogMessage, AddressOf OnServiceLog
            AddHandler _timerMgr.LogMessage, AddressOf OnServiceLog
            AddHandler _rgbMgr.LogMessage, AddressOf OnServiceLog
            AddHandler _profileMgr.LogMessage, AddressOf OnServiceLog
            AddHandler _changeLog.LogMessage, AddressOf OnServiceLog
            AddHandler _perfMonitor.MetricsUpdated, AddressOf OnMetricsUpdated
            AddHandler _perfMonitor.LogMessage, AddressOf OnServiceLog

            ' Check ZeroHook availability
            If Not _zeroHook.IsAvailable Then
                Log($"[WARN] ZeroHook Launcher not found at: {_zeroHook.GetType().Assembly.Location.Replace("Jim-m-my.Core.dll", "Jim-m-my.ZeroHookLauncher.exe")}", LogLevel.Warning)
            End If
        End Sub

        ''' <summary>
        ''' Creates and registers all 8 module user controls dynamically (require service dependencies).
        ''' </summary>
        Private Sub InitializeModules()
            modules("Dashboard") = New ModuleDashboard(_zeroHook, _serviceMgr, _registryMgr, _powerPlanMgr, _timerMgr, _rgbMgr, _perfMonitor, CType(ProcessProvider.Instance, IProcessProvider))
            modules("GamingOptimizer") = New ModuleGamingOptimizer(_zeroHook, _serviceMgr, _registryMgr, _powerPlanMgr, _timerMgr, _rgbMgr, _changeLog)
            modules("OverlayHookManager") = New ModuleOverlayHookManager(_zeroHook, _changeLog)
            modules("BackgroundAppManager") = New ModuleBackgroundAppManager(_serviceMgr, _changeLog, CType(ProcessProvider.Instance, IProcessProvider))
            modules("WindowsTweakManager") = New ModuleWindowsTweakManager(_registryMgr, _changeLog)
            modules("GameProfileManager") = New ModuleGameProfileManager(_profileMgr, _changeLog, _zeroHook, _serviceMgr, _registryMgr, _powerPlanMgr, _timerMgr, _rgbMgr, CType(ProcessProvider.Instance, IProcessProvider))
            modules("SystemRestoreManager") = New ModuleSystemRestoreManager(_changeLog, _zeroHook, _serviceMgr, _registryMgr, _powerPlanMgr, _timerMgr, _rgbMgr)
            modules("PerformanceMonitor") = New ModulePerformanceMonitor(_perfMonitor)

            ' Add all to content panel (hidden initially)
            For Each kvp In modules
                kvp.Value.Dock = DockStyle.Fill
                kvp.Value.Visible = False
                pnlContent.Controls.Add(kvp.Value)
            Next
        End Sub

        ''' <summary>
        ''' Builds the dynamic sidebar navigation buttons and settings entry.
        ''' </summary>
        Private Sub InitializeNavigation()
            Dim navItems = New List(Of Tuple(Of String, String, String)) From {
                Tuple.Create("Dashboard", "🏠", "Systemübersicht"),
                Tuple.Create("GamingOptimizer", "🚀", "Gaming Optimizer"),
                Tuple.Create("OverlayHookManager", "🛡", "Overlay & Hook Manager"),
                Tuple.Create("BackgroundAppManager", "📦", "Hintergrund-App Manager"),
                Tuple.Create("WindowsTweakManager", "⚙", "Windows Tweak Manager"),
                Tuple.Create("GameProfileManager", "🎮", "Spiel-Profil Manager"),
                Tuple.Create("SystemRestoreManager", "⏪", "System Restore & Changes"),
                Tuple.Create("PerformanceMonitor", "📊", "Performance Monitor")
            }

            For Each item In navItems
                Dim btn = CreateSidebarNavButton($"nav_{item.Item1}", $"  {item.Item2}  {item.Item3}", item.Item1, New Padding(0, 0, 0, ModernTheme.Space2))
                AddHandler btn.Click, AddressOf NavButton_Click
                navButtons(item.Item1) = btn
                flpSidebarNav.Controls.Add(btn)
            Next

            ' Separator
            Dim sep = ModernTheme.CreateSeparator()
            sep.Margin = New Padding(0, 0, 0, ModernTheme.Space2)
            flpSidebarNav.Controls.Add(sep)

            ' Settings button at bottom
            Dim btnSettings = CreateSidebarNavButton("btnSettings", "  ⚙  Einstellungen", Nothing, New Padding(0, ModernTheme.Space3, 0, 0))
            AddHandler btnSettings.Click, AddressOf BtnSettings_Click
            flpSidebarNav.Controls.Add(btnSettings)

            SyncSidebarButtonWidths()
        End Sub

        Private Function CreateSidebarNavButton(name As String, text As String, moduleKey As String, margin As Padding) As ModernButton
            Return New ModernButton With {
                .Name = name,
                .Text = text,
                .Size = New Size(290, 44),
                .ButtonVariant = ModernTheme.ButtonVariant.Ghost,
                .TextAlign = ContentAlignment.MiddleLeft,
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontBodyM,
                .Tag = moduleKey,
                .Margin = margin
            }
        End Function

        Private Sub SyncSidebarButtonWidths()
            Dim itemWidth = flpSidebarNav.ClientSize.Width - flpSidebarNav.Padding.Horizontal
            If itemWidth <= 0 Then Return
            For Each ctrl As Control In flpSidebarNav.Controls
                If ctrl.Width <> itemWidth Then ctrl.Width = itemWidth
            Next
        End Sub

        ''' <summary>
        ''' Centers status text and indicator vertically in the footer.
        ''' </summary>
        Private Sub PnlFooterLeft_Layout(sender As Object, e As LayoutEventArgs) Handles pnlFooterLeft.Layout
            Dim labelTop = Math.Max(0, (pnlFooterLeft.ClientSize.Height - lblStatus.Height) \ 2)
            pnlStatusIndicator.Location = New Point(0, labelTop + (lblStatus.Height - pnlStatusIndicator.Height) \ 2)
            lblStatus.Location = New Point(pnlStatusIndicator.Width * 2, labelTop)
        End Sub

        ''' <summary>
        ''' Keeps the window inside the working area after DPI scaling.
        ''' </summary>
        Private Sub FitToWorkingArea()
            Dim workArea = Screen.FromControl(Me).WorkingArea
            Dim fitted = New Size(Math.Min(Width, workArea.Width), Math.Min(Height, workArea.Height))
            MinimumSize = New Size(Math.Min(MinimumSize.Width, fitted.Width), Math.Min(MinimumSize.Height, fitted.Height))
            If fitted <> Size Then Size = fitted
        End Sub

        ' ========== EVENT HANDLERS ==========
        Private Sub FlpSidebarNav_Resize(sender As Object, e As EventArgs) Handles flpSidebarNav.Resize
            SyncSidebarButtonWidths()
        End Sub

        ''' <summary>
        ''' Handles navigation button clicks to switch the active module.
        ''' </summary>
        Private Sub NavButton_Click(sender As Object, e As EventArgs)
            Dim btn = DirectCast(sender, ModernButton)
            Dim moduleKey = btn.Tag.ToString()
            SwitchModule(moduleKey)
        End Sub

        ''' <summary>
        ''' Switches the visible module and updates navigation button styles.
        ''' </summary>
        ''' <param name="moduleKey">The key of the module to show.</param>
        Private Sub SwitchModule(moduleKey As String)
            If Not modules.ContainsKey(moduleKey) Then Return

            ' Update nav button styles
            For Each kvp In navButtons
                If kvp.Key = moduleKey Then
                    kvp.Value.ButtonVariant = ModernTheme.ButtonVariant.Primary
                Else
                    kvp.Value.ButtonVariant = ModernTheme.ButtonVariant.Ghost
                End If
            Next

            ' Switch content
            For Each kvp In modules
                kvp.Value.Visible = (kvp.Key = moduleKey)
            Next

            _currentModule = moduleKey
            lblTitle.Text = $"  Jim-m-my  >  {GetModuleDisplayName(moduleKey)}"
        End Sub

        ''' <summary>
        ''' Returns the display name for a module key.
        ''' </summary>
        ''' <param name="key">The module key.</param>
        ''' <returns>The localized display name.</returns>
        Private Function GetModuleDisplayName(key As String) As String
            Select Case key
                Case "Dashboard" : Return "Systemübersicht"
                Case "GamingOptimizer" : Return "Gaming Optimizer"
                Case "OverlayHookManager" : Return "Overlay & Hook Manager"
                Case "BackgroundAppManager" : Return "Hintergrund-App Manager"
                Case "WindowsTweakManager" : Return "Windows Tweak Manager"
                Case "GameProfileManager" : Return "Spiel-Profil Manager"
                Case "SystemRestoreManager" : Return "System Restore & Changes"
                Case "PerformanceMonitor" : Return "Performance Monitor"
                Case Else : Return key
            End Select
        End Function

        ''' <summary>
        ''' Handles the Boost button click to start the full optimization workflow.
        ''' </summary>
        Private Async Sub BtnBoost_Click(sender As Object, e As EventArgs) Handles btnBoost.Click
            If _isBoostActive Then Return
            _isBoostActive = True
            UpdateUIState()

            Log("═══════════════════════════════════")
            Log("🚀 JIM-M-MY BOOST GESTARTET")
            Log("═══════════════════════════════════")

            ' Run all optimizations
            Await RunBoostAsync()

            Log("═══════════════════════════════════")
            Log("✅ BOOST ABGESCHLOSSEN")
            Log("═══════════════════════════════════")
        End Sub

        ''' <summary>
        ''' Handles the Restore button click to revert all optimizations.
        ''' </summary>
        Private Async Sub BtnRestore_Click(sender As Object, e As EventArgs) Handles btnRestore.Click
            If Not _isBoostActive Then Return

            Log("═══════════════════════════════════")
            Log("🔄 WIEDERHERSTELLUNG GESTARTET")
            Log("═══════════════════════════════════")

            Await RunRestoreAsync()

            _isBoostActive = False
            UpdateUIState()

            Log("═══════════════════════════════════")
            Log("✅ WIEDERHERSTELLUNG ABGESCHLOSSEN")
            Log("═══════════════════════════════════")
        End Sub

        ''' <summary>
        ''' Executes the full boost sequence: ZeroHook, Services, Registry, Power Plan, Timer, RGB, Guard Mode, Performance Monitor.
        ''' </summary>
        Private Async Function RunBoostAsync() As Task
            btnBoost.Enabled = False
            btnRestore.Enabled = False
            SetStatus("Optimierung läuft...", Color.Orange)

            Try
                ' 1. ZeroHook ACL Block
                If CType(modules("OverlayHookManager"), ModuleOverlayHookManager).ZeroHookEnabled Then
                    SetStatus("ZeroHook: ACL-Blockierung wird angewendet...", Color.Orange)
                    Dim result = Await _zeroHook.ApplyBlockAsync()
                    If result.Success Then
                        Log($"[ZeroHook] {result.BlockedCount} DLLs blockiert, {result.FailedCount} fehlgeschlagen")
                        _changeLog.LogChange(New ChangeLogEntry With {
                            .ModuleName = "ZeroHook", .Action = ChangeAction.Blocked,
                            .Target = $"{result.BlockedCount} Overlay DLLs", .CanUndo = True
                        })
                    Else
                        Log($"[ZeroHook] Fehler: {result.ErrorMessage}", LogLevel.Error)
                    End If
                End If

                ' 2. Services
                If CType(modules("GamingOptimizer"), ModuleGamingOptimizer).ServicesEnabled Then
                    SetStatus("Dienste werden optimiert...", Color.Orange)
                    Dim svcResult = Await _serviceMgr.OptimizeAsync()
                    If svcResult.Success Then
                        Log($"[Services] {svcResult.Stopped.Count} gestoppt, {svcResult.Changed.Count} Startup geändert")
                        _changeLog.LogChange(New ChangeLogEntry With {
                            .ModuleName = "Services", .Action = ChangeAction.ServiceStopped,
                            .Target = String.Join(", ", svcResult.Stopped), .CanUndo = True
                        })
                    End If
                End If

                ' 3. Registry Tweaks
                If CType(modules("GamingOptimizer"), ModuleGamingOptimizer).TweaksEnabled Then
                    SetStatus("Registry Tweaks werden angewendet...", Color.Orange)
                    Dim tweakResult = Await _registryMgr.ApplyAsync()
                    If tweakResult.Success Then
                        Log($"[Registry] {tweakResult.Applied.Count} Tweaks angewendet")
                        _changeLog.LogChange(New ChangeLogEntry With {
                            .ModuleName = "Registry", .Action = ChangeAction.RegistryChanged,
                            .Target = String.Join(", ", tweakResult.Applied), .CanUndo = True
                        })
                    End If
                End If

                ' 4. Power Plan
                If CType(modules("GamingOptimizer"), ModuleGamingOptimizer).PowerPlanEnabled Then
                    SetStatus("Energieplan: Ultimate Performance...", Color.Orange)
                    Await _powerPlanMgr.SetPlanAsync("UltimatePerformance")
                    _changeLog.LogChange(New ChangeLogEntry With {
                        .ModuleName = "PowerPlan", .Action = ChangeAction.PowerPlanChanged,
                        .Target = "Ultimate Performance", .CanUndo = True
                    })
                End If

                ' 5. Timer Resolution
                If CType(modules("GamingOptimizer"), ModuleGamingOptimizer).TimerEnabled Then
                    SetStatus("Timer-Auflösung: 1ms...", Color.Orange)
                    Await _timerMgr.SetResolutionAsync(True)
                    _changeLog.LogChange(New ChangeLogEntry With {
                        .ModuleName = "Timer", .Action = ChangeAction.TimerResolutionChanged,
                        .Target = "1ms", .CanUndo = True
                    })
                End If

                ' 6. RGB Software
                If CType(modules("GamingOptimizer"), ModuleGamingOptimizer).RGBEnabled Then
                    SetStatus("RGB-Software wird gestoppt...", Color.Orange)
                    Dim rgbResult = Await _rgbMgr.StopRGBAsync()
                    If rgbResult.Success Then
                        Log($"[RGB] {rgbResult.Stopped.Count} Prozesse gestoppt")
                        _changeLog.LogChange(New ChangeLogEntry With {
                            .ModuleName = "RGB", .Action = ChangeAction.RGBStopped,
                            .Target = String.Join(", ", rgbResult.Stopped), .CanUndo = True
                        })
                    End If
                End If

                ' Game Bar / DVR wird über Registry-Tweaks im Windows-Tweaks-Modul gesteuert.

                ' Start Guard Mode
                If CType(modules("GamingOptimizer"), ModuleGamingOptimizer).GuardModeEnabled Then
                    StartGuardMode()
                End If

                ' Start Performance Monitor
                _perfMonitor.Start(1000)

                SetStatus("Boost aktiv", Color.LimeGreen)
            Catch ex As Exception
                Log($"[Fehler] {ex.Message}", LogLevel.Error)
                SetStatus("Fehler", Color.Red)
            Finally
                btnBoost.Enabled = False
                btnRestore.Enabled = True
            End Try
        End Function

        ''' <summary>
        ''' Executes the full restore sequence: ZeroHook, Services, Registry, Power Plan, Timer, RGB.
        ''' </summary>
        Private Async Function RunRestoreAsync() As Task
            btnRestore.Enabled = False
            btnBoost.Enabled = False
            SetStatus("Wiederherstellung läuft...", Color.Orange)

            StopGuardMode()
            _perfMonitor.Stop()

            Try
                ' 1. ZeroHook Restore
                Dim zhResult = Await _zeroHook.RemoveBlockAsync()
                If zhResult.Success Then
                    Log($"[ZeroHook] {zhResult.BlockedCount} DLLs wiederhergestellt")
                End If

                ' 2. Services Restore
                Dim svcResult = Await _serviceMgr.RestoreAsync()
                If svcResult.Success Then
                    Log($"[Services] {svcResult.Started.Count} gestartet, {svcResult.Changed.Count} Startup wiederhergestellt")
                End If

                ' 3. Registry Revert
                Dim tweakResult = Await _registryMgr.RevertAsync()
                If tweakResult.Success Then
                    Log($"[Registry] {tweakResult.Reverted.Count} Tweaks zurückgesetzt")
                End If

                ' 4. Power Plan Balanced
                Await _powerPlanMgr.SetPlanAsync("Balanced")

                ' 5. Timer Resolution Restore
                Await _timerMgr.SetResolutionAsync(False)

                ' 6. RGB Restore (manual)
                Await _rgbMgr.RestoreRGBAsync()

                SetStatus("Standard wiederhergestellt", Color.Silver)
            Catch ex As Exception
                Log($"[Fehler] {ex.Message}", LogLevel.Error)
                SetStatus("Fehler bei Wiederherstellung", Color.Red)
            Finally
                btnBoost.Enabled = True
                btnRestore.Enabled = False
            End Try
        End Function

        Private Sub StartGuardMode()
            If _guardRunning Then Return
            _guardRunning = True
            Dim interval = _guardIntervalMs
            _guardThread = New Thread(Sub()
                                          While _guardRunning AndAlso _isBoostActive
                                              Thread.Sleep(interval)
                                              If _guardRunning AndAlso _isBoostActive Then
                                                  Try
                                                      _zeroHook.ApplyBlockAsync().GetAwaiter().GetResult()
                                                  Catch
                                                  End Try
                                              End If
                                          End While
                                      End Sub)
            _guardThread.IsBackground = True
            _guardThread.Start()
            Log($"[Guard] Wächter-Modus gestartet ({interval} ms Intervall)")
        End Sub

        Private Sub StopGuardMode()
            _guardRunning = False
            If _guardThread IsNot Nothing AndAlso _guardThread.IsAlive Then
                _guardThread.Join(1000)
            End If
            Log("[Guard] Wächter-Modus gestoppt")
        End Sub

        Private Sub OnMetricsUpdated(sender As Object, snapshot As PerformanceSnapshot)
            ' Update dashboard if visible
            If _currentModule = "Dashboard" Then
                Me.Invoke(Sub()
                              DirectCast(modules("Dashboard"), ModuleDashboard).UpdateMetrics(snapshot)
                          End Sub)
            End If
        End Sub

        Private Sub OnServiceLog(sender As Object, e As LogEventArgs)
            Me.Invoke(Sub()
                          Log($"[{e.Level}] {e.Message}")
                      End Sub)
        End Sub

        Private Sub Log(message As String, Optional level As LogLevel = LogLevel.Info)
            ' Forward to current module's log if it has one
            If modules.ContainsKey(_currentModule) Then
                Dim modControl = modules(_currentModule)
                Dim logMethod = modControl.GetType().GetMethod("AddLog")
                If logMethod IsNot Nothing Then
                    ' AddLog signature: AddLog(message As String, Optional level As LogLevel = LogLevel.Info)
                    ' Pass both parameters to avoid TargetParameterCountException
                    logMethod.Invoke(modControl, New Object() {message, level})
                End If
            End If
        End Sub

        Private Sub SetStatus(text As String, color As Color)
            Me.Invoke(Sub()
                          lblStatus.Text = $"Status: {text}"
                          pnlStatusIndicator.BackColor = color
                      End Sub)
        End Sub

        Private Sub UpdateUIState()
            btnBoost.Enabled = Not _isBoostActive
            btnRestore.Enabled = _isBoostActive
            If _isBoostActive Then
                btnBoost.Text = "🚀  BOOST AKTIV"
                btnBoost.ButtonVariant = ModernTheme.ButtonVariant.Secondary
                lblTitle.ForeColor = ModernTheme.Success
            Else
                btnBoost.Text = "🚀  BOOST STARTEN"
                btnBoost.ButtonVariant = ModernTheme.ButtonVariant.Primary
                lblTitle.ForeColor = ModernTheme.AccentPrimary
            End If
        End Sub

        Private Sub BtnSettings_Click(sender As Object, e As EventArgs)
            Using dlg As New SettingsDialog()
                dlg.ShowDialog(Me)
            End Using
        End Sub

        Private Sub BtnMinimize_Click(sender As Object, e As EventArgs) Handles btnMinimize.Click
            If _minimizeToTray Then
                HideToTray()
            Else
                Me.WindowState = FormWindowState.Minimized
            End If
        End Sub

        Private Async Sub BtnClose_Click(sender As Object, e As EventArgs) Handles btnClose.Click
            If _minimizeToTray Then
                HideToTray()
                Return
            End If
            Await RequestExitAsync()
        End Sub

        Private Async Function RequestExitAsync() As Task
            If _exitRequested Then Return
            If _isBoostActive Then
                If MessageBox.Show("Boost ist aktiv. Wirklich beenden?", "Jim-m-my", MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.No Then
                    Return
                End If
                Await RunRestoreAsync()
                _isBoostActive = False
                UpdateUIState()
            End If
            _exitRequested = True
            If _trayIcon IsNot Nothing Then
                _trayIcon.Visible = False
                _trayIcon.Dispose()
            End If
            Application.Exit()
        End Function

        Private Sub HideToTray()
            If _trayIcon Is Nothing Then Return
            _trayIcon.Visible = True
            Me.Hide()
        End Sub

        Private Sub ShowFromTray()
            Me.Show()
            Me.WindowState = FormWindowState.Normal
            Me.Activate()
            If _trayIcon IsNot Nothing Then _trayIcon.Visible = False
        End Sub

        Private Sub TrayShow_Click(sender As Object, e As EventArgs) Handles trayOpenItem.Click, _trayIcon.DoubleClick
            ShowFromTray()
        End Sub

        Private Async Sub TrayExit_Click(sender As Object, e As EventArgs) Handles trayExitItem.Click
            Await RequestExitAsync()
        End Sub

        Private Sub MainForm_Shown(sender As Object, e As EventArgs) Handles MyBase.Shown
            ' Re-fit after WinForms has applied DPI auto-scaling
            FitToWorkingArea()
            If _autoBoostPending Then
                _autoBoostPending = False
                BtnBoost_Click(Nothing, Nothing)
            End If
            If _startMinimized Then
                If _minimizeToTray Then
                    HideToTray()
                Else
                    Me.WindowState = FormWindowState.Minimized
                End If
            End If
        End Sub

        Private Sub Header_MouseDown(sender As Object, e As MouseEventArgs) Handles pnlHeader.MouseDown
            If e.Button = MouseButtons.Left Then
                ReleaseCapture()
                SendMessage(Handle, WM_NCLBUTTONDOWN, New IntPtr(HT_CAPTION), IntPtr.Zero)
            End If
        End Sub

        Private Sub MainForm_Resize(sender As Object, e As EventArgs) Handles MyBase.Resize
            ' Buttons are now anchored; only handle minimize-to-tray logic
            If _minimizeToTray AndAlso Me.WindowState = FormWindowState.Minimized Then
                HideToTray()
            End If
        End Sub

        Private Sub MainForm_FormClosing(sender As Object, e As FormClosingEventArgs) Handles MyBase.FormClosing
            If _exitRequested Then Return
            If _minimizeToTray Then
                e.Cancel = True
                HideToTray()
                Return
            End If
            If _isBoostActive Then
                e.Cancel = True
                If Me.IsHandleCreated Then
                    BeginInvoke(CType(Async Sub() Await RequestExitAsync(), Action))
                Else
                    ' Handle not created yet, schedule for when it is
                    AddHandler Me.HandleCreated, Sub() BeginInvoke(CType(Async Sub() Await RequestExitAsync(), Action))
                End If
            End If
        End Sub

        Private Sub LoadSettings()
            Dim settings = AppSettingsStore.Load()
            If Not String.IsNullOrWhiteSpace(settings.DataDir) Then
                _zeroHook.SetDataDir(settings.DataDir)
            End If
            _minimizeToTray = settings.MinimizeToTray
            _startMinimized = settings.StartMinimized
            _guardIntervalMs = Math.Clamp(settings.GuardIntervalMs, 1000, 30000)
            _autoBoostPending = settings.AutoBoostOnGameLaunch
        End Sub

        ' Win32 for custom title bar drag
        <System.Runtime.InteropServices.DllImport("user32.dll")>
        Private Shared Function ReleaseCapture() As Boolean
        End Function

        <System.Runtime.InteropServices.DllImport("user32.dll")>
        Private Shared Function SendMessage(hWnd As IntPtr, Msg As Integer, wParam As IntPtr, lParam As IntPtr) As IntPtr
        End Function

        Private Const WM_NCLBUTTONDOWN As Integer = &HA1
        Private Const HT_CAPTION As Integer = 2

    End Class

End Namespace