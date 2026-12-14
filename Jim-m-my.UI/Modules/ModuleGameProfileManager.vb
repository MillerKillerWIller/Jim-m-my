Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO
Imports System.ServiceProcess
Imports System.Windows.Forms
Imports Microsoft.Win32
Imports Jim_m_my.Core

Namespace Jim_m_my.UI.Modules

    ''' <summary>Game profile management module - create, edit, apply, and detect game profiles.</summary>
    Public Class ModuleGameProfileManager
        Inherits UserControl

        Private ReadOnly _profileMgr As GameProfileManager
        Private ReadOnly _changeLog As ChangeLogManager
        Private ReadOnly _zeroHook As ZeroHookService
        Private ReadOnly _serviceMgr As ServiceManager
        Private ReadOnly _registryMgr As RegistryTweakManager
        Private ReadOnly _powerPlanMgr As PowerPlanManager
        Private ReadOnly _timerMgr As TimerResolutionManager
        Private ReadOnly _rgbMgr As RGBManager
        Private ReadOnly _upscaleMgr As New UpscalingManager(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) & "\Jim-m-my\")
        Private ReadOnly _processProvider As IProcessProvider

        Private dgvProfiles As DataGridView
        Private lstLog As ListBox
        Private btnNewProfile As Button
        Private btnEditProfile As Button
        Private btnDeleteProfile As Button
        Private btnDuplicateProfile As Button
        Private btnApplyProfile As Button
        Private btnDetectGame As Button
        Private pgbProgress As ProgressBar
        Private lblStatus As Label

        ''' <summary>Initializes a new instance with all required services.</summary>
        Public Sub New(profileMgr As GameProfileManager, changeLog As ChangeLogManager,
                       zeroHook As ZeroHookService, serviceMgr As ServiceManager,
                       registryMgr As RegistryTweakManager, powerPlanMgr As PowerPlanManager,
                       timerMgr As TimerResolutionManager, rgbMgr As RGBManager,
                       processProvider As IProcessProvider)
            _profileMgr = profileMgr
            _changeLog = changeLog
            _zeroHook = zeroHook
            _serviceMgr = serviceMgr
            _registryMgr = registryMgr
            _powerPlanMgr = powerPlanMgr
            _timerMgr = timerMgr
            _rgbMgr = rgbMgr
            _processProvider = processProvider
            InitializeComponent()
            LoadProfiles()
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
            pnlMain.RowStyles.Add(New RowStyle(SizeType.Absolute, 60))
            pnlMain.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
            pnlMain.RowStyles.Add(New RowStyle(SizeType.Absolute, 160))

            ' Header - use FlowLayoutPanel for responsive buttons
            Dim pnlHeader As New Panel With {.Dock = DockStyle.Fill}
            Dim lblTitle As New Label With {
                .Text = "🎮 Spiel-Profil Manager",
                .Font = New Font("Segoe UI", 12, FontStyle.Bold),
                .ForeColor = Color.FromArgb(180, 100, 255),
                .AutoSize = False,
                .Dock = DockStyle.Fill,
                .AutoEllipsis = True,
                .TextAlign = ContentAlignment.MiddleLeft
            }

            ' Button panel - right aligned
            Dim pnlButtons As New FlowLayoutPanel With {
                .Dock = DockStyle.Right,
                .AutoSize = True,
                .FlowDirection = FlowDirection.LeftToRight,
                .WrapContents = False,
                .Padding = New Padding(12, 10, 0, 0),
                .BackColor = Color.Transparent
            }

            btnNewProfile = CreateActionButton("➕ NEUES PROFIL", Color.FromArgb(0, 170, 90), AddressOf BtnNewProfile_Click)
            btnEditProfile = CreateActionButton("✏ BEARBEITEN", Color.FromArgb(0, 150, 200), AddressOf BtnEditProfile_Click)
            btnDuplicateProfile = CreateActionButton("📋 DUPLIKAT", Color.FromArgb(100, 100, 180), AddressOf BtnDuplicateProfile_Click)
            btnDeleteProfile = CreateActionButton("🗑 LÖSCHEN", Color.FromArgb(180, 70, 70), AddressOf BtnDeleteProfile_Click)
            btnApplyProfile = CreateActionButton("⚡ ANWENDEN", Color.FromArgb(200, 120, 0), AddressOf BtnApplyProfile_Click)
            btnDetectGame = CreateActionButton("🔍 SPIEL ERKENNEN", Color.FromArgb(60, 40, 80), AddressOf BtnDetectGame_Click)
            btnDetectGame.ForeColor = Color.FromArgb(200, 150, 255)

            pnlButtons.Controls.AddRange({btnNewProfile, btnEditProfile, btnDuplicateProfile, btnDeleteProfile, btnApplyProfile, btnDetectGame})

            pnlHeader.Controls.Add(lblTitle)
            pnlHeader.Controls.Add(pnlButtons)
            pnlMain.Controls.Add(pnlHeader, 0, 0)

            ' Profiles Grid
            dgvProfiles = CreateDataGridView()
            dgvProfiles.Dock = DockStyle.Fill
            dgvProfiles.Columns.AddRange({
                New DataGridViewCheckBoxColumn With {.Name = "Select", .HeaderText = "☑", .Width = 40},
                New DataGridViewTextBoxColumn With {.Name = "Name", .HeaderText = "Profilname", .Width = 200, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Executables", .HeaderText = "Executables", .Width = 250, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "PowerPlan", .HeaderText = "Energieplan", .Width = 150, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Priority", .HeaderText = "Priorität", .Width = 100, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "ZeroHook", .HeaderText = "ZeroHook", .Width = 80, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Timer", .HeaderText = "1ms Timer", .Width = 80, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "RGB", .HeaderText = "RGB Stop", .Width = 80, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "UseCount", .HeaderText = "Verwendet", .Width = 80, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "LastUsed", .HeaderText = "Zuletzt", .Width = 140, .ReadOnly = True}
            })
            pnlMain.Controls.Add(dgvProfiles, 0, 1)

            ' Footer Log
            Dim pnlFooter As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(0, 10, 0, 0)}
            Dim lblLogTitle As New Label With {
                .Text = "📋 Profil Log",
                .Font = New Font("Segoe UI", 10, FontStyle.Bold),
                .ForeColor = Color.FromArgb(180, 100, 255),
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
                .ForeColor = Color.FromArgb(180, 100, 255),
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

        Private Function CreateActionButton(text As String, color As Color, handler As EventHandler) As Button
            Dim btn = New Button With {
                .Text = text,
                .Size = New Size(120, 36),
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
                    .SelectionBackColor = Color.FromArgb(180, 100, 255)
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

        ''' <summary>Loads all profiles into the DataGridView.</summary>
        Private Sub LoadProfiles()
            dgvProfiles.Rows.Clear()
            For Each profile In _profileMgr.Profiles.Values
                Dim execs = String.Join(", ", profile.ExecutableNames)
                Dim powerPlanName = GetPowerPlanName(profile.PowerPlanGuid)
                Dim rowIdx = dgvProfiles.Rows.Add(False, profile.Name, execs, powerPlanName,
                                                  profile.PriorityClass.ToString(),
                                                  If(profile.EnableZeroHook, "✓", "✗"),
                                                  If(profile.EnableTimerResolution, "✓", "✗"),
                                                  If(profile.RGBEnabled, "✓", "✗"),
                                                  profile.UseCount.ToString(),
                                                  If(profile.LastUsed = DateTime.MinValue, "Nie", profile.LastUsed.ToString("dd.MM.yyyy HH:mm")))
                dgvProfiles.Rows(rowIdx).Tag = profile.Id
            Next
        End Sub

        ''' <summary>Converts a power plan GUID to display name.</summary>
        Private Function GetPowerPlanName(guid As String) As String
            Select Case guid.ToLower()
                Case "e9a42b02-d5df-448d-aa00-03f14749eb61" : Return "Ultimate Performance"
                Case "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c" : Return "High Performance"
                Case "381b4222-f694-41f0-9685-ff5bb260df2e" : Return "Balanced"
                Case "a1841308-3541-4fab-bc81-f71556f20b4a" : Return "Power Saver"
                Case Else : Return "Custom"
            End Select
        End Function

        ''' <summary>Creates a new profile via dialog.</summary>
        Private Sub BtnNewProfile_Click(sender As Object, e As EventArgs)
            Using dlg As New ProfileEditorDialog(_serviceMgr, _profileMgr)
                If dlg.ShowDialog(Me) = DialogResult.OK Then
                    Dim profile = dlg.GetProfile()
                    If _profileMgr.CreateProfile(profile) Then
                        AddLog($"[Profil] ✓ Erstellt: {profile.Name}")
                        LoadProfiles()
                    Else
                        AddLog($"[Profil] ✗ Erstellung fehlgeschlagen", LogLevel.Error)
                    End If
                End If
            End Using
        End Sub

        ''' <summary>Edits the selected profile via dialog.</summary>
        Private Sub BtnEditProfile_Click(sender As Object, e As EventArgs)
            If dgvProfiles.SelectedRows.Count = 0 Then Return
            Dim profileId = dgvProfiles.SelectedRows(0).Tag.ToString()
            Dim profile = _profileMgr.Profiles(profileId)

            Using dlg As New ProfileEditorDialog(_serviceMgr, _profileMgr, profile)
                If dlg.ShowDialog(Me) = DialogResult.OK Then
                    Dim updated = dlg.GetProfile()
                    updated.Id = profileId
                    updated.CreatedAt = profile.CreatedAt
                    updated.UseCount = profile.UseCount
                    updated.LastUsed = profile.LastUsed
                    If _profileMgr.UpdateProfile(updated) Then
                        AddLog($"[Profil] ✓ Aktualisiert: {updated.Name}")
                        LoadProfiles()
                    Else
                        AddLog($"[Profil] ✗ Aktualisierung fehlgeschlagen", LogLevel.Error)
                    End If
                End If
            End Using
        End Sub

        ''' <summary>Duplicates the selected profile.</summary>
        Private Sub BtnDuplicateProfile_Click(sender As Object, e As EventArgs)
            If dgvProfiles.SelectedRows.Count = 0 Then Return
            Dim profileId = dgvProfiles.SelectedRows(0).Tag.ToString()
            Dim profile = _profileMgr.Profiles(profileId)

            ' Deep clone via JSON to preserve all fields (Upscaling, RGBEnabled, tab flags, etc.)
            Dim json = Newtonsoft.Json.JsonConvert.SerializeObject(profile, Newtonsoft.Json.Formatting.None,
                New Newtonsoft.Json.JsonSerializerSettings With {.TypeNameHandling = Newtonsoft.Json.TypeNameHandling.Auto})
            Dim newProfile = Newtonsoft.Json.JsonConvert.DeserializeObject(Of GameProfile)(json,
                New Newtonsoft.Json.JsonSerializerSettings With {.TypeNameHandling = Newtonsoft.Json.TypeNameHandling.Auto})
            newProfile.Name = profile.Name & " (Kopie)"
            newProfile.UseCount = 0
            newProfile.LastUsed = DateTime.MinValue
            ' CreateProfile will assign new Id and CreatedAt

            If _profileMgr.CreateProfile(newProfile) Then
                AddLog($"[Profil] ✓ Dupliziert: {newProfile.Name}")
                LoadProfiles()
            End If
        End Sub

        ''' <summary>Deletes the selected profile after confirmation.</summary>
        Private Sub BtnDeleteProfile_Click(sender As Object, e As EventArgs)
            If dgvProfiles.SelectedRows.Count = 0 Then Return
            Dim profileId = dgvProfiles.SelectedRows(0).Tag.ToString()
            Dim profileName = _profileMgr.Profiles(profileId).Name

            If MessageBox.Show($"Profil '{profileName}' wirklich löschen?", "Bestätigen", MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Return

            If _profileMgr.DeleteProfile(profileId) Then
                AddLog($"[Profil] ✓ Gelöscht: {profileName}")
                LoadProfiles()
            End If
        End Sub

        ''' <summary>Applies the selected profile (power plan, ZeroHook, timer, RGB, services, registry, priority, affinity).</summary>
        Private Async Sub BtnApplyProfile_Click(sender As Object, e As EventArgs)
            If dgvProfiles.SelectedRows.Count = 0 Then Return
            Dim profileId = dgvProfiles.SelectedRows(0).Tag.ToString()
            Dim profile = _profileMgr.Profiles(profileId)

            btnApplyProfile.Enabled = False
            pgbProgress.Visible = True
            pgbProgress.Style = ProgressBarStyle.Marquee
            SetStatus($"Wende Profil an: {profile.Name}...", True)

            Try
                Dim profileTag = $"Game Profile: {profile.Name}"

                ' Find game process once for both general settings and upscaling
                Dim gameProcess = FindGameProcess(profile)
                Dim gamePid = If(gameProcess IsNot Nothing, gameProcess.Id, 0)

                ' Apply general settings (power plan, ZeroHook, timer, RGB, priority, affinity)
                If profile.ApplyGeneralSettings Then
                    ' Apply power plan (remember the real previous plan for undo)
                    If Not String.IsNullOrWhiteSpace(profile.PowerPlanGuid) Then
                        Dim previousPlan = _powerPlanMgr.GetCurrentPlan()
                        Dim powerOk = Await _powerPlanMgr.SetPlanAsync(profile.PowerPlanGuid)
                        _changeLog.LogChange(profileTag, ChangeAction.PowerPlanChanged, "Power Plan", previousPlan, profile.PowerPlanGuid, powerOk)
                        AddLog($"[Profil] ⚡ Energieplan: {GetPowerPlanName(profile.PowerPlanGuid)} - {If(powerOk, "OK", "Fehlgeschlagen")}")
                    End If

                    ' Apply ZeroHook
                    If profile.EnableZeroHook AndAlso _zeroHook.IsAvailable Then
                        Dim zhResult = Await _zeroHook.ApplyBlockAsync()
                        _changeLog.LogChange(profileTag, ChangeAction.Blocked, "ZeroHook", "Disabled", "Enabled", zhResult.Success, zhResult.Output)
                        AddLog($"[Profil] 🛡 ZeroHook DLL-Block - {If(zhResult.Success, $"OK ({zhResult.BlockedCount} blockiert)", "Fehlgeschlagen")}")
                    End If

                    ' Apply Timer Resolution
                    If profile.EnableTimerResolution Then
                        Dim previousResolution = _timerMgr.GetCurrentResolution().ToString("0.0")
                        Dim timerOk = Await _timerMgr.SetResolutionAsync(True)
                        _changeLog.LogChange(profileTag, ChangeAction.TimerResolutionChanged, "Timer", previousResolution, "1.0", timerOk)
                        AddLog($"[Profil] ⏱ Timer 1ms - {If(timerOk, "OK", "Fehlgeschlagen")}")
                    End If

                    ' Apply RGB management (stop RGB processes)
                    If profile.RGBEnabled Then
                        Dim rgbResult = Await _rgbMgr.StopRGBAsync()
                        _changeLog.LogChange(profileTag, ChangeAction.RGBStopped, "RGB", "Running", "Stopped", rgbResult.Success, $"{rgbResult.Stopped.Count} processes stopped")
                        AddLog($"[Profil] 💡 RGB-Software gestoppt - {rgbResult.Stopped.Count} Prozesse")
                    End If

                    ' Apply priority and affinity to the running game process (if any)
                    If gameProcess IsNot Nothing Then
                        Using gameProcess
                            Try
                                Dim previousPriority = gameProcess.PriorityClass.ToString()
                                gameProcess.PriorityClass = profile.PriorityClass
                                _changeLog.LogChange(profileTag, ChangeAction.ProcessPriorityChanged,
                                                     gameProcess.ProcessName, previousPriority,
                                                     profile.PriorityClass.ToString(), True,
                                                     "Gilt bis zum Beenden des Spiels", False)
                                AddLog($"[Profil] ⚙ Priorität: {profile.PriorityClass}")
                            Catch ex As Exception
                                AddLog($"[Profil] ⚠ Priorität konnte nicht gesetzt werden: {ex.Message}", LogLevel.Warning)
                            End Try

                            If profile.CPUAffinity IsNot Nothing AndAlso profile.CPUAffinity.Length > 0 Then
                                Try
                                    Dim previousAffinity = gameProcess.ProcessorAffinity.ToInt64()
                                    Dim newAffinity = CLng(profile.CPUAffinity(0))
                                    gameProcess.ProcessorAffinity = New IntPtr(newAffinity)
                                    _changeLog.LogChange(profileTag, ChangeAction.ProcessAffinityChanged,
                                                         gameProcess.ProcessName, $"0x{previousAffinity:X}", $"0x{newAffinity:X}", True,
                                                         "Gilt bis zum Beenden des Spiels", False)
                                    AddLog($"[Profil] ⚙ CPU-Affinität: 0x{newAffinity:X}")
                                Catch ex As Exception
                                    AddLog($"[Profil] ⚠ CPU-Affinität konnte nicht gesetzt werden: {ex.Message}", LogLevel.Warning)
                                End Try
                            End If
                        End Using
                    Else
                        AddLog("[Profil] ⚠ Kein laufender Spielprozess gefunden - Priorität/Affinität übersprungen", LogLevel.Warning)
                    End If
                Else
                    ' General settings disabled - still dispose the process if we found one
                    If gameProcess IsNot Nothing Then gameProcess.Dispose()
                End If

                ' Apply Service Overrides (per-service original state saved in the change log)
                If profile.ApplyServiceOverrides Then
                    For Each svc In profile.ServiceOverrides
                        Dim previousStartup = _serviceMgr.GetServiceStartup(svc.Key)
                        Dim svcOk = Await _serviceMgr.SetServiceStartupAsync(svc.Key, svc.Value)
                        _changeLog.LogChange(profileTag, ChangeAction.ServiceStartupChanged, svc.Key, previousStartup.ToString(), svc.Value.ToString(), svcOk)
                    Next
                End If

                ' Apply Registry Overrides (original values saved for undo)
                If profile.ApplyRegistryOverrides Then
                    For Each reg In profile.RegistryOverrides
                        ' reg.Key is "Path\Name", reg.Value is Object
                        Dim pathName = reg.Key
                        Dim lastSlash = pathName.LastIndexOf("\"c)
                        If lastSlash > 0 Then
                            Dim path = pathName.Substring(0, lastSlash)
                            Dim name = pathName.Substring(lastSlash + 1)
                            Dim value = reg.Value
                            Dim kind = RegistryValueKind.String
                            ' Try to infer type from value
                            If TypeOf value Is Integer Then
                                kind = RegistryValueKind.DWord
                            ElseIf TypeOf value Is Long Then
                                kind = RegistryValueKind.QWord
                            ElseIf TypeOf value Is Byte() Then
                                kind = RegistryValueKind.Binary
                            Else
                                kind = RegistryValueKind.String
                            End If
                            Dim regOk = Await _registryMgr.ApplyCustomTweakAsync(path, name, value, kind, $"Profile Override: {profile.Name}")
                            _changeLog.LogChange(profileTag, ChangeAction.RegistryChanged, reg.Key, "", value?.ToString(), regOk, $"Profile: {profile.Name}")
                        End If
                    Next
                End If

                ' Apply Upscaling Config via IPC to Vulkan Layer (XeSS/FSR)
                ' Use ONLY the profile's upscaling config (no global fallback). Apply only when Mode <> Off or FrameGen <> Off.
                Dim upscaleCfg = profile.Upscaling
                If gamePid <> 0 AndAlso upscaleCfg IsNot Nothing AndAlso (upscaleCfg.Mode <> UpscaleMode.Off OrElse upscaleCfg.FrameGen <> FrameGenMode.Off) Then
                    Try
                        Dim upscaleResult = Await _upscaleMgr.ApplyAsync(upscaleCfg, gamePid)
                        If upscaleResult.Success Then
                            AddLog($"[Profil] 📈 Upscaling ({upscaleCfg.Mode}) auf PID {gamePid} gepusht - {upscaleResult.Message}")
                            _changeLog.LogChange($"Game Profile: {profile.Name}", ChangeAction.UpscalingApplied, "Upscaling", "Off", upscaleCfg.Mode.ToString(), upscaleResult.Success, upscaleResult.Message)
                        Else
                            AddLog($"[Profil] ⚠ Upscaling fehlgeschlagen: {upscaleResult.ErrorMessage}", LogLevel.Warning)
                        End If
                    Catch ex As Exception
                        AddLog($"[Profil] ⚠ Upscaling Fehler: {ex.Message}", LogLevel.Warning)
                    End Try
                End If

                ' Update usage
                profile.LastUsed = DateTime.Now
                profile.UseCount += 1
                _profileMgr.UpdateProfile(profile)

                AddLog($"[Profil] ✅ Profil '{profile.Name}' erfolgreich angewendet")
            Catch ex As Exception
                AddLog($"[Profil] ❌ Fehler: {ex.Message}")
            End Try

            pgbProgress.Visible = False
            pgbProgress.Style = ProgressBarStyle.Continuous
            btnApplyProfile.Enabled = True
            LoadProfiles()
            SetStatus($"Profil angewendet: {profile.Name}", False)
        End Sub

        ''' <summary>Finds a running game process matching the profile's executable names.</summary>
        Private Function FindGameProcess(profile As GameProfile) As Process
            For Each candidate In _processProvider.GetProcesses()
                Try
                    If candidate.MainWindowHandle <> IntPtr.Zero AndAlso
                       profile.ExecutableNames.Any(Function(n) n.Equals(candidate.ProcessName, StringComparison.OrdinalIgnoreCase)) Then
                        Return candidate
                    End If
                Catch
                End Try
                candidate.Dispose()
            Next
            Return Nothing
        End Function

        ''' <summary>Detects the currently running game and selects it in the grid.</summary>
        Private Async Sub BtnDetectGame_Click(sender As Object, e As EventArgs)
            btnDetectGame.Enabled = False
            SetStatus("Erkenne laufendes Spiel...", True)

            Dim detected = Await Task.Run(Function() _profileMgr.DetectGameProcess())
            If detected IsNot Nothing Then
                AddLog($"[Erkennung] 🎮 Gefunden: {detected.Name}")
                AddLog($"  Executables: {String.Join(", ", detected.ExecutableNames)}")
                AddLog($"  Energieplan: {GetPowerPlanName(detected.PowerPlanGuid)}")

                ' Select in grid
                For Each row As DataGridViewRow In dgvProfiles.Rows
                    If row.Tag.ToString() = detected.Id Then
                        row.Selected = True
                        dgvProfiles.FirstDisplayedScrollingRowIndex = row.Index
                        Exit For
                    End If
                Next
            Else
                AddLog("[Erkennung] Kein bekanntes Spiel erkannt")
            End If

            btnDetectGame.Enabled = True
            SetStatus("Fertig", False)
        End Sub

        ''' <summary>Updates the status label and progress bar.</summary>
        Private Sub SetStatus(text As String, loading As Boolean)
            Me.Invoke(Sub()
                          lblStatus.Text = text
                          pgbProgress.Visible = loading
                          If loading Then pgbProgress.Style = ProgressBarStyle.Marquee
                      End Sub)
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

    ''' <summary>Profile Editor Dialog with Service & Registry Overrides</summary>
    Public Class ProfileEditorDialog
        Inherits Form

        Private ReadOnly _editingProfile As GameProfile
        Private ReadOnly _serviceMgr As ServiceManager
        Private ReadOnly _profileMgr As GameProfileManager

        ' General tab controls
        Private txtName As TextBox
        Private txtExecutables As TextBox
        Private cmbPowerPlan As ComboBox
        Private cmbPriority As ComboBox
        Private txtAffinity As TextBox
        Private chkZeroHook As CheckBox
        Private chkTimer As CheckBox
        Private chkRGB As CheckBox
        Private chkGeneralEnabled As CheckBox

        ' Services tab controls
        Private chkServicesEnabled As CheckBox
        Private dgvServices As DataGridView
        Private btnAddService As Button
        Private btnRemoveService As Button

        ' Registry tab controls
        Private chkRegistryEnabled As CheckBox
        Private dgvRegistry As DataGridView
        Private btnAddRegistry As Button
        Private btnRemoveRegistry As Button

        ' Upscaling tab controls (optional, for future)
        ' ...

        Public Sub New(serviceMgr As ServiceManager, profileMgr As GameProfileManager, Optional profile As GameProfile = Nothing)
            _serviceMgr = serviceMgr
            _profileMgr = profileMgr
            _editingProfile = profile
            InitializeComponent()
            If profile IsNot Nothing Then LoadProfile(profile)
        End Sub

        Private Sub InitializeComponent()
            Me.Text = If(_editingProfile Is Nothing, "Neues Spiel-Profil", "Profil bearbeiten")
            Me.Size = New Size(900, 700)
            Me.MinimumSize = New Size(800, 600)
            Me.StartPosition = FormStartPosition.CenterParent
            Me.FormBorderStyle = FormBorderStyle.Sizable
            Me.MaximizeBox = True
            Me.MinimizeBox = True
            Me.BackColor = Color.FromArgb(24, 24, 30)
            Me.ForeColor = Color.White

            Dim tabControl As New TabControl With {
                .Dock = DockStyle.Fill,
                .ItemSize = New Size(140, 30),
                .Font = New Font("Segoe UI", 9F),
                .Padding = New Point(6, 3)
            }

            ' ===== GENERAL TAB =====
            Dim tabGeneral As New TabPage("📋 Allgemein") With {.BackColor = Color.FromArgb(24, 24, 30), .ForeColor = Color.White, .Padding = New Padding(15)}

            chkGeneralEnabled = New CheckBox With {.Text = "Allgemein-Einstellungen für dieses Profil anwenden", .Location = New Point(15, 15), .AutoSize = True, .Checked = True, .ForeColor = Color.White}
            tabGeneral.Controls.Add(chkGeneralEnabled)

            Dim y As Integer = 45

            txtName = New TextBox With {.Width = 550, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            y = AddFieldTab(tabGeneral, "Profilname:", txtName, y)

            txtExecutables = New TextBox With {.Width = 550, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            y = AddFieldTab(tabGeneral, "Executables (kommagetrennt):", txtExecutables, y)

            cmbPowerPlan = New ComboBox With {.Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            y = AddFieldTab(tabGeneral, "Energieplan:", cmbPowerPlan, y)
            cmbPowerPlan.Items.AddRange({"Ultimate Performance", "High Performance", "Balanced", "Power Saver"})
            cmbPowerPlan.SelectedIndex = 0

            cmbPriority = New ComboBox With {.Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            y = AddFieldTab(tabGeneral, "Prozesspriorität:", cmbPriority, y)
            cmbPriority.Items.AddRange({"Idle", "BelowNormal", "Normal", "AboveNormal", "High"})
            cmbPriority.SelectedIndex = 3

            txtAffinity = New TextBox With {.Width = 300, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            y = AddFieldTab(tabGeneral, "CPU Affinität (Hex-Maske, z.B. F für Kerne 0-3):", txtAffinity, y)

            y += 10
            chkZeroHook = New CheckBox With {.Text = "ZeroHook DLL-Block aktivieren", .Location = New Point(15, y), .AutoSize = True, .Checked = True, .ForeColor = Color.White}
            tabGeneral.Controls.Add(chkZeroHook)
            y += 28
            chkTimer = New CheckBox With {.Text = "1ms Timer-Auflösung", .Location = New Point(15, y), .AutoSize = True, .Checked = True, .ForeColor = Color.White}
            tabGeneral.Controls.Add(chkTimer)
            y += 28
            chkRGB = New CheckBox With {.Text = "RGB-Software stoppen", .Location = New Point(15, y), .AutoSize = True, .Checked = True, .ForeColor = Color.White}
            tabGeneral.Controls.Add(chkRGB)

            AddHandler chkGeneralEnabled.CheckedChanged, Sub() UpdateGeneralTabState()
            UpdateGeneralTabState()

            tabControl.TabPages.Add(tabGeneral)

            ' ===== SERVICES TAB =====
            Dim tabServices As New TabPage("⚙ Dienste Overrides") With {.BackColor = Color.FromArgb(24, 24, 30), .ForeColor = Color.White, .Padding = New Padding(15)}

            Dim lblSvcInfo As New Label With {
                .Text = "Wähle die Dienste und ihren Starttyp beim Anwenden des Profils. Nur Dienste aus der Gaming-Liste sind verfügbar.",
                .Location = New Point(15, 15), .AutoSize = True, .ForeColor = Color.Silver, .MaximumSize = New Size(600, 0)
            }
            tabServices.Controls.Add(lblSvcInfo)

            chkServicesEnabled = New CheckBox With {.Text = "Dienste-Overrides für dieses Profil anwenden", .Location = New Point(15, 55), .AutoSize = True, .Checked = True, .ForeColor = Color.White}
            tabServices.Controls.Add(chkServicesEnabled)

            dgvServices = New DataGridView With {
                .Location = New Point(15, 85),
                .Size = New Size(640, 265),
                .BackgroundColor = Color.FromArgb(24, 24, 30),
                .BorderStyle = BorderStyle.None,
                .GridColor = Color.FromArgb(40, 40, 50),
                .EnableHeadersVisualStyles = False,
                .ColumnHeadersDefaultCellStyle = New DataGridViewCellStyle With {
                    .BackColor = Color.FromArgb(30, 30, 38), .ForeColor = Color.White,
                    .Font = New Font("Segoe UI", 9, FontStyle.Bold), .Padding = New Padding(5)
                },
                .DefaultCellStyle = New DataGridViewCellStyle With {
                    .BackColor = Color.FromArgb(24, 24, 30), .ForeColor = Color.White,
                    .Font = New Font("Segoe UI", 8.5F), .Padding = New Padding(5),
                    .SelectionBackColor = Color.FromArgb(180, 100, 255)
                },
                .RowHeadersVisible = False,
                .AllowUserToAddRows = False,
                .AllowUserToDeleteRows = False,
                .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                .MultiSelect = False,
                .AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                .Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
            }
            dgvServices.Columns.AddRange({
                New DataGridViewTextBoxColumn With {.Name = "ServiceName", .HeaderText = "Dienstname", .Width = 220, .ReadOnly = True},
                New DataGridViewComboBoxColumn With {.Name = "StartupType", .HeaderText = "Starttyp", .Width = 150, .FlatStyle = FlatStyle.Flat},
                New DataGridViewTextBoxColumn With {.Name = "Description", .HeaderText = "Beschreibung", .Width = 250, .ReadOnly = True}
            })
            ' Add items to the StartupType combo box column
            DirectCast(dgvServices.Columns("StartupType"), DataGridViewComboBoxColumn).Items.AddRange({"Automatic", "Manual", "Disabled"})
            tabServices.Controls.Add(dgvServices)

            Dim pnlSvcButtons As New FlowLayoutPanel With {
                .Location = New Point(15, 360), .Size = New Size(640, 40), .FlowDirection = FlowDirection.LeftToRight
            }
            btnAddService = New Button With {.Text = "➕ Dienst hinzufügen", .Size = New Size(150, 32), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(0, 150, 200), .ForeColor = Color.White}
            btnRemoveService = New Button With {.Text = "🗑 Entfernen", .Size = New Size(120, 32), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(180, 70, 70), .ForeColor = Color.White}
            pnlSvcButtons.Controls.AddRange({btnAddService, btnRemoveService})
            tabServices.Controls.Add(pnlSvcButtons)

            AddHandler btnAddService.Click, AddressOf BtnAddService_Click
            AddHandler btnRemoveService.Click, AddressOf BtnRemoveService_Click
            AddHandler chkServicesEnabled.CheckedChanged, Sub() UpdateServicesTabState()
            UpdateServicesTabState()

            tabControl.TabPages.Add(tabServices)

            ' ===== REGISTRY TAB =====
            Dim tabRegistry As New TabPage("📝 Registry Overrides") With {.BackColor = Color.FromArgb(24, 24, 30), .ForeColor = Color.White, .Padding = New Padding(15)}

            Dim lblRegInfo As New Label With {
                .Text = "Definiere Registry-Änderungen (Pfad, Name, Wert, Typ). HKLM/HKCU Pfade werden unterstützt. Originalwerte werden für Undo gespeichert.",
                .Location = New Point(15, 15), .AutoSize = True, .ForeColor = Color.Silver, .MaximumSize = New Size(600, 0)
            }
            tabRegistry.Controls.Add(lblRegInfo)

            chkRegistryEnabled = New CheckBox With {.Text = "Registry-Overrides für dieses Profil anwenden", .Location = New Point(15, 55), .AutoSize = True, .Checked = True, .ForeColor = Color.White}
            tabRegistry.Controls.Add(chkRegistryEnabled)

            dgvRegistry = New DataGridView With {
                .Location = New Point(15, 85),
                .Size = New Size(640, 265),
                .BackgroundColor = Color.FromArgb(24, 24, 30),
                .BorderStyle = BorderStyle.None,
                .GridColor = Color.FromArgb(40, 40, 50),
                .EnableHeadersVisualStyles = False,
                .ColumnHeadersDefaultCellStyle = New DataGridViewCellStyle With {
                    .BackColor = Color.FromArgb(30, 30, 38), .ForeColor = Color.White,
                    .Font = New Font("Segoe UI", 9, FontStyle.Bold), .Padding = New Padding(5)
                },
                .DefaultCellStyle = New DataGridViewCellStyle With {
                    .BackColor = Color.FromArgb(24, 24, 30), .ForeColor = Color.White,
                    .Font = New Font("Segoe UI", 8.5F), .Padding = New Padding(5),
                    .SelectionBackColor = Color.FromArgb(180, 100, 255)
                },
                .RowHeadersVisible = False,
                .AllowUserToAddRows = False,
                .AllowUserToDeleteRows = False,
                .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                .MultiSelect = False,
                .AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                .Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
            }
            dgvRegistry.Columns.AddRange({
                New DataGridViewTextBoxColumn With {.Name = "Path", .HeaderText = "Pfad (z.B. HKLM\Software\...)", .Width = 250},
                New DataGridViewTextBoxColumn With {.Name = "Name", .HeaderText = "Wertname", .Width = 150},
                New DataGridViewComboBoxColumn With {.Name = "Type", .HeaderText = "Typ", .Width = 100, .FlatStyle = FlatStyle.Flat},
                New DataGridViewTextBoxColumn With {.Name = "Value", .HeaderText = "Wert", .Width = 120}
            })
            ' Add items to the Type combo box column
            DirectCast(dgvRegistry.Columns("Type"), DataGridViewComboBoxColumn).Items.AddRange({"String", "DWord", "QWord", "Binary"})
            tabRegistry.Controls.Add(dgvRegistry)

            Dim pnlRegButtons As New FlowLayoutPanel With {
                .Location = New Point(15, 360), .Size = New Size(640, 40), .FlowDirection = FlowDirection.LeftToRight
            }
            btnAddRegistry = New Button With {.Text = "➕ Eintrag hinzufügen", .Size = New Size(150, 32), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(0, 150, 200), .ForeColor = Color.White}
            btnRemoveRegistry = New Button With {.Text = "🗑 Entfernen", .Size = New Size(120, 32), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(180, 70, 70), .ForeColor = Color.White}
            pnlRegButtons.Controls.AddRange({btnAddRegistry, btnRemoveRegistry})
            tabRegistry.Controls.Add(pnlRegButtons)

            AddHandler btnAddRegistry.Click, AddressOf BtnAddRegistry_Click
            AddHandler btnRemoveRegistry.Click, AddressOf BtnRemoveRegistry_Click
            AddHandler chkRegistryEnabled.CheckedChanged, Sub() UpdateRegistryTabState()
            UpdateRegistryTabState()

            tabControl.TabPages.Add(tabRegistry)

            ' ===== MAGPIE TAB =====
            Dim tabMagpie As New TabPage("🦅 Magpie (FSR/XeSS)") With {.BackColor = Color.FromArgb(24, 24, 30), .ForeColor = Color.White, .Padding = New Padding(15), .AutoScroll = True}

            Dim lblMagpieInfo As New Label With {
                .Text = "Magpie ist ein Open-Source Upscaler (GPL-3.0) für FSR 2/3, XeSS und mehr. Benötigt Magpie-Installation (user-provided). Importiert config.json + ScaleModels.json.",
                .Location = New Point(15, 15), .AutoSize = True, .ForeColor = Color.Silver, .MaximumSize = New Size(600, 0)
            }
            tabMagpie.Controls.Add(lblMagpieInfo)

            _chkMagpieEnabled = New CheckBox With {.Text = "Magpie für dieses Profil aktivieren", .Location = New Point(15, 75), .AutoSize = True, .ForeColor = Color.White, .Checked = False}
            tabMagpie.Controls.Add(_chkMagpieEnabled)

            Dim txtMagpiePath As New TextBox With {.Location = New Point(15, 115), .Width = 400, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Text = ""}
            Dim lblMagpiePath As New Label With {.Text = "Magpie Pfad (Ordner mit config.json):", .Location = New Point(15, 97), .AutoSize = True, .ForeColor = Color.Silver}
            Dim btnBrowseMagpie As New Button With {.Text = "📁", .Location = New Point(420, 113), .Size = New Size(35, 26), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(60, 60, 75), .ForeColor = Color.White}
            AddHandler btnBrowseMagpie.Click, Sub() BrowseFolder(txtMagpiePath)
            tabMagpie.Controls.AddRange({lblMagpiePath, txtMagpiePath, btnBrowseMagpie})

            Dim cmbMagpieModel As New ComboBox With {.Location = New Point(15, 160), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblMagpieModel As New Label With {.Text = "Scale Model:", .Location = New Point(15, 142), .AutoSize = True, .ForeColor = Color.Silver}
            cmbMagpieModel.Items.AddRange({"FSR 2.2 (EASU+RCAS)", "FSR 3.0 (EASU+RCAS+FrameGen)", "XeSS 1.3", "Bicubic", "Anime4K", "Custom"})
            tabMagpie.Controls.AddRange({lblMagpieModel, cmbMagpieModel})

            Dim cmbMagpieQuality As New ComboBox With {.Location = New Point(15, 205), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblMagpieQuality As New Label With {.Text = "Qualität:", .Location = New Point(15, 187), .AutoSize = True, .ForeColor = Color.Silver}
            cmbMagpieQuality.Items.AddRange({"Ultra Quality", "Quality", "Balanced", "Performance", "Ultra Performance"})
            cmbMagpieQuality.SelectedIndex = 1
            tabMagpie.Controls.AddRange({lblMagpieQuality, cmbMagpieQuality})

            Dim chkMagpieFrameGen As New CheckBox With {.Text = "FSR 3 Frame Generation aktivieren", .Location = New Point(15, 245), .AutoSize = True, .ForeColor = Color.White}
            tabMagpie.Controls.Add(chkMagpieFrameGen)

            Dim cmbMagpieFrameGenQuality As New ComboBox With {.Location = New Point(15, 285), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblMagpieFGQuality As New Label With {.Text = "FrameGen Qualität:", .Location = New Point(15, 267), .AutoSize = True, .ForeColor = Color.Silver}
            cmbMagpieFrameGenQuality.Items.AddRange({"Quality", "Balanced", "Performance"})
            cmbMagpieFrameGenQuality.SelectedIndex = 1
            cmbMagpieFrameGenQuality.Enabled = False
            AddHandler chkMagpieFrameGen.CheckedChanged, Sub() cmbMagpieFrameGenQuality.Enabled = chkMagpieFrameGen.Checked
            tabMagpie.Controls.AddRange({lblMagpieFGQuality, cmbMagpieFrameGenQuality})

            Dim chkMagpieHDR As New CheckBox With {.Text = "HDR Ausgabe", .Location = New Point(15, 325), .AutoSize = True, .ForeColor = Color.White}
            tabMagpie.Controls.Add(chkMagpieHDR)

            Dim numMagpieSharpness As New NumericUpDown With {.Location = New Point(15, 365), .Width = 100, .Minimum = 0D, .Maximum = 1D, .DecimalPlaces = 2, .Increment = 0.05D, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblMagpieSharpness As New Label With {.Text = "Sharpness (FSR RCAS):", .Location = New Point(15, 347), .AutoSize = True, .ForeColor = Color.Silver}
            tabMagpie.Controls.AddRange({lblMagpieSharpness, numMagpieSharpness})

            Dim btnImportMagpie As New Button With {.Text = "📥 Magpie config.json importieren", .Location = New Point(15, 405), .Size = New Size(220, 32), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(0, 150, 200), .ForeColor = Color.White}
            AddHandler btnImportMagpie.Click, Sub()
                                                Using ofd As New OpenFileDialog With {.Filter = "Magpie config.json|config.json|Alle Dateien|*.*", .Title = "Magpie config.json auswählen"}
                                                    If ofd.ShowDialog(Me) = DialogResult.OK Then
                                                        Dim imported = _profileMgr.ImportMagpieConfig(ofd.FileName, txtName.Text.Trim())
                                                        If imported IsNot Nothing Then
                                                            MessageBox.Show($"Magpie Profil importiert: {imported.Name}", "Import erfolgreich", MessageBoxButtons.OK, MessageBoxIcon.Information)
                                                            LoadProfile(imported)
                                                        Else
                                                            MessageBox.Show("Import fehlgeschlagen. Siehe Log.", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error)
                                                        End If
                                                    End If
                                                End Using
                                            End Sub
            tabMagpie.Controls.Add(btnImportMagpie)

            tabControl.TabPages.Add(tabMagpie)

            ' ===== OPTISCALER TAB =====
            Dim tabOptiScaler As New TabPage("⚙ OptiScaler") With {.BackColor = Color.FromArgb(24, 24, 30), .ForeColor = Color.White, .Padding = New Padding(15), .AutoScroll = True}

            Dim lblOptiInfo As New Label With {
                .Text = "OptiScaler ist ein Open-Source Universal Upscaler (GPL-3.0) für FSR 2/3, XeSS, DLSS. Benötigt OptiScaler-Installation im Spielordner (user-provided). Importiert OptiScaler.ini.",
                .Location = New Point(15, 15), .AutoSize = True, .ForeColor = Color.Silver, .MaximumSize = New Size(600, 0)
            }
            tabOptiScaler.Controls.Add(lblOptiInfo)

            _chkOptiEnabled = New CheckBox With {.Text = "OptiScaler für dieses Profil aktivieren", .Location = New Point(15, 75), .AutoSize = True, .ForeColor = Color.White, .Checked = False}
            tabOptiScaler.Controls.Add(_chkOptiEnabled)

            Dim txtOptiPath As New TextBox With {.Location = New Point(15, 115), .Width = 400, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblOptiPath As New Label With {.Text = "OptiScaler Pfad (Spielordner mit OptiScaler.ini):", .Location = New Point(15, 97), .AutoSize = True, .ForeColor = Color.Silver}
            Dim btnBrowseOpti As New Button With {.Text = "📁", .Location = New Point(420, 113), .Size = New Size(35, 26), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(60, 60, 75), .ForeColor = Color.White}
            AddHandler btnBrowseOpti.Click, Sub() BrowseFolder(txtOptiPath)
            tabOptiScaler.Controls.AddRange({lblOptiPath, txtOptiPath, btnBrowseOpti})

            Dim cmbOptiUpscaler As New ComboBox With {.Location = New Point(15, 160), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblOptiUpscaler As New Label With {.Text = "Upscaler:", .Location = New Point(15, 142), .AutoSize = True, .ForeColor = Color.Silver}
            cmbOptiUpscaler.Items.AddRange({"FSR2", "FSR3", "XeSS", "DLSS"})
            cmbOptiUpscaler.SelectedIndex = 0
            tabOptiScaler.Controls.AddRange({lblOptiUpscaler, cmbOptiUpscaler})

            Dim cmbOptiFrameGen As New ComboBox With {.Location = New Point(15, 205), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblOptiFrameGen As New Label With {.Text = "Frame Generation:", .Location = New Point(15, 187), .AutoSize = True, .ForeColor = Color.Silver}
            cmbOptiFrameGen.Items.AddRange({"Off", "FSR3", "DLSS3"})
            cmbOptiFrameGen.SelectedIndex = 0
            tabOptiScaler.Controls.AddRange({lblOptiFrameGen, cmbOptiFrameGen})

            Dim cmbOptiQuality As New ComboBox With {.Location = New Point(15, 250), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblOptiQuality As New Label With {.Text = "Qualität:", .Location = New Point(15, 232), .AutoSize = True, .ForeColor = Color.Silver}
            cmbOptiQuality.Items.AddRange({"Quality", "Balanced", "Performance", "Ultra Performance"})
            cmbOptiQuality.SelectedIndex = 1
            tabOptiScaler.Controls.AddRange({lblOptiQuality, cmbOptiQuality})

            Dim chkOptiHDR As New CheckBox With {.Text = "HDR", .Location = New Point(15, 290), .AutoSize = True, .ForeColor = Color.White}
            tabOptiScaler.Controls.Add(chkOptiHDR)

            Dim chkOptiCAS As New CheckBox With {.Text = "CAS Sharpening", .Location = New Point(150, 290), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            tabOptiScaler.Controls.Add(chkOptiCAS)

            Dim chkOptiLowLatency As New CheckBox With {.Text = "Low Latency (Reflex/Anti-Lag)", .Location = New Point(280, 290), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            tabOptiScaler.Controls.Add(chkOptiLowLatency)

            Dim numOptiSharpness As New NumericUpDown With {.Location = New Point(15, 330), .Width = 100, .Minimum = 0D, .Maximum = 1D, .DecimalPlaces = 2, .Increment = 0.05D, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblOptiSharpness As New Label With {.Text = "Sharpness:", .Location = New Point(15, 312), .AutoSize = True, .ForeColor = Color.Silver}
            tabOptiScaler.Controls.AddRange({lblOptiSharpness, numOptiSharpness})

            Dim numOptiResolutionScale As New NumericUpDown With {.Location = New Point(150, 330), .Width = 100, .Minimum = 0.5D, .Maximum = 2D, .DecimalPlaces = 2, .Increment = 0.1D, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Value = 1.0D}
            Dim lblOptiResolutionScale As New Label With {.Text = "Resolution Scale:", .Location = New Point(150, 312), .AutoSize = True, .ForeColor = Color.Silver}
            tabOptiScaler.Controls.AddRange({lblOptiResolutionScale, numOptiResolutionScale})

            Dim btnImportOpti As New Button With {.Text = "📥 OptiScaler.ini importieren", .Location = New Point(15, 375), .Size = New Size(220, 32), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(0, 150, 200), .ForeColor = Color.White}
            AddHandler btnImportOpti.Click, Sub()
                                                Using ofd As New OpenFileDialog With {.Filter = "OptiScaler.ini|OptiScaler.ini|Alle Dateien|*.*", .Title = "OptiScaler.ini auswählen"}
                                                    If ofd.ShowDialog(Me) = DialogResult.OK Then
                                                        Dim imported = _profileMgr.ImportOptiScalerConfig(ofd.FileName, txtName.Text.Trim())
                                                        If imported IsNot Nothing Then
                                                            MessageBox.Show($"OptiScaler Profil importiert: {imported.Name}", "Import erfolgreich", MessageBoxButtons.OK, MessageBoxIcon.Information)
                                                            LoadProfile(imported)
                                                        Else
                                                            MessageBox.Show("Import fehlgeschlagen. Siehe Log.", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error)
                                                        End If
                                                    End If
                                                End Using
                                            End Sub
            tabOptiScaler.Controls.Add(btnImportOpti)

            tabControl.TabPages.Add(tabOptiScaler)

            ' ===== DLSS TAB =====
            Dim tabDLSS As New TabPage("🟢 DLSS / Streamline") With {.BackColor = Color.FromArgb(24, 24, 30), .ForeColor = Color.White, .Padding = New Padding(15), .AutoScroll = True}

            Dim lblDLSSInfo As New Label With {
                .Text = "⚠ DLSS SDK ist PROPRIETÄR (NDA erforderlich). Streamline Core ist MIT, aber DLSS-Plugin proprietär. nvngx_dlss.dll muss vom Nutzer bereitgestellt werden. Nur für NVIDIA RTX GPUs.",
                .Location = New Point(15, 15), .AutoSize = True, .ForeColor = Color.Orange, .MaximumSize = New Size(600, 0)
            }
            tabDLSS.Controls.Add(lblDLSSInfo)

            _chkDLSSEnabled = New CheckBox With {.Text = "DLSS/Streamline für dieses Profil aktivieren", .Location = New Point(15, 80), .AutoSize = True, .ForeColor = Color.White, .Checked = False}
            tabDLSS.Controls.Add(_chkDLSSEnabled)

            Dim chkDLSSWarning As New CheckBox With {.Text = "Ich habe verstanden: DLSS SDK ist proprietär, ich stelle nvngx_dlss.dll selbst bereit", .Location = New Point(15, 105), .AutoSize = True, .ForeColor = Color.Yellow}
            tabDLSS.Controls.Add(chkDLSSWarning)

            Dim txtStreamlinePath As New TextBox With {.Location = New Point(15, 145), .Width = 400, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblStreamlinePath As New Label With {.Text = "Streamline/DLSS SDK Pfad:", .Location = New Point(15, 127), .AutoSize = True, .ForeColor = Color.Silver}
            Dim btnBrowseStreamline As New Button With {.Text = "📁", .Location = New Point(420, 143), .Size = New Size(35, 26), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(60, 60, 75), .ForeColor = Color.White}
            AddHandler btnBrowseStreamline.Click, Sub() BrowseFolder(txtStreamlinePath)
            tabDLSS.Controls.AddRange({lblStreamlinePath, txtStreamlinePath, btnBrowseStreamline})

            Dim txtNVNGXPath As New TextBox With {.Location = New Point(15, 190), .Width = 400, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblNVNGXPath As New Label With {.Text = "nvngx_dlss.dll Pfad (user-provided):", .Location = New Point(15, 172), .AutoSize = True, .ForeColor = Color.Silver}
            Dim btnBrowseNVNGX As New Button With {.Text = "📁", .Location = New Point(420, 188), .Size = New Size(35, 26), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(60, 60, 75), .ForeColor = Color.White}
            AddHandler btnBrowseNVNGX.Click, Sub()
                                                Using ofd As New OpenFileDialog With {.Filter = "nvngx_dlss.dll|nvngx_dlss.dll|Alle Dateien|*.*", .Title = "nvngx_dlss.dll auswählen"}
                                                    If ofd.ShowDialog(Me) = DialogResult.OK Then txtNVNGXPath.Text = ofd.FileName
                                                End Using
                                            End Sub
            tabDLSS.Controls.AddRange({lblNVNGXPath, txtNVNGXPath, btnBrowseNVNGX})

            Dim cmbDLSSMode As New ComboBox With {.Location = New Point(15, 235), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblDLSSMode As New Label With {.Text = "DLSS Modus:", .Location = New Point(15, 217), .AutoSize = True, .ForeColor = Color.Silver}
            cmbDLSSMode.Items.AddRange({"DLSS 2", "DLSS 3", "DLAA"})
            cmbDLSSMode.SelectedIndex = 1
            tabDLSS.Controls.AddRange({lblDLSSMode, cmbDLSSMode})

            Dim cmbDLSSFrameGen As New ComboBox With {.Location = New Point(15, 280), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblDLSSFrameGen As New Label With {.Text = "Frame Generation:", .Location = New Point(15, 262), .AutoSize = True, .ForeColor = Color.Silver}
            cmbDLSSFrameGen.Items.AddRange({"Off", "DLSS 3 Frame Gen"})
            cmbDLSSFrameGen.SelectedIndex = 0
            tabDLSS.Controls.AddRange({lblDLSSFrameGen, cmbDLSSFrameGen})

            Dim cmbDLSSQuality As New ComboBox With {.Location = New Point(15, 325), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblDLSSQuality As New Label With {.Text = "Qualität:", .Location = New Point(15, 307), .AutoSize = True, .ForeColor = Color.Silver}
            cmbDLSSQuality.Items.AddRange({"Ultra Performance", "Performance", "Balanced", "Quality", "Ultra Quality", "DLAA"})
            cmbDLSSQuality.SelectedIndex = 3
            tabDLSS.Controls.AddRange({lblDLSSQuality, cmbDLSSQuality})

            Dim chkDLSSHDR As New CheckBox With {.Text = "HDR", .Location = New Point(15, 365), .AutoSize = True, .ForeColor = Color.White}
            tabDLSS.Controls.Add(chkDLSSHDR)

            Dim chkDLSSReflex As New CheckBox With {.Text = "NVIDIA Reflex Low Latency", .Location = New Point(150, 365), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            tabDLSS.Controls.Add(chkDLSSReflex)

            Dim numDLSSSharpness As New NumericUpDown With {.Location = New Point(15, 405), .Width = 100, .Minimum = 0D, .Maximum = 1D, .DecimalPlaces = 2, .Increment = 0.05D, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblDLSSSharpness As New Label With {.Text = "Sharpness:", .Location = New Point(15, 387), .AutoSize = True, .ForeColor = Color.Silver}
            tabDLSS.Controls.AddRange({lblDLSSSharpness, numDLSSSharpness})

            Dim numDLSSResolutionScale As New NumericUpDown With {.Location = New Point(150, 405), .Width = 100, .Minimum = 0.5D, .Maximum = 2D, .DecimalPlaces = 2, .Increment = 0.1D, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Value = 1.0D}
            Dim lblDLSSResolutionScale As New Label With {.Text = "Resolution Scale:", .Location = New Point(150, 387), .AutoSize = True, .ForeColor = Color.Silver}
            tabDLSS.Controls.AddRange({lblDLSSResolutionScale, numDLSSResolutionScale})

            Dim chkDLSSOverlay As New CheckBox With {.Text = "Streamline Overlay/Indikatoren", .Location = New Point(15, 445), .AutoSize = True, .ForeColor = Color.White}
            tabDLSS.Controls.Add(chkDLSSOverlay)

            tabControl.TabPages.Add(tabDLSS)

            ' ===== OSD TAB =====
            Dim tabOSD As New TabPage("📊 OSD (On-Screen Display)") With {.BackColor = Color.FromArgb(24, 24, 30), .ForeColor = Color.White, .Padding = New Padding(15), .AutoScroll = True}

            Dim lblOSDInfo As New Label With {
                .Text = "In-Game Overlay für FPS, Frame Time, GPU/CPU Usage, Temperaturen, aktiver Upscaler, FrameGen-Status u.v.m.",
                .Location = New Point(15, 15), .AutoSize = True, .ForeColor = Color.Silver, .MaximumSize = New Size(600, 0)
            }
            tabOSD.Controls.Add(lblOSDInfo)

            Dim chkOSDEnabled As New CheckBox With {.Text = "OSD für dieses Profil aktivieren", .Location = New Point(15, 50), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            tabOSD.Controls.Add(chkOSDEnabled)

            Dim cmbOSDPosition As New ComboBox With {.Location = New Point(15, 90), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblOSDPosition As New Label With {.Text = "Position:", .Location = New Point(15, 72), .AutoSize = True, .ForeColor = Color.Silver}
            cmbOSDPosition.Items.AddRange({"TopLeft", "TopRight", "BottomLeft", "BottomRight", "TopCenter", "BottomCenter"})
            cmbOSDPosition.SelectedIndex = 0
            tabOSD.Controls.AddRange({lblOSDPosition, cmbOSDPosition})

            Dim chkOSDFPS As New CheckBox With {.Text = "FPS", .Location = New Point(15, 130), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            Dim chkOSDFrameTime As New CheckBox With {.Text = "Frame Time (ms)", .Location = New Point(100, 130), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            Dim chkOSDGPUUsage As New CheckBox With {.Text = "GPU %", .Location = New Point(220, 130), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            Dim chkOSDGPUTemp As New CheckBox With {.Text = "GPU °C", .Location = New Point(300, 130), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            Dim chkOSDGPUMem As New CheckBox With {.Text = "GPU VRAM", .Location = New Point(380, 130), .AutoSize = True, .ForeColor = Color.White}
            tabOSD.Controls.AddRange({chkOSDFPS, chkOSDFrameTime, chkOSDGPUUsage, chkOSDGPUTemp, chkOSDGPUMem})

            Dim chkOSDCPUUsage As New CheckBox With {.Text = "CPU %", .Location = New Point(15, 160), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            Dim chkOSDRAMUsage As New CheckBox With {.Text = "RAM MB", .Location = New Point(100, 160), .AutoSize = True, .ForeColor = Color.White}
            Dim chkOSDPowerPlan As New CheckBox With {.Text = "Energieplan", .Location = New Point(220, 160), .AutoSize = True, .ForeColor = Color.White}
            Dim chkOSDTimerRes As New CheckBox With {.Text = "Timer Res.", .Location = New Point(320, 160), .AutoSize = True, .ForeColor = Color.White}
            tabOSD.Controls.AddRange({chkOSDCPUUsage, chkOSDRAMUsage, chkOSDPowerPlan, chkOSDTimerRes})

            Dim chkOSDUpscaler As New CheckBox With {.Text = "Aktiver Upscaler", .Location = New Point(15, 190), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            Dim chkOSDFrameGen As New CheckBox With {.Text = "FrameGen Status", .Location = New Point(180, 190), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            tabOSD.Controls.AddRange({chkOSDUpscaler, chkOSDFrameGen})

            Dim numOSDFontSize As New NumericUpDown With {.Location = New Point(15, 230), .Width = 80, .Minimum = 8D, .Maximum = 24D, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Value = 14D}
            Dim lblOSDFontSize As New Label With {.Text = "Schriftgröße:", .Location = New Point(15, 212), .AutoSize = True, .ForeColor = Color.Silver}
            tabOSD.Controls.AddRange({lblOSDFontSize, numOSDFontSize})

            Dim txtOSDTextColor As New TextBox With {.Location = New Point(15, 270), .Width = 120, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Text = "FF00FF00"}
            Dim lblOSDTextColor As New Label With {.Text = "Textfarbe (ARGB Hex, z.B. FF00FF00=Grün):", .Location = New Point(15, 252), .AutoSize = True, .ForeColor = Color.Silver}
            tabOSD.Controls.AddRange({lblOSDTextColor, txtOSDTextColor})

            Dim txtOSDBGColor As New TextBox With {.Location = New Point(180, 270), .Width = 120, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Text = "80000000"}
            Dim lblOSDBGColor As New Label With {.Text = "Hintergrund (ARGB Hex, z.B. 80000000=transp. Schwarz):", .Location = New Point(180, 252), .AutoSize = True, .ForeColor = Color.Silver}
            tabOSD.Controls.AddRange({lblOSDBGColor, txtOSDBGColor})

            Dim numOSDUpdateInterval As New NumericUpDown With {.Location = New Point(15, 310), .Width = 100, .Minimum = 100D, .Maximum = 5000D, .Increment = 100D, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Value = 500D}
            Dim lblOSDUpdateInterval As New Label With {.Text = "Update-Intervall (ms):", .Location = New Point(15, 292), .AutoSize = True, .ForeColor = Color.Silver}
            tabOSD.Controls.AddRange({lblOSDUpdateInterval, numOSDUpdateInterval})

            Dim chkOSDFadeOnFocusLoss As New CheckBox With {.Text = "Ausblenden bei Fokusverlust", .Location = New Point(15, 350), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            tabOSD.Controls.Add(chkOSDFadeOnFocusLoss)

            Dim txtOSDToggleHotkey As New TextBox With {.Location = New Point(15, 390), .Width = 120, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Text = "F12"}
            Dim lblOSDToggleHotkey As New Label With {.Text = "Toggle-Hotkey (z.B. F12):", .Location = New Point(15, 372), .AutoSize = True, .ForeColor = Color.Silver}
            tabOSD.Controls.AddRange({lblOSDToggleHotkey, txtOSDToggleHotkey})

            tabControl.TabPages.Add(tabOSD)

            ' ===== LOWBUDGETSCALING TAB =====
            Dim tabLBS As New TabPage("🖥 LowBudgetScaling (Capture + Overlay)") With {.BackColor = Color.FromArgb(24, 24, 30), .ForeColor = Color.White, .Padding = New Padding(15), .AutoScroll = True}

            Dim lblLBSInfo As New Label With {
                .Text = "LowBudgetScaling: Desktop Duplication Capture + Click-through Overlay. Für Fenstermodus/Borderless, wo Hooks nicht greifen. " &
                        "Nutzt FSR 1 (EASU+RCAS), Integer, Bilinear, SharpBilinear, Lanczos-3, FSRCNNX, Anime4K, RAVU, xBRZ + CAS post-sharpen.",
                .Location = New Point(15, 15), .AutoSize = True, .ForeColor = Color.Silver, .MaximumSize = New Size(600, 0)
            }
            tabLBS.Controls.Add(lblLBSInfo)

            _chkLBSEnabled = New CheckBox With {.Text = "LowBudgetScaling für dieses Profil aktivieren", .Location = New Point(15, 100), .AutoSize = True, .ForeColor = Color.White, .Checked = False}
            tabLBS.Controls.Add(_chkLBSEnabled)

            Dim cmbLBSScaler As New ComboBox With {.Location = New Point(15, 140), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblLBSScaler As New Label With {.Text = "Skalierer:", .Location = New Point(15, 122), .AutoSize = True, .ForeColor = Color.Silver}
            cmbLBSScaler.Items.AddRange({
                "FSR1 (EASU+RCAS)", "Nearest (Integer)", "Bilinear", "Sharp Bilinear", "Lanczos-3",
                "FSRCNNX (ML)", "Anime4K (Anime)", "RAVU (High Quality)", "xBRZ (Pixel Art)", "CAS Only (Sharpen)"
            })
            cmbLBSScaler.SelectedIndex = 0
            tabLBS.Controls.AddRange({lblLBSScaler, cmbLBSScaler})

            Dim cmbLBSScaleMode As New ComboBox With {.Location = New Point(15, 185), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblLBSScaleMode As New Label With {.Text = "Skaliermodus:", .Location = New Point(15, 167), .AutoSize = True, .ForeColor = Color.Silver}
            cmbLBSScaleMode.Items.AddRange({"AspectFit (Seitenverhältnis)", "Stretch (Füllen)", "IntegerScale (Ganzzahl)"})
            cmbLBSScaleMode.SelectedIndex = 0
            tabLBS.Controls.AddRange({lblLBSScaleMode, cmbLBSScaleMode})

            Dim cmbLBSFrameGen As New ComboBox With {.Location = New Point(15, 230), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblLBSFrameGen As New Label With {.Text = "Frame Generation:", .Location = New Point(15, 212), .AutoSize = True, .ForeColor = Color.Silver}
            cmbLBSFrameGen.Items.AddRange({"Off", "Blend (Überblenden)", "MotionComp (Blockmatching)"})
            cmbLBSFrameGen.SelectedIndex = 0
            tabLBS.Controls.AddRange({lblLBSFrameGen, cmbLBSFrameGen})

            Dim numLBSMultiplier As New NumericUpDown With {.Location = New Point(15, 275), .Width = 100, .Minimum = 2D, .Maximum = 4D, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Value = 2D}
            Dim lblLBSMultiplier As New Label With {.Text = "Multiplier (2-4):", .Location = New Point(15, 257), .AutoSize = True, .ForeColor = Color.Silver}
            tabLBS.Controls.AddRange({lblLBSMultiplier, numLBSMultiplier})

            Dim numLBSFlowScale As New NumericUpDown With {.Location = New Point(150, 275), .Width = 100, .Minimum = 25D, .Maximum = 100D, .Increment = 25D, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Value = 50D}
            Dim lblLBSFlowScale As New Label With {.Text = "Flow Scale % (MotionComp):", .Location = New Point(150, 257), .AutoSize = True, .ForeColor = Color.Silver}
            tabLBS.Controls.AddRange({lblLBSFlowScale, numLBSFlowScale})

            Dim cmbLBSSync As New ComboBox With {.Location = New Point(15, 320), .Width = 300, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White}
            Dim lblLBSSync As New Label With {.Text = "VSync-Modus:", .Location = New Point(15, 302), .AutoSize = True, .ForeColor = Color.Silver}
            cmbLBSSync.Items.AddRange({"Off (Tearing, niedrigste Latenz)", "Standard (DWM, kein Tearing)", "VSync (Present=1)"})
            cmbLBSSync.SelectedIndex = 0
            tabLBS.Controls.AddRange({lblLBSSync, cmbLBSSync})

            Dim numLBSSharpness As New NumericUpDown With {.Location = New Point(15, 365), .Width = 100, .Minimum = 0D, .Maximum = 100D, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Value = 60D}
            Dim lblLBSSharpness As New Label With {.Text = "RCAS Sharpness (0-100, 0=aus):", .Location = New Point(15, 347), .AutoSize = True, .ForeColor = Color.Silver}
            tabLBS.Controls.AddRange({lblLBSSharpness, numLBSSharpness})

            ' CAS post-sharpen controls
            Dim chkLBSEnableCAS As New CheckBox With {.Text = "CAS Post-Sharpen aktivieren", .Location = New Point(15, 405), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            tabLBS.Controls.Add(chkLBSEnableCAS)
            Dim numLBSCASSharpness As New NumericUpDown With {.Location = New Point(15, 420), .Width = 100, .Minimum = 0D, .Maximum = 1D, .DecimalPlaces = 2, .Increment = 0.05D, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Value = 0.4D}
            Dim lblLBSCASSharpness As New Label With {.Text = "CAS Sharpness (0-1):", .Location = New Point(15, 402), .AutoSize = True, .ForeColor = Color.Silver}
            tabLBS.Controls.AddRange({lblLBSCASSharpness, numLBSCASSharpness})

            Dim chkLBSShowFps As New CheckBox With {.Text = "FPS im HUD anzeigen", .Location = New Point(15, 460), .AutoSize = True, .ForeColor = Color.White, .Checked = True}
            tabLBS.Controls.Add(chkLBSShowFps)

            tabControl.TabPages.Add(tabLBS)

            ' Wire up mutual exclusion handlers (now all checkboxes exist)
            AddHandler _chkMagpieEnabled.CheckedChanged, Sub() UpdateUpscalerLockState()
            AddHandler _chkOptiEnabled.CheckedChanged, Sub() UpdateUpscalerLockState()
            AddHandler _chkDLSSEnabled.CheckedChanged, Sub() UpdateUpscalerLockState()
            AddHandler _chkLBSEnabled.CheckedChanged, Sub() UpdateUpscalerLockState()

            ' Store references for LoadProfile/GetProfile
            _lbsControls = New LBSControls With {
                .Enabled = _chkLBSEnabled, .Scaler = cmbLBSScaler, .ScaleMode = cmbLBSScaleMode,
                .FrameGen = cmbLBSFrameGen, .Multiplier = numLBSMultiplier, .FlowScale = numLBSFlowScale,
                .Sync = cmbLBSSync, .Sharpness = numLBSSharpness,
                .EnableCAS = chkLBSEnableCAS, .CASSharpness = numLBSCASSharpness,
                .ShowFps = chkLBSShowFps
            }

            ' Store references for LoadProfile/GetProfile
            _magpieControls = New MagpieControls With {
                .Enabled = _chkMagpieEnabled, .Path = txtMagpiePath, .Model = cmbMagpieModel,
                .Quality = cmbMagpieQuality, .FrameGen = chkMagpieFrameGen, .FrameGenQuality = cmbMagpieFrameGenQuality,
                .HDR = chkMagpieHDR, .Sharpness = numMagpieSharpness
            }
            _optiScalerControls = New OptiScalerControls With {
                .Enabled = _chkOptiEnabled, .Path = txtOptiPath, .Upscaler = cmbOptiUpscaler,
                .FrameGen = cmbOptiFrameGen, .Quality = cmbOptiQuality, .HDR = chkOptiHDR,
                .CAS = chkOptiCAS, .LowLatency = chkOptiLowLatency, .Sharpness = numOptiSharpness, .ResolutionScale = numOptiResolutionScale
            }
            _dlssControls = New DLSSControls With {
                .Enabled = _chkDLSSEnabled, .WarningAccepted = chkDLSSWarning, .StreamlinePath = txtStreamlinePath,
                .NVNGXPath = txtNVNGXPath, .Mode = cmbDLSSMode, .FrameGen = cmbDLSSFrameGen,
                .Quality = cmbDLSSQuality, .HDR = chkDLSSHDR, .Reflex = chkDLSSReflex,
                .Sharpness = numDLSSSharpness, .ResolutionScale = numDLSSResolutionScale, .Overlay = chkDLSSOverlay
            }
            _osdControls = New OSDControls With {
                .Enabled = chkOSDEnabled, .Position = cmbOSDPosition, .ShowFPS = chkOSDFPS,
                .ShowFrameTime = chkOSDFrameTime, .ShowGPUUsage = chkOSDGPUUsage, .ShowGPUTemp = chkOSDGPUTemp,
                .ShowGPUMemory = chkOSDGPUMem, .ShowCPUUsage = chkOSDCPUUsage, .ShowRAMUsage = chkOSDRAMUsage,
                .ShowPowerPlan = chkOSDPowerPlan, .ShowTimerResolution = chkOSDTimerRes,
                .ShowUpscaler = chkOSDUpscaler, .ShowFrameGen = chkOSDFrameGen,
                .FontSize = numOSDFontSize, .TextColor = txtOSDTextColor, .BackgroundColor = txtOSDBGColor,
                .UpdateIntervalMs = numOSDUpdateInterval, .FadeOnFocusLoss = chkOSDFadeOnFocusLoss,
                .ToggleHotkey = txtOSDToggleHotkey
            }

            Me.Controls.Add(tabControl)

            ' Buttons
            Dim btnOk = New Button With {.Text = "OK", .Location = New Point(480, 475), .Size = New Size(100, 32), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(0, 170, 90), .ForeColor = Color.White, .DialogResult = DialogResult.OK}
            Dim btnCancel = New Button With {.Text = "Abbrechen", .Location = New Point(370, 475), .Size = New Size(100, 32), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(70, 70, 85), .ForeColor = Color.White, .DialogResult = DialogResult.Cancel}

            Me.Controls.AddRange({btnOk, btnCancel})
            Me.AcceptButton = btnOk
            Me.CancelButton = btnCancel
        End Sub

        Private _loadingProfile As Boolean = False

        Private Sub UpdateGeneralTabState()
            Dim enabled = chkGeneralEnabled.Checked
            cmbPowerPlan.Enabled = enabled
            cmbPriority.Enabled = enabled
            txtAffinity.Enabled = enabled
            chkZeroHook.Enabled = enabled
            chkTimer.Enabled = enabled
            chkRGB.Enabled = enabled
        End Sub

        Private Sub UpdateServicesTabState()
            Dim enabled = chkServicesEnabled.Checked
            dgvServices.Enabled = enabled
            btnAddService.Enabled = enabled
            btnRemoveService.Enabled = enabled
        End Sub

        Private Sub UpdateRegistryTabState()
            Dim enabled = chkRegistryEnabled.Checked
            dgvRegistry.Enabled = enabled
            btnAddRegistry.Enabled = enabled
            btnRemoveRegistry.Enabled = enabled
        End Sub

        Private Sub UpdateUpscalerLockState()
            If _loadingProfile Then Return
            Dim upscalers As CheckBox() = {_chkMagpieEnabled, _chkOptiEnabled, _chkDLSSEnabled, _chkLBSEnabled}
            Dim active = upscalers.FirstOrDefault(Function(cb) cb.Checked)
            For Each cb In upscalers
                If cb Is active Then
                    cb.Enabled = True
                Else
                    cb.Enabled = True
                    cb.Checked = False
                End If
            Next
            If active IsNot Nothing Then
                For Each cb In upscalers
                    If cb IsNot active Then cb.Enabled = False
                Next
            End If
        End Sub

        Private Sub BtnAddService_Click(sender As Object, e As EventArgs)
            Dim dlg As New ServiceSelectorDialog(_serviceMgr.GamingServices.ToList())
            If dlg.ShowDialog(Me) = DialogResult.OK Then
                For Each svc In dlg.SelectedServices
                    If Not dgvServices.Rows.Cast(Of DataGridViewRow).Any(Function(r) r.Cells("ServiceName").Value?.ToString() = svc.Name) Then
                        dgvServices.Rows.Add(svc.Name, "Disabled", svc.Description)
                    End If
                Next
            End If
        End Sub

        Private Sub BtnRemoveService_Click(sender As Object, e As EventArgs)
            If dgvServices.SelectedRows.Count > 0 Then
                dgvServices.Rows.Remove(dgvServices.SelectedRows(0))
            End If
        End Sub

        Private Sub BtnAddRegistry_Click(sender As Object, e As EventArgs)
            dgvRegistry.Rows.Add("HKCU\Software\MyGame", "SettingName", "DWord", "1")
        End Sub

        Private Sub BtnRemoveRegistry_Click(sender As Object, e As EventArgs)
            If dgvRegistry.SelectedRows.Count > 0 Then
                dgvRegistry.Rows.Remove(dgvRegistry.SelectedRows(0))
            End If
        End Sub

        Private Function AddFieldTab(tab As TabPage, labelText As String, control As Control, y As Integer) As Integer
            Dim lbl = New Label With {.Text = labelText, .Location = New Point(15, y + 3), .AutoSize = True, .ForeColor = Color.Silver}
            control.Location = New Point(15, y + 25)
            tab.Controls.AddRange({lbl, control})
            Return y + 50
        End Function

        Private Function GetPowerPlanName(guid As String) As String
            Select Case guid.ToLower()
                Case "e9a42b02-d5df-448d-aa00-03f14749eb61" : Return "Ultimate Performance"
                Case "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c" : Return "High Performance"
                Case "381b4222-f694-41f0-9685-ff5bb260df2e" : Return "Balanced"
                Case "a1841308-3541-4fab-bc81-f71556f20b4a" : Return "Power Saver"
                Case Else : Return "Ultimate Performance"
            End Select
        End Function

        Private Function GetPowerPlanGuid(name As String) As String
            Select Case name
                Case "Ultimate Performance" : Return "e9a42b02-d5df-448d-aa00-03f14749eb61"
                Case "High Performance" : Return "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"
                Case "Balanced" : Return "381b4222-f694-41f0-9685-ff5bb260df2e"
                Case "Power Saver" : Return "a1841308-3541-4fab-bc81-f71556f20b4a"
                Case Else : Return "e9a42b02-d5df-448d-aa00-03f14749eb61"
            End Select
        End Function

        ' ===== Control Holder Classes for new tabs =====
        Private Class MagpieControls
            Public Property Enabled As CheckBox
            Public Property Path As TextBox
            Public Property Model As ComboBox
            Public Property Quality As ComboBox
            Public Property FrameGen As CheckBox
            Public Property FrameGenQuality As ComboBox
            Public Property HDR As CheckBox
            Public Property Sharpness As NumericUpDown
        End Class

        Private Class OptiScalerControls
            Public Property Enabled As CheckBox
            Public Property Path As TextBox
            Public Property Upscaler As ComboBox
            Public Property FrameGen As ComboBox
            Public Property Quality As ComboBox
            Public Property HDR As CheckBox
            Public Property CAS As CheckBox
            Public Property LowLatency As CheckBox
            Public Property Sharpness As NumericUpDown
            Public Property ResolutionScale As NumericUpDown
        End Class

        Private Class DLSSControls
            Public Property Enabled As CheckBox
            Public Property WarningAccepted As CheckBox
            Public Property StreamlinePath As TextBox
            Public Property NVNGXPath As TextBox
            Public Property Mode As ComboBox
            Public Property FrameGen As ComboBox
            Public Property Quality As ComboBox
            Public Property HDR As CheckBox
            Public Property Reflex As CheckBox
            Public Property Sharpness As NumericUpDown
            Public Property ResolutionScale As NumericUpDown
            Public Property Overlay As CheckBox
        End Class

        Private Class OSDControls
            Public Property Enabled As CheckBox
            Public Property Position As ComboBox
            Public Property ShowFPS As CheckBox
            Public Property ShowFrameTime As CheckBox
            Public Property ShowGPUUsage As CheckBox
            Public Property ShowGPUTemp As CheckBox
            Public Property ShowGPUMemory As CheckBox
            Public Property ShowCPUUsage As CheckBox
            Public Property ShowRAMUsage As CheckBox
            Public Property ShowPowerPlan As CheckBox
            Public Property ShowTimerResolution As CheckBox
            Public Property ShowUpscaler As CheckBox
            Public Property ShowFrameGen As CheckBox
            Public Property FontSize As NumericUpDown
            Public Property TextColor As TextBox
            Public Property BackgroundColor As TextBox
            Public Property UpdateIntervalMs As NumericUpDown
            Public Property FadeOnFocusLoss As CheckBox
            Public Property ToggleHotkey As TextBox
        End Class

        Private Class LBSControls
            Public Property Enabled As CheckBox
            Public Property Scaler As ComboBox
            Public Property ScaleMode As ComboBox
            Public Property FrameGen As ComboBox
            Public Property Multiplier As NumericUpDown
            Public Property FlowScale As NumericUpDown
            Public Property Sync As ComboBox
            Public Property Sharpness As NumericUpDown
            Public Property EnableCAS As CheckBox
            Public Property CASSharpness As NumericUpDown
            Public Property ShowFps As CheckBox
        End Class

        Private _magpieControls As MagpieControls
        Private _optiScalerControls As OptiScalerControls
        Private _dlssControls As DLSSControls
        Private _osdControls As OSDControls
        Private _lbsControls As LBSControls

        ' Upscaler enable checkboxes (for mutual exclusion)
        Private _chkMagpieEnabled As CheckBox
        Private _chkOptiEnabled As CheckBox
        Private _chkDLSSEnabled As CheckBox
        Private _chkLBSEnabled As CheckBox

        ''' <summary>Ensures only one upscaler is enabled at a time (mutually exclusive).</summary>
        Private Sub UpscalerExclusiveCheck(checkedBox As CheckBox, others As CheckBox())
            If checkedBox.Checked Then
                For Each cb In others
                    If cb IsNot checkedBox AndAlso cb.Checked Then
                        cb.Checked = False
                    End If
                Next
            End If
        End Sub

        ' ===== Helper Methods =====
        Private Sub BrowseFolder(txt As TextBox)
            Using fbd As New FolderBrowserDialog With {.Description = "Ordner auswählen"}
                If fbd.ShowDialog(Me) = DialogResult.OK Then
                    txt.Text = fbd.SelectedPath
                End If
            End Using
        End Sub

        Private Sub LoadProfile(profile As GameProfile)
            txtName.Text = profile.Name
            txtExecutables.Text = String.Join(", ", profile.ExecutableNames)
            cmbPowerPlan.SelectedItem = GetPowerPlanName(profile.PowerPlanGuid)
            cmbPriority.SelectedItem = profile.PriorityClass.ToString()
            txtAffinity.Text = If(profile.CPUAffinity IsNot Nothing, String.Join("", Array.ConvertAll(profile.CPUAffinity, Function(v) v.ToString("X"))), "")
            chkZeroHook.Checked = profile.EnableZeroHook
            chkTimer.Checked = profile.EnableTimerResolution
            chkRGB.Checked = profile.RGBEnabled

            ' Load tab activation flags (default True for backward compatibility)
            chkGeneralEnabled.Checked = profile.ApplyGeneralSettings
            chkServicesEnabled.Checked = profile.ApplyServiceOverrides
            chkRegistryEnabled.Checked = profile.ApplyRegistryOverrides
            UpdateGeneralTabState()
            UpdateServicesTabState()
            UpdateRegistryTabState()

            ' Load ServiceOverrides
            dgvServices.Rows.Clear()
            For Each svc In profile.ServiceOverrides
                Dim svcInfo = _serviceMgr.GamingServices.FirstOrDefault(Function(s) String.Equals(s.Name, svc.Key, StringComparison.OrdinalIgnoreCase))
                dgvServices.Rows.Add(svc.Key, svc.Value.ToString(), If(svcInfo IsNot Nothing, svcInfo.Description, ""))
            Next

            ' Load RegistryOverrides
            dgvRegistry.Rows.Clear()
            For Each reg In profile.RegistryOverrides
                Dim pathName = reg.Key
                Dim lastSlash = pathName.LastIndexOf("\"c)
                If lastSlash > 0 Then
                    Dim path = pathName.Substring(0, lastSlash)
                    Dim name = pathName.Substring(lastSlash + 1)
                    Dim typeStr = "String"
                    Dim valueStr = If(reg.Value Is Nothing, "", reg.Value.ToString())
                    If Integer.TryParse(valueStr, Nothing) Then
                        typeStr = "DWord"
                    ElseIf Long.TryParse(valueStr, Nothing) Then
                        typeStr = "QWord"
                    End If
                    dgvRegistry.Rows.Add(path, name, typeStr, valueStr)
                End If
            Next

            _loadingProfile = True

            ' Load Magpie
            If profile.Upscaling IsNot Nothing AndAlso profile.Upscaling.Magpie IsNot Nothing Then
                Dim m = profile.Upscaling.Magpie
                _magpieControls.Enabled.Checked = m.Enabled
                _magpieControls.Path.Text = m.MagpiePath
                _magpieControls.Model.SelectedItem = If(String.IsNullOrEmpty(m.ScaleModel), "FSR 2.2 (EASU+RCAS)", m.ScaleModel)
                _magpieControls.Quality.SelectedItem = If(String.IsNullOrEmpty(m.Quality), "Quality", m.Quality)
                _magpieControls.FrameGen.Checked = m.EnableFrameGen
                _magpieControls.FrameGenQuality.Enabled = m.EnableFrameGen
                _magpieControls.FrameGenQuality.SelectedItem = If(String.IsNullOrEmpty(m.FrameGenQuality), "Balanced", m.FrameGenQuality)
                _magpieControls.HDR.Checked = m.EnableHDR
                _magpieControls.Sharpness.Value = CDec(m.Sharpness)
            End If

            ' Load OptiScaler
            If profile.Upscaling IsNot Nothing AndAlso profile.Upscaling.OptiScaler IsNot Nothing Then
                Dim o = profile.Upscaling.OptiScaler
                _optiScalerControls.Enabled.Checked = o.Enabled
                _optiScalerControls.Path.Text = o.OptiScalerPath
                _optiScalerControls.Upscaler.SelectedItem = If(String.IsNullOrEmpty(o.Upscaler), "FSR2", o.Upscaler)
                _optiScalerControls.FrameGen.SelectedItem = If(String.IsNullOrEmpty(o.FrameGen), "Off", o.FrameGen)
                _optiScalerControls.Quality.SelectedItem = If(String.IsNullOrEmpty(o.Quality), "Quality", o.Quality)
                _optiScalerControls.HDR.Checked = o.EnableHDR
                _optiScalerControls.CAS.Checked = o.EnableCAS
                _optiScalerControls.LowLatency.Checked = o.EnableLowLatency
                _optiScalerControls.Sharpness.Value = CDec(o.Sharpness)
                _optiScalerControls.ResolutionScale.Value = CDec(o.ResolutionScale)
            End If

            ' Load DLSS
            If profile.Upscaling IsNot Nothing AndAlso profile.Upscaling.DLSS IsNot Nothing Then
                Dim d = profile.Upscaling.DLSS
                _dlssControls.Enabled.Checked = d.Enabled
                _dlssControls.WarningAccepted.Checked = d.AcceptedProprietaryWarning
                _dlssControls.StreamlinePath.Text = d.StreamlinePath
                _dlssControls.NVNGXPath.Text = d.NVNGXPath
                _dlssControls.Mode.SelectedItem = If(String.IsNullOrEmpty(d.Mode), "DLSS3", d.Mode)
                _dlssControls.FrameGen.SelectedItem = If(String.IsNullOrEmpty(d.FrameGen), "Off", d.FrameGen)
                _dlssControls.Quality.SelectedItem = If(String.IsNullOrEmpty(d.Quality), "Quality", d.Quality)
                _dlssControls.HDR.Checked = d.EnableHDR
                _dlssControls.Reflex.Checked = d.EnableReflex
                _dlssControls.Sharpness.Value = CDec(d.Sharpness)
                _dlssControls.ResolutionScale.Value = CDec(d.ResolutionScale)
                _dlssControls.Overlay.Checked = d.EnableOverlay
            End If

            ' Load OSD
            If profile.Upscaling IsNot Nothing AndAlso profile.Upscaling.OSD IsNot Nothing Then
                Dim o = profile.Upscaling.OSD
                _osdControls.Enabled.Checked = o.Enabled
                _osdControls.Position.SelectedItem = If(String.IsNullOrEmpty(o.Position), "TopLeft", o.Position)
                _osdControls.ShowFPS.Checked = o.ShowFPS
                _osdControls.ShowFrameTime.Checked = o.ShowFrameTime
                _osdControls.ShowGPUUsage.Checked = o.ShowGPUUsage
                _osdControls.ShowGPUTemp.Checked = o.ShowGPUTemp
                _osdControls.ShowGPUMemory.Checked = o.ShowGPUMemory
                _osdControls.ShowCPUUsage.Checked = o.ShowCPUUsage
                _osdControls.ShowRAMUsage.Checked = o.ShowRAMUsage
                _osdControls.ShowPowerPlan.Checked = o.ShowPowerPlan
                _osdControls.ShowTimerResolution.Checked = o.ShowTimerResolution
                _osdControls.ShowUpscaler.Checked = o.ShowUpscaler
                _osdControls.ShowFrameGen.Checked = o.ShowFrameGen
                _osdControls.FontSize.Value = o.FontSize
                _osdControls.TextColor.Text = o.TextColor
                _osdControls.BackgroundColor.Text = o.BackgroundColor
                _osdControls.UpdateIntervalMs.Value = o.UpdateIntervalMs
                _osdControls.FadeOnFocusLoss.Checked = o.FadeOnFocusLoss
                _osdControls.ToggleHotkey.Text = o.ToggleHotkey
            End If

            ' Load LowBudgetScaling
            If profile.Upscaling IsNot Nothing AndAlso profile.Upscaling.LowBudgetScaling IsNot Nothing Then
                Dim l = profile.Upscaling.LowBudgetScaling
                _lbsControls.Enabled.Checked = l.Enabled
                _lbsControls.Scaler.SelectedItem = If(String.IsNullOrEmpty(l.ScalerType), "FSR1 (EASU+RCAS)", l.ScalerType)
                _lbsControls.ScaleMode.SelectedItem = If(String.IsNullOrEmpty(l.ScaleMode), "AspectFit (Seitenverhältnis)", l.ScaleMode)
                _lbsControls.FrameGen.SelectedItem = If(String.IsNullOrEmpty(l.FrameGen), "Off", l.FrameGen)
                _lbsControls.Multiplier.Value = CDec(l.Multiplier)
                _lbsControls.FlowScale.Value = CDec(l.FlowScalePercent)
                _lbsControls.Sync.SelectedItem = If(String.IsNullOrEmpty(l.Sync), "Off (Tearing, niedrigste Latenz)", l.Sync)
                _lbsControls.Sharpness.Value = CDec(l.Sharpness)
                _lbsControls.EnableCAS.Checked = l.EnableCAS
                _lbsControls.CASSharpness.Value = CDec(l.CASSharpness)
                _lbsControls.ShowFps.Checked = l.ShowFps
            End If

            ' Normalize upscaler selection: prefer ActiveUpscaler if its checkbox is checked, else first checked, else none
            NormalizeUpscalerSelection(profile.Upscaling)

            _loadingProfile = False
            UpdateUpscalerLockState()
        End Sub

        Private Sub NormalizeUpscalerSelection(cfg As UpscaleConfig)
            If cfg Is Nothing Then Return
            Dim upscalers As CheckBox() = {_chkMagpieEnabled, _chkOptiEnabled, _chkDLSSEnabled, _chkLBSEnabled}
            Dim activeByEnum As CheckBox = Nothing
            Select Case cfg.ActiveUpscaler
                Case ActiveUpscaler.Magpie : activeByEnum = _chkMagpieEnabled
                Case ActiveUpscaler.OptiScaler : activeByEnum = _chkOptiEnabled
                Case ActiveUpscaler.DLSS : activeByEnum = _chkDLSSEnabled
                Case ActiveUpscaler.LowBudgetScaling : activeByEnum = _chkLBSEnabled
            End Select
            Dim firstChecked = upscalers.FirstOrDefault(Function(cb) cb.Checked)
            Dim target As CheckBox = Nothing
            If activeByEnum IsNot Nothing AndAlso activeByEnum.Checked Then
                target = activeByEnum
            ElseIf firstChecked IsNot Nothing Then
                target = firstChecked
            End If
            For Each cb In upscalers
                cb.Checked = (cb Is target)
            Next
        End Sub

        Public Function GetProfile() As GameProfile
            Dim affinity As Integer() = Nothing
            If Not String.IsNullOrWhiteSpace(txtAffinity.Text) Then
                Try
                    affinity = New Integer() {Convert.ToInt32(txtAffinity.Text, 16)}
                Catch
                End Try
            End If

            ' Build ServiceOverrides
            Dim svcOverrides As New Dictionary(Of String, ServiceStartMode)(StringComparer.OrdinalIgnoreCase)
            For Each row As DataGridViewRow In dgvServices.Rows
                If row.IsNewRow Then Continue For
                Dim name = row.Cells("ServiceName").Value?.ToString()
                Dim startupStr = row.Cells("StartupType").Value?.ToString()
                If Not String.IsNullOrWhiteSpace(name) AndAlso Not String.IsNullOrWhiteSpace(startupStr) Then
                    If [Enum].TryParse(startupStr, CType(Nothing, ServiceStartMode)) Then
                        svcOverrides(name) = CType([Enum].Parse(GetType(ServiceStartMode), startupStr), ServiceStartMode)
                    End If
                End If
            Next

            ' Build RegistryOverrides
            Dim regOverrides As New Dictionary(Of String, Object)(StringComparer.OrdinalIgnoreCase)
            For Each row As DataGridViewRow In dgvRegistry.Rows
                If row.IsNewRow Then Continue For
                Dim path = row.Cells("Path").Value?.ToString()
                Dim name = row.Cells("Name").Value?.ToString()
                Dim typeStr = row.Cells("Type").Value?.ToString()
                Dim value = row.Cells("Value").Value
                If Not String.IsNullOrWhiteSpace(path) AndAlso Not String.IsNullOrWhiteSpace(name) Then
                    Dim key = $"{path}\{name}"
                    Dim objValue As Object = value
                    Select Case typeStr
                        Case "DWord"
                            If Integer.TryParse(value?.ToString(), Nothing) Then objValue = Convert.ToInt32(value)
                        Case "QWord"
                            If Long.TryParse(value?.ToString(), Nothing) Then objValue = Convert.ToInt64(value)
                        Case "Binary"
                            objValue = Convert.FromBase64String(value?.ToString())
                        Case Else
                            objValue = value?.ToString()
                    End Select
                    regOverrides(key) = objValue
                End If
            Next

            ' Build Upscaling config - reuse existing to preserve hidden values (IniOverrides, AdditionalArgs, etc.)
            Dim upscaleConfig As UpscaleConfig = If(_editingProfile?.Upscaling IsNot Nothing, _editingProfile.Upscaling, New UpscaleConfig())

            ' Ensure sub-objects exist
            If upscaleConfig.Magpie Is Nothing Then upscaleConfig.Magpie = New MagpieConfig()
            If upscaleConfig.OptiScaler Is Nothing Then upscaleConfig.OptiScaler = New OptiScalerConfig()
            If upscaleConfig.DLSS Is Nothing Then upscaleConfig.DLSS = New DLSSConfig()
            If upscaleConfig.LowBudgetScaling Is Nothing Then upscaleConfig.LowBudgetScaling = New LowBudgetScalingConfig()
            If upscaleConfig.OSD Is Nothing Then upscaleConfig.OSD = New OSDConfig()

            ' Magpie
            If _magpieControls IsNot Nothing Then
                upscaleConfig.Magpie.Enabled = _magpieControls.Enabled.Checked
                upscaleConfig.Magpie.MagpiePath = _magpieControls.Path.Text
                upscaleConfig.Magpie.ScaleModel = _magpieControls.Model.SelectedItem?.ToString()
                upscaleConfig.Magpie.Quality = _magpieControls.Quality.SelectedItem?.ToString()
                upscaleConfig.Magpie.EnableFrameGen = _magpieControls.FrameGen.Checked
                upscaleConfig.Magpie.FrameGenQuality = _magpieControls.FrameGenQuality.SelectedItem?.ToString()
                upscaleConfig.Magpie.EnableHDR = _magpieControls.HDR.Checked
                upscaleConfig.Magpie.Sharpness = CSng(_magpieControls.Sharpness.Value)
            End If

            ' OptiScaler
            If _optiScalerControls IsNot Nothing Then
                upscaleConfig.OptiScaler.Enabled = _optiScalerControls.Enabled.Checked
                upscaleConfig.OptiScaler.OptiScalerPath = _optiScalerControls.Path.Text
                upscaleConfig.OptiScaler.Upscaler = _optiScalerControls.Upscaler.SelectedItem?.ToString()
                upscaleConfig.OptiScaler.FrameGen = _optiScalerControls.FrameGen.SelectedItem?.ToString()
                upscaleConfig.OptiScaler.Quality = _optiScalerControls.Quality.SelectedItem?.ToString()
                upscaleConfig.OptiScaler.EnableHDR = _optiScalerControls.HDR.Checked
                upscaleConfig.OptiScaler.EnableCAS = _optiScalerControls.CAS.Checked
                upscaleConfig.OptiScaler.EnableLowLatency = _optiScalerControls.LowLatency.Checked
                upscaleConfig.OptiScaler.Sharpness = CSng(_optiScalerControls.Sharpness.Value)
                upscaleConfig.OptiScaler.ResolutionScale = CSng(_optiScalerControls.ResolutionScale.Value)
            End If

            ' DLSS
            If _dlssControls IsNot Nothing Then
                upscaleConfig.DLSS.Enabled = _dlssControls.Enabled.Checked
                upscaleConfig.DLSS.AcceptedProprietaryWarning = _dlssControls.WarningAccepted.Checked
                upscaleConfig.DLSS.StreamlinePath = _dlssControls.StreamlinePath.Text
                upscaleConfig.DLSS.NVNGXPath = _dlssControls.NVNGXPath.Text
                upscaleConfig.DLSS.Mode = _dlssControls.Mode.SelectedItem?.ToString()
                upscaleConfig.DLSS.FrameGen = _dlssControls.FrameGen.SelectedItem?.ToString()
                upscaleConfig.DLSS.Quality = _dlssControls.Quality.SelectedItem?.ToString()
                upscaleConfig.DLSS.EnableHDR = _dlssControls.HDR.Checked
                upscaleConfig.DLSS.EnableReflex = _dlssControls.Reflex.Checked
                upscaleConfig.DLSS.Sharpness = CSng(_dlssControls.Sharpness.Value)
                upscaleConfig.DLSS.ResolutionScale = CSng(_dlssControls.ResolutionScale.Value)
                upscaleConfig.DLSS.EnableOverlay = _dlssControls.Overlay.Checked
            End If

            ' LowBudgetScaling
            If _lbsControls IsNot Nothing Then
                upscaleConfig.LowBudgetScaling.Enabled = _lbsControls.Enabled.Checked
                upscaleConfig.LowBudgetScaling.ScalerType = _lbsControls.Scaler.SelectedItem?.ToString()
                upscaleConfig.LowBudgetScaling.ScaleMode = _lbsControls.ScaleMode.SelectedItem?.ToString()
                upscaleConfig.LowBudgetScaling.FrameGen = _lbsControls.FrameGen.SelectedItem?.ToString()
                upscaleConfig.LowBudgetScaling.Multiplier = CInt(_lbsControls.Multiplier.Value)
                upscaleConfig.LowBudgetScaling.FlowScalePercent = CInt(_lbsControls.FlowScale.Value)
                upscaleConfig.LowBudgetScaling.Sync = _lbsControls.Sync.SelectedItem?.ToString()
                upscaleConfig.LowBudgetScaling.Sharpness = CInt(_lbsControls.Sharpness.Value)
                upscaleConfig.LowBudgetScaling.EnableCAS = _lbsControls.EnableCAS.Checked
                upscaleConfig.LowBudgetScaling.CASSharpness = CSng(_lbsControls.CASSharpness.Value)
                upscaleConfig.LowBudgetScaling.ShowFps = _lbsControls.ShowFps.Checked
            End If

            ' Map to generic — ONLY the active upscaler wins (ActiveUpscaler enum ensures mutual exclusion)
            If _magpieControls IsNot Nothing AndAlso _magpieControls.Enabled.Checked Then
                upscaleConfig.ActiveUpscaler = ActiveUpscaler.Magpie
                upscaleConfig.Mode = MapMagpieMode(upscaleConfig.Magpie.ScaleModel)
                upscaleConfig.Quality = MapMagpieQuality(upscaleConfig.Magpie.Quality)
                upscaleConfig.FrameGen = If(upscaleConfig.Magpie.EnableFrameGen, FrameGenMode.FSR3, FrameGenMode.Off)
                upscaleConfig.EnableHDR = upscaleConfig.Magpie.EnableHDR
                upscaleConfig.Sharpness = upscaleConfig.Magpie.Sharpness
            ElseIf _optiScalerControls IsNot Nothing AndAlso _optiScalerControls.Enabled.Checked Then
                upscaleConfig.ActiveUpscaler = ActiveUpscaler.OptiScaler
                upscaleConfig.Mode = MapOptiMode(upscaleConfig.OptiScaler.Upscaler)
                upscaleConfig.Quality = MapOptiQuality(upscaleConfig.OptiScaler.Quality)
                upscaleConfig.FrameGen = If(upscaleConfig.OptiScaler.FrameGen = "FSR3", FrameGenMode.FSR3, FrameGenMode.Off)
                upscaleConfig.EnableHDR = upscaleConfig.OptiScaler.EnableHDR
                upscaleConfig.Sharpness = upscaleConfig.OptiScaler.Sharpness
                upscaleConfig.CustomResolutionScale = upscaleConfig.OptiScaler.ResolutionScale
            ElseIf _dlssControls IsNot Nothing AndAlso _dlssControls.Enabled.Checked Then
                upscaleConfig.ActiveUpscaler = ActiveUpscaler.DLSS
                upscaleConfig.Mode = MapDLSSMode(upscaleConfig.DLSS.Mode)
                upscaleConfig.Quality = MapDLSSQuality(upscaleConfig.DLSS.Quality)
                upscaleConfig.FrameGen = If(upscaleConfig.DLSS.FrameGen = "DLSS 3 Frame Gen", FrameGenMode.FSR3, FrameGenMode.Off)
                upscaleConfig.EnableHDR = upscaleConfig.DLSS.EnableHDR
                upscaleConfig.Sharpness = upscaleConfig.DLSS.Sharpness
                upscaleConfig.CustomResolutionScale = upscaleConfig.DLSS.ResolutionScale
            ElseIf _lbsControls IsNot Nothing AndAlso _lbsControls.Enabled.Checked Then
                upscaleConfig.ActiveUpscaler = ActiveUpscaler.LowBudgetScaling
                Select Case upscaleConfig.LowBudgetScaling.ScalerType?.ToLower()
                    Case "fsr1" : upscaleConfig.Mode = UpscaleMode.FSR1
                    Case "nearest", "integer" : upscaleConfig.Mode = UpscaleMode.IntegerScaling
                    Case "bilinear" : upscaleConfig.Mode = UpscaleMode.Bilinear
                    Case "sharpbilinear" : upscaleConfig.Mode = UpscaleMode.SharpBilinear
                    Case "lanczos" : upscaleConfig.Mode = UpscaleMode.Lanczos3
                    Case "fsrcnnx" : upscaleConfig.Mode = UpscaleMode.FSR1
                    Case "anime4k" : upscaleConfig.Mode = UpscaleMode.FSR1
                    Case "ravu" : upscaleConfig.Mode = UpscaleMode.FSR1
                    Case "xbrz" : upscaleConfig.Mode = UpscaleMode.FSR1
                    Case "cas" : upscaleConfig.Mode = UpscaleMode.FSR1
                    Case Else : upscaleConfig.Mode = UpscaleMode.FSR1
                End Select
                upscaleConfig.FrameGen = If(upscaleConfig.LowBudgetScaling.FrameGen?.ToLower().Contains("blend") = True, FrameGenMode.Blend,
                                    If(upscaleConfig.LowBudgetScaling.FrameGen?.ToLower().Contains("motion") = True, FrameGenMode.MotionComp, FrameGenMode.Off))
            Else
                upscaleConfig.ActiveUpscaler = ActiveUpscaler.None
                upscaleConfig.Mode = UpscaleMode.Off
                upscaleConfig.FrameGen = FrameGenMode.Off
            End If

            ' OSD - update existing to preserve any hidden values
            If _osdControls IsNot Nothing Then
                upscaleConfig.OSD.Enabled = _osdControls.Enabled.Checked
                upscaleConfig.OSD.Position = _osdControls.Position.SelectedItem?.ToString()
                upscaleConfig.OSD.ShowFPS = _osdControls.ShowFPS.Checked
                upscaleConfig.OSD.ShowFrameTime = _osdControls.ShowFrameTime.Checked
                upscaleConfig.OSD.ShowGPUUsage = _osdControls.ShowGPUUsage.Checked
                upscaleConfig.OSD.ShowGPUTemp = _osdControls.ShowGPUTemp.Checked
                upscaleConfig.OSD.ShowGPUMemory = _osdControls.ShowGPUMemory.Checked
                upscaleConfig.OSD.ShowCPUUsage = _osdControls.ShowCPUUsage.Checked
                upscaleConfig.OSD.ShowRAMUsage = _osdControls.ShowRAMUsage.Checked
                upscaleConfig.OSD.ShowPowerPlan = _osdControls.ShowPowerPlan.Checked
                upscaleConfig.OSD.ShowTimerResolution = _osdControls.ShowTimerResolution.Checked
                upscaleConfig.OSD.ShowUpscaler = _osdControls.ShowUpscaler.Checked
                upscaleConfig.OSD.ShowFrameGen = _osdControls.ShowFrameGen.Checked
                upscaleConfig.OSD.FontSize = CInt(_osdControls.FontSize.Value)
                upscaleConfig.OSD.TextColor = _osdControls.TextColor.Text
                upscaleConfig.OSD.BackgroundColor = _osdControls.BackgroundColor.Text
                upscaleConfig.OSD.UpdateIntervalMs = CInt(_osdControls.UpdateIntervalMs.Value)
                upscaleConfig.OSD.FadeOnFocusLoss = _osdControls.FadeOnFocusLoss.Checked
                upscaleConfig.OSD.ToggleHotkey = _osdControls.ToggleHotkey.Text
            End If

            Return New GameProfile With {
                .Name = txtName.Text.Trim(),
                .ExecutableNames = txtExecutables.Text.Split(","c).Select(Function(s) s.Trim()).Where(Function(s) Not String.IsNullOrEmpty(s)).ToList(),
                .PowerPlanGuid = GetPowerPlanGuid(cmbPowerPlan.SelectedItem?.ToString()),
                .PriorityClass = CType([Enum].Parse(GetType(ProcessPriorityClass), cmbPriority.SelectedItem?.ToString()), ProcessPriorityClass),
                .CPUAffinity = affinity,
                .EnableZeroHook = chkZeroHook.Checked,
                .EnableTimerResolution = chkTimer.Checked,
                .RGBEnabled = chkRGB.Checked,
                .WindowClassNames = If(_editingProfile?.WindowClassNames IsNot Nothing, New List(Of String)(_editingProfile.WindowClassNames), New List(Of String)()),
                .ProcessTargets = If(_editingProfile?.ProcessTargets IsNot Nothing, New List(Of String)(_editingProfile.ProcessTargets), New List(Of String)()),
                .ServiceOverrides = svcOverrides,
                .RegistryOverrides = regOverrides,
                .Upscaling = upscaleConfig,
                .ApplyGeneralSettings = chkGeneralEnabled.Checked,
                .ApplyServiceOverrides = chkServicesEnabled.Checked,
                .ApplyRegistryOverrides = chkRegistryEnabled.Checked
            }
        End Function

        ' ===== Mapping helpers =====
        Private Function MapMagpieMode(model As String) As UpscaleMode
            If String.IsNullOrWhiteSpace(model) Then Return UpscaleMode.FSR2
            Dim lower = model.ToLower()
            If lower.Contains("fsr3") OrElse lower.Contains("fsr 3") Then Return UpscaleMode.FSR3
            If lower.Contains("fsr2") OrElse lower.Contains("fsr 2") Then Return UpscaleMode.FSR2
            If lower.Contains("xess") Then Return UpscaleMode.XeSS
            If lower.Contains("bicubic") Then Return UpscaleMode.IntegerScaling
            If lower.Contains("anime4k") Then Return UpscaleMode.IntegerScaling
            Return UpscaleMode.FSR2
        End Function

        Private Function MapMagpieQuality(quality As String) As UpscaleQuality
            If String.IsNullOrWhiteSpace(quality) Then Return UpscaleQuality.Balanced
            Dim lower = quality.ToLower()
            If lower.Contains("ultra") AndAlso lower.Contains("quality") Then Return UpscaleQuality.UltraQuality
            If lower.Contains("quality") Then Return UpscaleQuality.Quality
            If lower.Contains("balanced") Then Return UpscaleQuality.Balanced
            If lower.Contains("performance") AndAlso Not lower.Contains("ultra") Then Return UpscaleQuality.Performance
            If lower.Contains("ultra") AndAlso lower.Contains("performance") Then Return UpscaleQuality.UltraPerformance
            Return UpscaleQuality.Balanced
        End Function

        Private Function MapOptiMode(upscaler As String) As UpscaleMode
            If String.IsNullOrWhiteSpace(upscaler) Then Return UpscaleMode.FSR2
            Dim lower = upscaler.ToLower()
            If lower.Contains("fsr2") Then Return UpscaleMode.FSR2
            If lower.Contains("fsr3") Then Return UpscaleMode.FSR3
            If lower.Contains("xess") Then Return UpscaleMode.XeSS
            ' DLSS via OptiScaler uses native Vulkan layer's FSR path, not XeSS
            If lower.Contains("dlss") Then Return UpscaleMode.FSR2
            Return UpscaleMode.FSR2
        End Function

        Private Function MapOptiQuality(quality As String) As UpscaleQuality
            If String.IsNullOrWhiteSpace(quality) Then Return UpscaleQuality.Balanced
            Dim lower = quality.ToLower()
            If lower.Contains("ultra") AndAlso lower.Contains("quality") Then Return UpscaleQuality.UltraQuality
            If lower.Contains("quality") Then Return UpscaleQuality.Quality
            If lower.Contains("balanced") Then Return UpscaleQuality.Balanced
            If lower.Contains("performance") AndAlso Not lower.Contains("ultra") Then Return UpscaleQuality.Performance
            If lower.Contains("ultra") AndAlso lower.Contains("performance") Then Return UpscaleQuality.UltraPerformance
            Return UpscaleQuality.Balanced
        End Function

        Private Function MapDLSSMode(mode As String) As UpscaleMode
            If String.IsNullOrWhiteSpace(mode) Then Return UpscaleMode.FSR2
            Dim lower = mode.ToLower()
            If lower.Contains("dlss3") OrElse lower.Contains("dlss 3") Then Return UpscaleMode.FSR3 ' Reuse FSR3 enum
            If lower.Contains("dlss2") OrElse lower.Contains("dlss 2") Then Return UpscaleMode.FSR2
            If lower.Contains("dlaa") Then Return UpscaleMode.FSR2
            Return UpscaleMode.FSR2
        End Function

        Private Function MapDLSSQuality(quality As String) As UpscaleQuality
            If String.IsNullOrWhiteSpace(quality) Then Return UpscaleQuality.Balanced
            Dim lower = quality.ToLower()
            If lower.Contains("ultra") AndAlso lower.Contains("quality") Then Return UpscaleQuality.UltraQuality
            If lower.Contains("quality") Then Return UpscaleQuality.Quality
            If lower.Contains("balanced") Then Return UpscaleQuality.Balanced
            If lower.Contains("performance") AndAlso Not lower.Contains("ultra") Then Return UpscaleQuality.Performance
            If lower.Contains("ultra") AndAlso lower.Contains("performance") Then Return UpscaleQuality.UltraPerformance
            If lower.Contains("dlaa") Then Return UpscaleQuality.UltraQuality
            Return UpscaleQuality.Balanced
        End Function

        ' ===== LowBudgetScaling Mapping Helpers =====
        Private Function MapLBSScaler(scaler As String) As UpscaleMode
            If String.IsNullOrWhiteSpace(scaler) Then Return UpscaleMode.FSR1
            Dim lower = scaler.ToLower()
            If lower.Contains("fsr1") Then Return UpscaleMode.FSR1
            If lower.Contains("nearest") OrElse lower.Contains("integer") Then Return UpscaleMode.IntegerScaling
            If lower.Contains("bilinear") AndAlso lower.Contains("sharp") Then Return UpscaleMode.SharpBilinear
            If lower.Contains("bilinear") Then Return UpscaleMode.Bilinear
            If lower.Contains("lanczos") Then Return UpscaleMode.Lanczos3
            If lower.Contains("fsrcnnx") Then Return UpscaleMode.FSR1
            If lower.Contains("anime4k") Then Return UpscaleMode.FSR1
            If lower.Contains("ravu") Then Return UpscaleMode.FSR1
            If lower.Contains("xbrz") Then Return UpscaleMode.FSR1
            If lower.Contains("cas") Then Return UpscaleMode.FSR1
            Return UpscaleMode.FSR1
        End Function

        Private Function MapLBSScaleMode(mode As String) As String
            If String.IsNullOrWhiteSpace(mode) Then Return "AspectFit"
            Dim lower = mode.ToLower()
            If lower.Contains("stretch") Then Return "Stretch"
            If lower.Contains("integer") Then Return "IntegerScale"
            Return "AspectFit"
        End Function

        Private Function MapLBSFrameGen(fg As String) As FrameGenMode
            If String.IsNullOrWhiteSpace(fg) Then Return FrameGenMode.Off
            Dim lower = fg.ToLower()
            If lower.Contains("motion") Then Return FrameGenMode.MotionComp
            If lower.Contains("blend") Then Return FrameGenMode.Blend
            Return FrameGenMode.Off
        End Function

        Private Function MapLBSSync(sync As String) As SyncMode
            If String.IsNullOrWhiteSpace(sync) Then Return SyncMode.Off
            Dim lower = sync.ToLower()
            If lower.Contains("standard") OrElse lower.Contains("dwm") Then Return SyncMode.Standard
            If lower.Contains("vsync") OrElse lower.Contains("present=1") Then Return SyncMode.VSync
            Return SyncMode.Off
        End Function

    End Class

    ''' <summary>Dialog to select services from gaming list</summary>
    Public Class ServiceSelectorDialog
        Inherits Form

        Public ReadOnly Property SelectedServices As List(Of ServiceTarget)

        Public Sub New(availableServices As List(Of ServiceTarget))
            SelectedServices = New List(Of ServiceTarget)()
            Me.Text = "Dienste auswählen"
            Me.Size = New Size(500, 400)
            Me.StartPosition = FormStartPosition.CenterParent
            Me.FormBorderStyle = FormBorderStyle.FixedDialog
            Me.BackColor = Color.FromArgb(24, 24, 30)
            Me.ForeColor = Color.White

            Dim dgv As New DataGridView With {
                .Dock = DockStyle.Fill,
                .BackgroundColor = Color.FromArgb(24, 24, 30),
                .BorderStyle = BorderStyle.None,
                .GridColor = Color.FromArgb(40, 40, 50),
                .EnableHeadersVisualStyles = False,
                .ColumnHeadersDefaultCellStyle = New DataGridViewCellStyle With {
                    .BackColor = Color.FromArgb(30, 30, 38), .ForeColor = Color.White,
                    .Font = New Font("Segoe UI", 9, FontStyle.Bold), .Padding = New Padding(5)
                },
                .DefaultCellStyle = New DataGridViewCellStyle With {
                    .BackColor = Color.FromArgb(24, 24, 30), .ForeColor = Color.White,
                    .Font = New Font("Segoe UI", 8.5F), .Padding = New Padding(5),
                    .SelectionBackColor = Color.FromArgb(180, 100, 255)
                },
                .RowHeadersVisible = False,
                .AllowUserToAddRows = False,
                .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                .MultiSelect = True
            }
            dgv.Columns.AddRange({
                New DataGridViewCheckBoxColumn With {.Name = "Select", .HeaderText = "☑", .Width = 40},
                New DataGridViewTextBoxColumn With {.Name = "Name", .HeaderText = "Dienstname", .Width = 150, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "DisplayName", .HeaderText = "Anzeigename", .Width = 180, .ReadOnly = True},
                New DataGridViewTextBoxColumn With {.Name = "Description", .HeaderText = "Beschreibung", .Width = 250, .ReadOnly = True}
            })
            For Each svc In availableServices
                dgv.Rows.Add(False, svc.Name, svc.DisplayName, svc.Description)
            Next

            Dim btnOk = New Button With {.Text = "OK", .Location = New Point(300, 330), .Size = New Size(100, 32), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(0, 170, 90), .ForeColor = Color.White, .DialogResult = DialogResult.OK}
            Dim btnCancel = New Button With {.Text = "Abbrechen", .Location = New Point(190, 330), .Size = New Size(100, 32), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(70, 70, 85), .ForeColor = Color.White, .DialogResult = DialogResult.Cancel}

            Dim pnlBtns As New Panel With {.Dock = DockStyle.Bottom, .Height = 50}
            pnlBtns.Controls.AddRange({btnOk, btnCancel})

            Me.Controls.AddRange({dgv, pnlBtns})
            Me.AcceptButton = btnOk
            Me.CancelButton = btnCancel

            AddHandler btnOk.Click, Sub()
                                        For Each row As DataGridViewRow In dgv.Rows
                                            If CBool(row.Cells("Select").Value) Then
                                                Dim svcName = row.Cells("Name").Value?.ToString()
                                                Dim svc = availableServices.FirstOrDefault(Function(s) s.Name = svcName)
                                                If svc IsNot Nothing Then SelectedServices.Add(svc)
                                            End If
                                        Next
                                    End Sub
        End Sub

    End Class

End Namespace
