Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports Microsoft.Win32
Imports System.Windows.Forms
Imports Jim_m_my.Core

Namespace Jim_m_my.UI.Modules

    ''' <summary>
    ''' Module for managing background processes, Windows services, startup entries, and scheduled tasks
    ''' to optimize gaming performance by disabling overlays and unnecessary background apps.
    ''' </summary>
    Public Class ModuleBackgroundAppManager
        Inherits UserControl

        Private ReadOnly _serviceMgr As ServiceManager
        Private ReadOnly _changeLog As ChangeLogManager
        Private ReadOnly _processProvider As IProcessProvider

        Private dgvServices As DataGridView
        Private dgvProcesses As DataGridView
        Private dgvStartup As DataGridView
        Private dgvTasks As DataGridView
        Private lstLog As ListBox
        Private btnOptimizeServices As ModernButton
        Private btnRestoreServices As ModernButton
        Private btnKillSelected As ModernButton
        Private btnRefresh As ModernButton
        Private pgbProgress As ProgressBar
        Private lblStatus As Label

        ' Process targets (overlay/background apps)
        Private ReadOnly _processTargets As New List(Of ProcessTarget) From {
            New ProcessTarget With {.Name = "GameBar", .DisplayName = "Xbox Game Bar", .Category = "Overlay", .Description = "Xbox Game Bar Overlay", .IsDefaultEnabled = True, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"GameBar"}},
            New ProcessTarget With {.Name = "GameBarFTServer", .DisplayName = "Game Bar Fullscreen Server", .Category = "Overlay", .Description = "Game Bar Fullscreen Dienst", .IsDefaultEnabled = True, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"GameBarFTServer"}},
            New ProcessTarget With {.Name = "XboxPcAppFT", .DisplayName = "Xbox PC App", .Category = "Overlay", .Description = "Xbox App Hintergrunddienst", .IsDefaultEnabled = True, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"XboxPcAppFT", "XboxPcApp"}},
            New ProcessTarget With {.Name = "RadeonSoftware", .DisplayName = "AMD Radeon Software", .Category = "Overlay", .Description = "AMD Overlay/Adrenalin (Vorsicht: Lüfterkurven!)", .IsDefaultEnabled = False, .RiskLevel = RiskLevel.Medium, .ExecutableNames = New List(Of String) From {"RadeonSoftware", "RadeonSettings"}},
            New ProcessTarget With {.Name = "AMDRSServ", .DisplayName = "AMD ReLive Service", .Category = "Overlay", .Description = "AMD Recording/Streaming Service", .IsDefaultEnabled = True, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"AMDRSServ"}},
            New ProcessTarget With {.Name = "amdow", .DisplayName = "AMD Overlay Wrapper", .Category = "Overlay", .Description = "AMD Overlay Wrapper", .IsDefaultEnabled = True, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"amdow"}},
            New ProcessTarget With {.Name = "NVIDIA Share", .DisplayName = "NVIDIA Share/ShadowPlay", .Category = "Overlay", .Description = "GeForce Experience Overlay", .IsDefaultEnabled = True, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"NVIDIA Share", "NVIDIA Share.exe"}},
            New ProcessTarget With {.Name = "nvcontainer", .DisplayName = "NVIDIA Container", .Category = "Background", .Description = "NVIDIA Telemetry Container", .IsDefaultEnabled = False, .RiskLevel = RiskLevel.Medium, .ExecutableNames = New List(Of String) From {"nvcontainer"}},
            New ProcessTarget With {.Name = "Overwolf", .DisplayName = "Overwolf Overlay", .Category = "Overlay", .Description = "Overwolf Overlay (hoher FPS-Verlust)", .IsDefaultEnabled = True, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"Overwolf", "OverwolfBrowser"}},
            New ProcessTarget With {.Name = "Discord", .DisplayName = "Discord", .Category = "Overlay", .Description = "Discord App & Overlay (Voice nutzen = auslassen)", .IsDefaultEnabled = False, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"Discord", "DiscordPTB", "DiscordCanary"}},
            New ProcessTarget With {.Name = "OneDrive", .DisplayName = "OneDrive Sync", .Category = "Background", .Description = "Microsoft OneDrive Synchronisation", .IsDefaultEnabled = True, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"OneDrive"}},
            New ProcessTarget With {.Name = "SearchIndexer", .DisplayName = "Windows Search Indexer", .Category = "Background", .Description = "Such-Indexierung (CPU/Disk)", .IsDefaultEnabled = True, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"SearchIndexer"}},
            New ProcessTarget With {.Name = "YourPhone", .DisplayName = "Smartphone Link", .Category = "Background", .Description = "Windows Smartphone-Verknüpfung", .IsDefaultEnabled = True, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"YourPhone", "PhoneExperienceHost"}},
            New ProcessTarget With {.Name = "Widgets", .DisplayName = "Windows Widgets", .Category = "Background", .Description = "Widgets Board", .IsDefaultEnabled = True, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"Widgets"}},
            New ProcessTarget With {.Name = "Teams", .DisplayName = "Microsoft Teams", .Category = "Background", .Description = "Teams Hintergrundprozess", .IsDefaultEnabled = True, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"Teams", "ms-teams"}},
            New ProcessTarget With {.Name = "msedgewebview2", .DisplayName = "Edge WebView2", .Category = "Background", .Description = "WebView2 Hintergrundprozesse", .IsDefaultEnabled = True, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"msedgewebview2"}},
            New ProcessTarget With {.Name = "SteamWebHelper", .DisplayName = "Steam Web Helper", .Category = "Background", .Description = "Steam Browser-Helper (startet sich neu)", .IsDefaultEnabled = False, .RiskLevel = RiskLevel.Low, .ExecutableNames = New List(Of String) From {"SteamWebHelper"}},
            New ProcessTarget With {.Name = "MSIAfterburner", .DisplayName = "MSI Afterburner", .Category = "Overlay", .Description = "Overlay/Monitoring (Vorsicht: Lüfter!)", .IsDefaultEnabled = False, .RiskLevel = RiskLevel.High, .ExecutableNames = New List(Of String) From {"MSIAfterburner", "RTSS"}},
            New ProcessTarget With {.Name = "RTSS", .DisplayName = "RivaTuner Statistics Server", .Category = "Overlay", .Description = "FPS Overlay", .IsDefaultEnabled = False, .RiskLevel = RiskLevel.Medium, .ExecutableNames = New List(Of String) From {"RTSS", "RivaTunerStatisticsServer"}}
        }

        ''' <summary>
        ''' Initializes a new instance of the <see cref="ModuleBackgroundAppManager"/> class.
        ''' </summary>
        ''' <param name="serviceMgr">The service manager for optimizing/restoring Windows services.</param>
        ''' <param name="changeLog">The change log manager for tracking changes.</param>
        ''' <param name="processProvider">The process provider for enumerating running processes.</param>
        Public Sub New(serviceMgr As ServiceManager, changeLog As ChangeLogManager, processProvider As IProcessProvider)
            _serviceMgr = serviceMgr
            _changeLog = changeLog
            _processProvider = processProvider
            InitializeComponent()
            LoadData()
        End Sub

        ''' <summary>
        ''' Initializes the UI components including header, tabbed grids, and footer log area.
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
                .Text = "📦 Hintergrund-App & Dienst Manager",
                .Font = ModernTheme.FontHeadingL,
                .ForeColor = ModernTheme.AccentPrimary
            }

            btnOptimizeServices = New ModernButton With {
                .Text = "⚡ DIENSTE OPTIMIEREN",
                .ButtonVariant = ModernTheme.ButtonVariant.Primary,
                .Size = New Size(180, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnOptimizeServices.Click, AddressOf BtnOptimizeServices_Click

            btnRestoreServices = New ModernButton With {
                .Text = "🔄 DIENSTE ZURÜCKSETZEN",
                .ButtonVariant = ModernTheme.ButtonVariant.Danger,
                .Size = New Size(180, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnRestoreServices.Click, AddressOf BtnRestoreServices_Click

            btnKillSelected = New ModernButton With {
                .Text = "💀 AUSGEWÄHLTE BEENDEN",
                .ButtonVariant = ModernTheme.ButtonVariant.Danger,
                .Size = New Size(180, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnKillSelected.Click, AddressOf BtnKillSelected_Click

            btnRefresh = New ModernButton With {
                .Text = "🔄 AKTUALISIEREN",
                .ButtonVariant = ModernTheme.ButtonVariant.Ghost,
                .Size = New Size(150, 36),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontCaption
            }
            AddHandler btnRefresh.Click, AddressOf BtnRefresh_Click

            Dim pnlHeader = ModernTheme.CreateModuleHeader(lblTitle,
                New Control() {btnOptimizeServices, btnRestoreServices, btnKillSelected, btnRefresh})
            pnlMain.Controls.Add(pnlHeader, 0, 0)

            ' Tabs
            Dim tabControl As New TabControl With {
                .Dock = DockStyle.Fill,
                .Font = ModernTheme.FontBodyM,
                .DrawMode = TabDrawMode.OwnerDrawFixed,
                .ItemSize = New Size(160, 36)
            }
            ModernTheme.StyleTabControl(tabControl)

            ' Tab 1: Prozesse
            Dim tabProcesses = New TabPage("Prozesse & Overlays")
            tabProcesses.BackColor = ModernTheme.BgSecondary
            dgvProcesses = CreateDataGridView()
            dgvProcesses.Dock = DockStyle.Fill
            dgvProcesses.Columns.AddRange({
                New DataGridViewCheckBoxColumn With {.Name = "Select", .HeaderText = "☑", .Width = 40},
                New DataGridViewTextBoxColumn With {.Name = "DisplayName", .HeaderText = "Name", .Width = 220, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Category", .HeaderText = "Kategorie", .Width = 100, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Description", .HeaderText = "Beschreibung", .AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Risk", .HeaderText = "Risiko", .Width = 80, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Status", .HeaderText = "Status", .Width = 120, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "PIDs", .HeaderText = "PIDs", .Width = 150, .ReadOnly = True}
            })
            tabProcesses.Controls.Add(dgvProcesses)
            tabControl.TabPages.Add(tabProcesses)

            ' Tab 2: Dienste
            Dim tabServices = New TabPage("Windows Dienste")
            tabServices.BackColor = ModernTheme.BgSecondary
            dgvServices = CreateDataGridView()
            dgvServices.Dock = DockStyle.Fill
            dgvServices.Columns.AddRange({
                New DataGridViewCheckBoxColumn With {.Name = "Select", .HeaderText = "☑", .Width = 40},
                New DataGridViewTextBoxColumn With {.Name = "DisplayName", .HeaderText = "Anzeigename", .Width = 250, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Name", .HeaderText = "Dienstname", .Width = 180, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Category", .HeaderText = "Kategorie", .Width = 120, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "CurrentStartup", .HeaderText = "Akt. Startup", .Width = 100, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "TargetStartup", .HeaderText = "Ziel Startup", .Width = 100, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Status", .HeaderText = "Status", .Width = 100, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Optimized", .HeaderText = "Optimiert", .Width = 80, .ReadOnly = True}
            })
            tabServices.Controls.Add(dgvServices)
            tabControl.TabPages.Add(tabServices)

            ' Tab 3: Autostart
            Dim tabStartup = New TabPage("Autostart Einträge")
            tabStartup.BackColor = ModernTheme.BgSecondary
            dgvStartup = CreateDataGridView()
            dgvStartup.Dock = DockStyle.Fill
            dgvStartup.Columns.AddRange({
                New DataGridViewCheckBoxColumn With {.Name = "Select", .HeaderText = "☑", .Width = 40},
                New DataGridViewTextBoxColumn With {.Name = "Name", .HeaderText = "Name", .Width = 250, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Path", .HeaderText = "Pfad / Befehl", .AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Location", .HeaderText = "Ort", .Width = 200, .ReadOnly = True}
            })
            tabStartup.Controls.Add(dgvStartup)
            tabControl.TabPages.Add(tabStartup)

            ' Tab 4: Geplante Tasks
            Dim tabTasks = New TabPage("Geplante Tasks")
            tabTasks.BackColor = ModernTheme.BgSecondary
            dgvTasks = CreateDataGridView()
            dgvTasks.Dock = DockStyle.Fill
            dgvTasks.Columns.AddRange({
                New DataGridViewCheckBoxColumn With {.Name = "Select", .HeaderText = "☑", .Width = 40},
                New DataGridViewTextBoxColumn With {.Name = "Name", .HeaderText = "Task Name", .Width = 300, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Path", .HeaderText = "Pfad", .AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "State", .HeaderText = "Status", .Width = 100, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Triggers", .HeaderText = "Trigger", .Width = 150, .ReadOnly = True}
            })
            tabTasks.Controls.Add(dgvTasks)

            ' Task Action Buttons
            Dim pnlTaskActions As New FlowLayoutPanel With {
                .Dock = DockStyle.Bottom,
                .Height = 40,
                .Padding = New Padding(ModernTheme.Space2, ModernTheme.Space2, ModernTheme.Space2, ModernTheme.Space2),
                .BackColor = ModernTheme.BgTertiary,
                .FlowDirection = FlowDirection.LeftToRight
            }
            Dim btnEnableTask = New ModernButton With {
                .Text = "▶ AKTIVIEREN",
                .ButtonVariant = ModernTheme.ButtonVariant.Secondary,
                .Size = New Size(140, 32),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontBodyS
            }
            AddHandler btnEnableTask.Click, AddressOf BtnEnableTask_Click

            Dim btnDisableTask = New ModernButton With {
                .Text = "⏸ DEAKTIVIEREN",
                .ButtonVariant = ModernTheme.ButtonVariant.Danger,
                .Size = New Size(140, 32),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontBodyS
            }
            AddHandler btnDisableTask.Click, AddressOf BtnDisableTask_Click
            pnlTaskActions.Controls.AddRange({btnEnableTask, btnDisableTask})
            tabTasks.Controls.Add(pnlTaskActions)

            tabControl.TabPages.Add(tabTasks)

            pnlMain.Controls.Add(tabControl, 0, 1)

            ' Footer Log
            Dim pnlFooter As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(0, ModernTheme.Space3, 0, 0)}
            Dim lblLogTitle As New Label With {
                .Text = "📋 Log",
                .Font = ModernTheme.FontHeadingM,
                .ForeColor = ModernTheme.AccentPrimary,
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
            ModernTheme.StyleListBox(lstLog)

            pgbProgress = New ProgressBar With {
                .Location = New Point(0, pnlFooter.Height - 30),
                .Size = New Size(300, 6),
                .Style = ProgressBarStyle.Continuous,
                .ForeColor = ModernTheme.AccentPrimary,
                .BackColor = ModernTheme.BgTertiary,
                .Visible = False,
                .Anchor = AnchorStyles.Bottom Or AnchorStyles.Left
            }
            ModernTheme.StyleProgressBar(pgbProgress, ModernTheme.AccentPrimary)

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
        ''' Creates a styled DataGridView for displaying processes, services, startup entries, or tasks.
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

        Private Sub TabControl_DrawItem(sender As Object, e As DrawItemEventArgs)
            Dim tabControl = DirectCast(sender, TabControl)
            Dim tabPage = tabControl.TabPages(e.Index)
            Dim rect = tabControl.GetTabRect(e.Index)
            Dim selected = (e.State And DrawItemState.Selected) = DrawItemState.Selected
            Dim backColor = If(selected, Color.FromArgb(0, 170, 90), Color.FromArgb(30, 30, 38))
            Dim textColor = If(selected, Color.White, Color.Silver)
            Using brush As New SolidBrush(backColor) : e.Graphics.FillRectangle(brush, rect) : End Using
            Using brush As New SolidBrush(textColor)
                Dim sf As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center}
                e.Graphics.DrawString(tabPage.Text, tabControl.Font, brush, rect, sf)
            End Using
        End Sub

        Private Async Sub LoadData()
            Await RefreshProcessesAsync()
            Await RefreshServicesAsync()
            Await RefreshStartupAsync()
            Await RefreshTasksAsync()
        End Sub

        Private Async Function RefreshProcessesAsync() As Task
            Dim snapshot = Await Task.Run(Function()
                                               Dim found As New List(Of Tuple(Of ProcessTarget, Boolean, String))
                                               For Each target In _processTargets
                                                   Dim pids As New List(Of Integer)
                                                   For Each exeName In target.ExecutableNames
                                                       Try
                                                           For Each p In _processProvider.GetProcessesByName(exeName)
                                                               pids.Add(p.Id)
                                                               p.Dispose()
                                                           Next
                                                       Catch
                                                       End Try
                                                   Next
                                                   found.Add(New Tuple(Of ProcessTarget, Boolean, String)(target, pids.Count > 0, String.Join(", ", pids)))
                                               Next
                                               Return found
                                           End Function)

            Me.Invoke(Sub()
                          dgvProcesses.Rows.Clear()
                          For Each item In snapshot
                              Dim target = item.Item1
                              Dim running = item.Item2
                              Dim riskColor As Color
                              Select Case target.RiskLevel
                                  Case RiskLevel.Low : riskColor = Color.LimeGreen
                                  Case RiskLevel.Medium : riskColor = Color.Orange
                                  Case RiskLevel.High : riskColor = Color.Red
                                  Case Else : riskColor = Color.Gray
                              End Select
                              Dim rowIdx = dgvProcesses.Rows.Add(target.IsDefaultEnabled, target.DisplayName, target.Category,
                                                                 target.Description, target.RiskLevel.ToString(),
                                                                 If(running, "Läuft", "Gestoppt"), item.Item3)
                              dgvProcesses.Rows(rowIdx).Cells("Risk").Style.ForeColor = riskColor
                              dgvProcesses.Rows(rowIdx).Cells("Status").Style.ForeColor = If(running, Color.Orange, Color.LimeGreen)
                          Next
                      End Sub)
        End Function

        Private Async Function RefreshServicesAsync() As Task
            Dim status = Await Task.Run(Function() _serviceMgr.GetStatus())
            Me.Invoke(Sub()
                          dgvServices.Rows.Clear()
                          For Each svc In status.Values
                              Dim rowIdx = dgvServices.Rows.Add(True, svc.DisplayName, svc.Name, "Performance",
                                                                  svc.StartupType.ToString(), svc.TargetStartup.ToString(),
                                                                  svc.Status.ToString(), If(svc.IsOptimized, "✓", "✗"))
                              dgvServices.Rows(rowIdx).Cells("Optimized").Style.ForeColor = If(svc.IsOptimized, Color.LimeGreen, Color.Orange)
                          Next
                      End Sub)
        End Function

        Private Async Function RefreshStartupAsync() As Task
            Dim entries = Await Task.Run(Function()
                                             Dim found As New List(Of Tuple(Of String, String, String))
                                             Try
                                                 Using key = Registry.CurrentUser.OpenSubKey("SOFTWARE\Microsoft\Windows\CurrentVersion\Run", False)
                                                     If key IsNot Nothing Then
                                                         For Each valueName In key.GetValueNames()
                                                             found.Add(New Tuple(Of String, String, String)(valueName, If(key.GetValue(valueName)?.ToString(), ""), "HKCU\Run"))
                                                         Next
                                                     End If
                                                 End Using
                                                 Using key = Registry.LocalMachine.OpenSubKey("SOFTWARE\Microsoft\Windows\CurrentVersion\Run", False)
                                                     If key IsNot Nothing Then
                                                         For Each valueName In key.GetValueNames()
                                                             found.Add(New Tuple(Of String, String, String)(valueName, If(key.GetValue(valueName)?.ToString(), ""), "HKLM\Run"))
                                                         Next
                                                     End If
                                                 End Using
                                             Catch
                                             End Try
                                             Return found
                                         End Function)

            Me.Invoke(Sub()
                          dgvStartup.Rows.Clear()
                          For Each entry In entries
                              dgvStartup.Rows.Add(False, entry.Item1, entry.Item2, entry.Item3)
                          Next
                      End Sub)
        End Function

        Private Async Function RefreshTasksAsync() As Task
            Dim rows As List(Of String()) = Nothing
            Try
                rows = Await Task.Run(Function() QueryScheduledTasks())
            Catch ex As Exception
                AddLog($"[Tasks] ✗ Abfrage fehlgeschlagen: {ex.Message}", LogLevel.Warning)
            End Try

            Me.Invoke(Sub()
                          dgvTasks.Rows.Clear()
                          If rows Is Nothing Then Return
                          For Each row In rows
                              dgvTasks.Rows.Add(False, row(0), row(1), row(2), row(3))
                          Next
                      End Sub)
        End Function

        ''' <summary>Reads real scheduled tasks via schtasks CSV. schtasks returns exit code 1 on some systems even on success, so the exit code is not used.</summary>
        Private Shared Function QueryScheduledTasks() As List(Of String())
            Dim tasks As New List(Of String())
            Dim psi As New ProcessStartInfo(IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe"), "/query /fo CSV /nh") With {
                .CreateNoWindow = True,
                .UseShellExecute = False,
                .RedirectStandardOutput = True,
                .RedirectStandardError = True
            }
            Using proc = Process.Start(psi)
                Dim output = proc.StandardOutput.ReadToEnd()
                proc.WaitForExit(15000)
                For Each rawLine In output.Split({vbCrLf, vbLf}, StringSplitOptions.RemoveEmptyEntries)
                    Dim fields = ParseCsvLine(rawLine)
                    If fields.Count < 3 Then Continue For
                    Dim fullName = fields(0).Trim()
                    If String.IsNullOrWhiteSpace(fullName) OrElse fullName.Equals("TaskName", StringComparison.OrdinalIgnoreCase) Then Continue For
                    Dim path = ""
                    Dim cut = fullName.LastIndexOf("\"c)
                    If cut > 0 Then path = fullName.Substring(0, cut)
                    tasks.Add(New String() {fullName, path, fields(2).Trim(), fields(1).Trim()})
                Next
            End Using
            Return tasks.OrderBy(Function(t) t(0), StringComparer.CurrentCultureIgnoreCase).ToList()
        End Function

        Private Shared Function ParseCsvLine(line As String) As List(Of String)
            Dim fields As New List(Of String)
            Dim sb As New System.Text.StringBuilder()
            Dim inQuotes = False
            Dim i = 0
            While i < line.Length
                Dim c = line(i)
                If c = """"c Then
                    If inQuotes AndAlso i + 1 < line.Length AndAlso line(i + 1) = """"c Then
                        sb.Append(""""c)
                        i += 1
                    Else
                        inQuotes = Not inQuotes
                    End If
                ElseIf c = ","c AndAlso Not inQuotes Then
                    fields.Add(sb.ToString())
                    sb.Clear()
                Else
                    sb.Append(c)
                End If
                i += 1
            End While
            fields.Add(sb.ToString())
            Return fields
        End Function

        Private Async Sub BtnOptimizeServices_Click(sender As Object, e As EventArgs)
            btnOptimizeServices.Enabled = False
            pgbProgress.Visible = True
            pgbProgress.Style = ProgressBarStyle.Marquee
            SetStatus("Optimieren Dienste...", True)

            Dim result = Await _serviceMgr.OptimizeAsync()
            pgbProgress.Visible = False
            pgbProgress.Style = ProgressBarStyle.Continuous
            btnOptimizeServices.Enabled = True

            If result.Success Then
                AddLog($"[Services] ✓ {result.Stopped.Count} gestoppt, {result.Changed.Count} Startup geändert")
                _changeLog.LogChange(New ChangeLogEntry With {.ModuleName = "Services", .Action = ChangeAction.ServiceStopped, .Target = String.Join(", ", result.Stopped), .CanUndo = True})
            Else
                For Each errorPair In result.Errors
                    AddLog($"[Services] ✗ {errorPair.Key}: {errorPair.Value}", LogLevel.Warning)
                Next
            End If
            Await RefreshServicesAsync()
            SetStatus("Fertig", False)
        End Sub

        Private Async Sub BtnRestoreServices_Click(sender As Object, e As EventArgs)
            btnRestoreServices.Enabled = False
            pgbProgress.Visible = True
            pgbProgress.Style = ProgressBarStyle.Marquee
            SetStatus("Stelle Dienste wieder her...", True)

            Dim result = Await _serviceMgr.RestoreAsync()
            pgbProgress.Visible = False
            pgbProgress.Style = ProgressBarStyle.Continuous
            btnRestoreServices.Enabled = True

            If result.Success Then
                AddLog($"[Services] ✓ {result.Started.Count} gestartet, {result.Changed.Count} Startup wiederhergestellt")
            Else
                For Each errorPair In result.Errors
                    AddLog($"[Services] ✗ {errorPair.Key}: {errorPair.Value}", LogLevel.Warning)
                Next
            End If
            Await RefreshServicesAsync()
            SetStatus("Fertig", False)
        End Sub

        Private Async Sub BtnKillSelected_Click(sender As Object, e As EventArgs)
            Dim killed As New List(Of String)
            For Each row As DataGridViewRow In dgvProcesses.SelectedRows
                Dim displayName = row.Cells("DisplayName").Value.ToString()
                Dim target = _processTargets.FirstOrDefault(Function(t) t.DisplayName = displayName)
                If target Is Nothing Then Continue For

                For Each exeName In target.ExecutableNames
                    Try
                        Dim procs = _processProvider.GetProcessesByName(exeName)
                        For Each p In procs
                            p.Kill()
                            p.WaitForExit(500)
                            killed.Add($"{displayName} (PID: {p.Id})")
                        Next
                    Catch ex As Exception
                        AddLog($"[Kill] ✗ {displayName}: {ex.Message}", LogLevel.Warning)
                    End Try
                Next
            Next
            If killed.Count > 0 Then
                AddLog($"[Kill] ✓ Beendet: {String.Join(", ", killed)}")
                _changeLog.LogChange(New ChangeLogEntry With {.ModuleName = "Processes", .Action = ChangeAction.ProcessKilled, .Target = String.Join(", ", killed), .CanUndo = False})
            End If
            Await RefreshProcessesAsync()
        End Sub

        Private Async Function EnableDisableTask(taskName As String, enable As Boolean) As Task
            If String.IsNullOrWhiteSpace(taskName) Then Return
            Try
                Dim psi As New ProcessStartInfo(IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe")) With {
                    .CreateNoWindow = True,
                    .UseShellExecute = False,
                    .RedirectStandardOutput = True,
                    .RedirectStandardError = True
                }
                psi.ArgumentList.Add("/change")
                psi.ArgumentList.Add("/tn")
                psi.ArgumentList.Add(taskName)
                psi.ArgumentList.Add(If(enable, "/enable", "/disable"))

                Using proc = Process.Start(psi)
                    Dim output = Await proc.StandardOutput.ReadToEndAsync()
                    Dim errors = Await proc.StandardError.ReadToEndAsync()
                    Await proc.WaitForExitAsync()
                    If proc.ExitCode = 0 Then
                        AddLog($"[Tasks] ✓ Task {(If(enable, "aktiviert", "deaktiviert"))}: {taskName}")
                        _changeLog.LogChange(New ChangeLogEntry With {
                            .ModuleName = "ScheduledTasks",
                            .Action = If(enable, ChangeAction.ServiceStarted, ChangeAction.ServiceStopped),
                            .Target = taskName,
                            .Detail = If(enable, "Task aktiviert", "Task deaktiviert"),
                            .CanUndo = True
                        })
                    Else
                        AddLog($"[Tasks] ✗ {(If(enable, "Aktivieren", "Deaktivieren"))} fehlgeschlagen: {taskName} - {errors}", LogLevel.Warning)
                    End If
                End Using
            Catch ex As Exception
                AddLog($"[Tasks] ✗ Fehler: {ex.Message}", LogLevel.Error)
            End Try
            Await RefreshTasksAsync()
        End Function

        Private Async Sub BtnEnableTask_Click(sender As Object, e As EventArgs)
            If dgvTasks.SelectedRows.Count = 0 Then
                MessageBox.Show("Bitte wählen Sie einen Task aus.", "Geplante Tasks", MessageBoxButtons.OK, MessageBoxIcon.Information)
                Return
            End If
            For Each row As DataGridViewRow In dgvTasks.SelectedRows
                Dim taskName = row.Cells("Name").Value?.ToString()
                If Not String.IsNullOrWhiteSpace(taskName) Then
                    Await EnableDisableTask(taskName, True)
                End If
            Next
        End Sub

        Private Async Sub BtnDisableTask_Click(sender As Object, e As EventArgs)
            If dgvTasks.SelectedRows.Count = 0 Then
                MessageBox.Show("Bitte wählen Sie einen Task aus.", "Geplante Tasks", MessageBoxButtons.OK, MessageBoxIcon.Information)
                Return
            End If
            For Each row As DataGridViewRow In dgvTasks.SelectedRows
                Dim taskName = row.Cells("Name").Value?.ToString()
                If Not String.IsNullOrWhiteSpace(taskName) Then
                    Await EnableDisableTask(taskName, False)
                End If
            Next
        End Sub

        Private Sub BtnRefresh_Click(sender As Object, e As EventArgs)
            LoadData()
        End Sub

        Private Sub SetStatus(text As String, loading As Boolean)
            Me.Invoke(Sub()
                          lblStatus.Text = text
                          pgbProgress.Visible = loading
                          If loading Then pgbProgress.Style = ProgressBarStyle.Marquee
                      End Sub)
        End Sub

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