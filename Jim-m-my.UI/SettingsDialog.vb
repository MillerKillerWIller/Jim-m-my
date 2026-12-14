Imports System
Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms
Imports Jim_m_my.Core

Namespace Jim_m_my.UI

    ''' <summary>
    ''' Dialog for configuring Jim-m-my application settings including data directory,
    ''' startup behavior, guard mode interval, log level, and auto-admin task.
    ''' </summary>
    Public Class SettingsDialog
        Inherits Form

        Private txtDataDir As TextBox
        Private chkAutoAdmin As CheckBox
        Private chkStartMinimized As CheckBox
        Private chkMinimizeToTray As CheckBox
        Private chkAutoBoost As CheckBox
        Private cmbLogLevel As ComboBox
        Private numGuardInterval As NumericUpDown
        Private Const AutoAdminTaskName As String = "Jim-m-my_AutoAdmin"

        ''' <summary>
        ''' Initializes a new instance of the <see cref="SettingsDialog"/> class.
        ''' </summary>
        Public Sub New()
            InitializeComponent()
            LoadSettings()
        End Sub

        ''' <summary>
        ''' Initializes the dialog components and layout.
        ''' </summary>
        Private Sub InitializeComponent()
            Me.Text = "Jim-m-my - Einstellungen"
            Me.Size = New Size(600, 550)
            Me.MinimumSize = New Size(600, 550)
            Me.StartPosition = FormStartPosition.CenterParent
            Me.FormBorderStyle = FormBorderStyle.FixedDialog
            Me.MaximizeBox = False
            Me.MinimizeBox = False
            Me.BackColor = Color.FromArgb(24, 24, 30)
            Me.ForeColor = Color.White
            Me.Font = New Font("Segoe UI", 9F)

            ' Main layout using TableLayoutPanel
            Dim pnlMain As New TableLayoutPanel With {
                .Dock = DockStyle.Fill,
                .ColumnCount = 1,
                .RowCount = 3,
                .BackColor = Color.Transparent,
                .Padding = New Padding(20)
            }
            pnlMain.RowStyles.Add(New RowStyle(SizeType.Percent, 100))  ' Content area
            pnlMain.RowStyles.Add(New RowStyle(SizeType.AutoSize))       ' Buttons
            pnlMain.RowStyles.Add(New RowStyle(SizeType.Absolute, 10))   ' Bottom margin

            ' Content area with scroll
            Dim pnlContent As New Panel With {
                .Dock = DockStyle.Fill,
                .AutoScroll = True,
                .BackColor = Color.Transparent
            }

            Dim pnlFields As New TableLayoutPanel With {
                .ColumnCount = 2,
                .RowCount = 8,
                .AutoSize = True,
                .BackColor = Color.Transparent,
                .GrowStyle = TableLayoutPanelGrowStyle.AddRows
            }
            pnlFields.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
            pnlFields.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))

            Dim row As Integer = 0

            ' Section: Allgemein
            Dim lblSectionGeneral = New Label With {
                .Text = "Allgemein",
                .Font = New Font("Segoe UI", 10, FontStyle.Bold),
                .ForeColor = Color.FromArgb(0, 200, 120),
                .AutoSize = True,
                .Margin = New Padding(0, 0, 0, 10)
            }
            pnlFields.Controls.Add(lblSectionGeneral, 0, row)
            pnlFields.SetColumnSpan(lblSectionGeneral, 2)
            row += 1

            ' Data Directory
            Dim lblDataDir = New Label With {.Text = "Datenverzeichnis:", .AutoSize = True, .ForeColor = Color.Silver, .Margin = New Padding(0, 5, 10, 5)}
            txtDataDir = New TextBox With {.BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .ReadOnly = True, .Anchor = AnchorStyles.Left Or AnchorStyles.Right, .Margin = New Padding(0, 2, 5, 5)}
            Dim btnBrowse = New Button With {.Text = "📁", .Size = New Size(34, 27), .FlatStyle = FlatStyle.Flat, .BackColor = Color.FromArgb(60, 60, 75), .ForeColor = Color.White, .Margin = New Padding(0, 2, 0, 5)}
            AddHandler btnBrowse.Click, AddressOf BtnBrowse_Click

            Dim pnlDataDir As New FlowLayoutPanel With {
                .AutoSize = True,
                .FlowDirection = FlowDirection.LeftToRight,
                .WrapContents = False,
                .Anchor = AnchorStyles.Left Or AnchorStyles.Right,
                .Margin = New Padding(0, 2, 0, 5)
            }
            pnlDataDir.Controls.Add(txtDataDir)
            pnlDataDir.Controls.Add(btnBrowse)

            pnlFields.Controls.Add(lblDataDir, 0, row)
            pnlFields.Controls.Add(pnlDataDir, 1, row)
            row += 1

            ' Checkboxes
            chkAutoAdmin = New CheckBox With {.Text = "Als Administrator beim Systemstart (Auto-Admin)", .AutoSize = True, .ForeColor = Color.White, .Margin = New Padding(0, 2, 0, 2)}
            pnlFields.Controls.Add(New Label(), 0, row) ' Empty label for alignment
            pnlFields.Controls.Add(chkAutoAdmin, 1, row)
            row += 1

            chkStartMinimized = New CheckBox With {.Text = "Minimiert starten", .AutoSize = True, .ForeColor = Color.White, .Margin = New Padding(0, 2, 0, 2)}
            pnlFields.Controls.Add(New Label(), 0, row)
            pnlFields.Controls.Add(chkStartMinimized, 1, row)
            row += 1

            chkMinimizeToTray = New CheckBox With {.Text = "In Tray minimieren statt schließen", .AutoSize = True, .ForeColor = Color.White, .Margin = New Padding(0, 2, 0, 2)}
            pnlFields.Controls.Add(New Label(), 0, row)
            pnlFields.Controls.Add(chkMinimizeToTray, 1, row)
            row += 1

            chkAutoBoost = New CheckBox With {.Text = "Auto-Boost beim Start von Jim-m-my (experimentell)", .AutoSize = True, .ForeColor = Color.White, .Margin = New Padding(0, 2, 0, 12)}
            pnlFields.Controls.Add(New Label(), 0, row)
            pnlFields.Controls.Add(chkAutoBoost, 1, row)
            row += 1

            ' Section: Wächter-Modus
            Dim lblSectionGuard = New Label With {
                .Text = "Wächter-Modus",
                .Font = New Font("Segoe UI", 10, FontStyle.Bold),
                .ForeColor = Color.FromArgb(0, 200, 120),
                .AutoSize = True,
                .Margin = New Padding(0, 10, 0, 10)
            }
            pnlFields.Controls.Add(lblSectionGuard, 0, row)
            pnlFields.SetColumnSpan(lblSectionGuard, 2)
            row += 1

            Dim lblGuardInterval = New Label With {.Text = "Prüfintervall (ms):", .AutoSize = True, .ForeColor = Color.Silver, .Margin = New Padding(0, 5, 10, 5)}
            numGuardInterval = New NumericUpDown With {.Width = 100, .Minimum = 1000, .Maximum = 30000, .Value = 3000, .Increment = 500, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Margin = New Padding(0, 2, 0, 5)}
            pnlFields.Controls.Add(lblGuardInterval, 0, row)
            pnlFields.Controls.Add(numGuardInterval, 1, row)
            row += 1

            ' Section: Logging
            Dim lblSectionLog = New Label With {
                .Text = "Logging",
                .Font = New Font("Segoe UI", 10, FontStyle.Bold),
                .ForeColor = Color.FromArgb(0, 200, 120),
                .AutoSize = True,
                .Margin = New Padding(0, 10, 0, 10)
            }
            pnlFields.Controls.Add(lblSectionLog, 0, row)
            pnlFields.SetColumnSpan(lblSectionLog, 2)
            row += 1

            Dim lblLogLevel = New Label With {.Text = "Log-Level:", .AutoSize = True, .ForeColor = Color.Silver, .Margin = New Padding(0, 5, 10, 5)}
            cmbLogLevel = New ComboBox With {.Width = 400, .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = Color.FromArgb(35, 35, 42), .ForeColor = Color.White, .Margin = New Padding(0, 2, 0, 5)}
            cmbLogLevel.Items.AddRange(New Object() {"Debug", "Info", "Warning", "Error"})
            cmbLogLevel.SelectedIndex = 1
            pnlFields.Controls.Add(lblLogLevel, 0, row)
            pnlFields.Controls.Add(cmbLogLevel, 1, row)
            row += 1

            pnlContent.Controls.Add(pnlFields)
            pnlMain.Controls.Add(pnlContent, 0, 0)

            ' Buttons row
            Dim pnlButtons As New FlowLayoutPanel With {
                .Dock = DockStyle.Fill,
                .FlowDirection = FlowDirection.RightToLeft,
                .AutoSize = True,
                .Padding = New Padding(0, 10, 0, 10),
                .BackColor = Color.Transparent,
                .Margin = New Padding(20, 0, 20, 0)
            }

            Dim btnOk = New Button With {
                .Text = "OK",
                .Size = New Size(100, 36),
                .FlatStyle = FlatStyle.Flat,
                .BackColor = Color.FromArgb(0, 170, 90),
                .ForeColor = Color.White,
                .Font = New Font("Segoe UI", 9, FontStyle.Bold),
                .DialogResult = DialogResult.OK,
                .Margin = New Padding(5, 0, 0, 0)
            }
            Dim btnCancel = New Button With {
                .Text = "Abbrechen",
                .Size = New Size(100, 36),
                .FlatStyle = FlatStyle.Flat,
                .BackColor = Color.FromArgb(70, 70, 85),
                .ForeColor = Color.White,
                .DialogResult = DialogResult.Cancel,
                .Margin = New Padding(5, 0, 0, 0)
            }

            ' Add OK first (will be rightmost), then Cancel
            pnlButtons.Controls.Add(btnOk)
            pnlButtons.Controls.Add(btnCancel)

            pnlMain.Controls.Add(pnlButtons, 0, 1)

            Me.Controls.Add(pnlMain)
            Me.AcceptButton = btnOk
            Me.CancelButton = btnCancel
        End Sub

        ''' <summary>
        ''' Adds a section header label to the dialog.
        ''' </summary>
        ''' <param name="title">The section title text.</param>
        ''' <param name="y">The vertical position to place the label.</param>
        ''' <returns>The next available Y position after the section header.</returns>
        Private Function AddSection(title As String, y As Integer) As Integer
            Dim lbl = New Label With {.Text = title, .Font = New Font("Segoe UI", 10, FontStyle.Bold), .ForeColor = Color.FromArgb(0, 200, 120), .Location = New Point(20, y), .AutoSize = True}
            Me.Controls.Add(lbl)
            Return y + 30
        End Function

        ''' <summary>
        ''' Adds a labeled field (label + control) to the dialog.
        ''' </summary>
        ''' <param name="labelText">The label text.</param>
        ''' <param name="control">The control to place next to the label.</param>
        ''' <param name="y">The vertical position to start the field.</param>
        ''' <returns>The next available Y position after the field.</returns>
        Private Function AddField(labelText As String, control As Control, y As Integer) As Integer
            Dim lbl = New Label With {.Text = labelText, .Location = New Point(20, y + 3), .AutoSize = True, .ForeColor = Color.Silver}
            control.Location = New Point(20, y + 25)
            Me.Controls.AddRange({lbl, control})
            Return y + 55
        End Function

        ''' <summary>
        ''' Adds a checkbox to the dialog.
        ''' </summary>
        ''' <param name="text">The checkbox text.</param>
        ''' <param name="chk">The checkbox control to configure and add.</param>
        ''' <param name="y">The vertical position to place the checkbox.</param>
        ''' <returns>The next available Y position after the checkbox.</returns>
        Private Function AddCheckBox(text As String, chk As CheckBox, y As Integer) As Integer
            chk.Text = text
            chk.Location = New Point(20, y)
            chk.AutoSize = True
            chk.ForeColor = Color.White
            Me.Controls.Add(chk)
            Return y + 28
        End Function

        ''' <summary>
        ''' Handles the browse button click to select a data directory.
        ''' </summary>
        Private Sub BtnBrowse_Click(sender As Object, e As EventArgs)
            Using fbd As New FolderBrowserDialog With {.Description = "Datenverzeichnis wählen"}
                If fbd.ShowDialog(Me) = DialogResult.OK Then
                    txtDataDir.Text = fbd.SelectedPath
                End If
            End Using
        End Sub

        ''' <summary>
        ''' Loads settings from the AppSettingsStore and populates the dialog controls.
        ''' </summary>
        Private Sub LoadSettings()
            Dim settings = AppSettingsStore.Load()
            Dim defaultDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jim-m-my")
            txtDataDir.Text = If(String.IsNullOrWhiteSpace(settings.DataDir), defaultDataDir, settings.DataDir)
            chkStartMinimized.Checked = settings.StartMinimized
            chkMinimizeToTray.Checked = settings.MinimizeToTray
            chkAutoBoost.Checked = settings.AutoBoostOnGameLaunch
            numGuardInterval.Value = Math.Clamp(settings.GuardIntervalMs, CInt(numGuardInterval.Minimum), CInt(numGuardInterval.Maximum))
            cmbLogLevel.SelectedIndex = Math.Clamp(CInt(settings.LogLevel), 0, cmbLogLevel.Items.Count - 1)
            chkAutoAdmin.Checked = CheckAutoAdminTask()
        End Sub

        ''' <summary>
        ''' Checks if the auto-admin scheduled task exists.
        ''' </summary>
        ''' <returns>True if the task exists, False otherwise.</returns>
        Private Function CheckAutoAdminTask() As Boolean
            Try
                Dim psi As New ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe")) With {.CreateNoWindow = True, .UseShellExecute = False}
                psi.ArgumentList.Add("/query")
                psi.ArgumentList.Add("/tn")
                psi.ArgumentList.Add(AutoAdminTaskName)
                Using proc = Process.Start(psi)
                    proc.WaitForExit(2000)
                    Return proc.ExitCode = 0
                End Using
            Catch
                Return False
            End Try
        End Function

        ''' <summary>
        ''' Handles form closing to save settings when OK is clicked.
        ''' </summary>
        Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
            If Me.DialogResult = DialogResult.OK Then
                If Not SaveSettings() Then
                    e.Cancel = True
                    Me.DialogResult = DialogResult.None
                    Return
                End If
            End If
            MyBase.OnFormClosing(e)
        End Sub

        ''' <summary>
        ''' Validates and saves the current settings to the AppSettingsStore.
        ''' </summary>
        ''' <returns>True if settings were saved successfully, False if validation failed.</returns>
        Private Function SaveSettings() As Boolean
            If Not AppSettingsStore.IsAllowedDataDir(txtDataDir.Text) Then
                MessageBox.Show("Das Datenverzeichnis muss unter LocalAppData, AppData oder ProgramData liegen.",
                                "Jim-m-my", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return False
            End If

            If chkAutoAdmin.Checked AndAlso Not IsExecutableInProtectedLocation() Then
                MessageBox.Show("Der Auto-Admin-Task ist nur erlaubt, wenn Jim-m-my unter Program Files oder Windows installiert ist. " &
                                "Aus einem benutzerbeschreibbaren Ordner könnte die EXE ersetzt werden.",
                                "Jim-m-my", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                chkAutoAdmin.Checked = False
            End If

            Dim settings = AppSettingsStore.Load()
            settings.DataDir = txtDataDir.Text
            settings.AutoAdminEnabled = chkAutoAdmin.Checked
            settings.StartMinimized = chkStartMinimized.Checked
            settings.MinimizeToTray = chkMinimizeToTray.Checked
            settings.AutoBoostOnGameLaunch = chkAutoBoost.Checked
            settings.GuardIntervalMs = CInt(numGuardInterval.Value)
            settings.LogLevel = CType(cmbLogLevel.SelectedIndex, LogLevel)
            AppSettingsStore.Save(settings)
            ApplyAutoAdminTask(chkAutoAdmin.Checked)
            Return True
        End Function

        ''' <summary>
        ''' Checks if the executable is located in a protected system folder (Program Files, Windows).
        ''' </summary>
        ''' <returns>True if in a protected location, False otherwise.</returns>
        Private Shared Function IsExecutableInProtectedLocation() As Boolean
            Try
                Dim exe = Path.GetFullPath(Application.ExecutablePath)
                Dim folders = {
                    Environment.SpecialFolder.ProgramFiles,
                    Environment.SpecialFolder.ProgramFilesX86,
                    Environment.SpecialFolder.Windows
                }
                For Each folder In folders
                    Dim root = Path.GetFullPath(Environment.GetFolderPath(folder)).TrimEnd(
                        Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    If Not String.IsNullOrWhiteSpace(root) AndAlso
                       exe.StartsWith(root & Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) Then
                        Return True
                    End If
                Next
            Catch
            End Try
            Return False
        End Function

        ''' <summary>
        ''' Creates or deletes the auto-admin scheduled task.
        ''' </summary>
        ''' <param name="enabled">True to create the task, False to delete it.</param>
        Private Sub ApplyAutoAdminTask(enabled As Boolean)
            If enabled AndAlso Not IsExecutableInProtectedLocation() Then Return
            Try
                Dim psi As New ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe")) With {.CreateNoWindow = True, .UseShellExecute = False}
                If enabled Then
                    psi.ArgumentList.Add("/create")
                    psi.ArgumentList.Add("/tn")
                    psi.ArgumentList.Add(AutoAdminTaskName)
                    psi.ArgumentList.Add("/tr")
                    psi.ArgumentList.Add($"""{Application.ExecutablePath}""")
                    psi.ArgumentList.Add("/sc")
                    psi.ArgumentList.Add("onlogon")
                    psi.ArgumentList.Add("/rl")
                    psi.ArgumentList.Add("highest")
                    psi.ArgumentList.Add("/f")
                Else
                    psi.ArgumentList.Add("/delete")
                    psi.ArgumentList.Add("/tn")
                    psi.ArgumentList.Add(AutoAdminTaskName)
                    psi.ArgumentList.Add("/f")
                End If
                Using proc = Process.Start(psi)
                    proc.WaitForExit(5000)
                    If proc.ExitCode <> 0 Then
                        MessageBox.Show($"Der Auto-Admin-Task konnte nicht {(If(enabled, "angelegt", "gelöscht"))} werden (schtasks Exitcode {proc.ExitCode}).",
                                        "Jim-m-my", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                    End If
                End Using
            Catch ex As Exception
                MessageBox.Show($"Auto-Admin-Task konnte nicht geändert werden: {ex.Message}",
                                "Jim-m-my", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            End Try
        End Sub

    End Class

End Namespace
