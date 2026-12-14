Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms
Imports Jim_m_my.Core

Namespace Jim_m_my.UI.Modules

    ''' <summary>Gaming Performance Monitor - real-time CPU/RAM/GPU/Disk/Net metrics with charts and CSV export.</summary>
    Public Class ModulePerformanceMonitor
        Inherits UserControl

        Private ReadOnly _perfMonitor As PerformanceMonitor

        Private pnlMetrics As Panel
        Private pnlCharts As Panel
        Private lstLog As ListBox
        Private btnStartMonitor As Button
        Private btnStopMonitor As Button
        Private btnExportData As Button
        Private cmbInterval As ComboBox
        Private lblCPU As Label
        Private lblRAM As Label
        Private lblGPU As Label
        Private lblDisk As Label
        Private lblNet As Label
        Private lblTimer As Label
        Private lblPowerPlan As Label
        Private lblGame As Label
        Private pgbCPU As ProgressBar
        Private pgbRAM As ProgressBar
        Private pgbGPU As ProgressBar
        Private historyCPU As New List(Of Single)
        Private historyRAM As New List(Of Single)
        Private historyGPU As New List(Of Single)
        Private ReadOnly historySnapshots As New List(Of PerformanceSnapshot)
        Private maxHistory As Integer = 120
        Private _gpuAvailable As Boolean = False

        ''' <summary>Initializes a new instance with the given PerformanceMonitor.</summary>
        Public Sub New(perfMonitor As PerformanceMonitor)
            _perfMonitor = perfMonitor
            InitializeComponent()
        End Sub

        Private Sub InitializeComponent()
            Me.Dock = DockStyle.Fill
            Me.BackColor = ModernTheme.BgPrimary
            Me.Padding = New Padding(ModernTheme.Space5)

            Dim pnlMain As New TableLayoutPanel With {
                .Dock = DockStyle.Fill,
                .ColumnCount = 2,
                .RowCount = 1,
                .BackColor = Color.Transparent
            }
            pnlMain.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 60))
            pnlMain.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 40))

            ' Left: Metrics + Charts
            Dim pnlLeft As New Panel With {
                .Dock = DockStyle.Fill,
                .Padding = New Padding(0, 0, ModernTheme.Space4, 0)
            }

            ' Header
            Dim lblTitle As New Label With {
                .Text = "📊 Gaming Performance Monitor",
                .Font = ModernTheme.FontHeadingL,
                .ForeColor = ModernTheme.AccentSecondary,
                .Location = New Point(0, 0),
                .AutoSize = True
            }
            pnlLeft.Controls.Add(lblTitle)

            ' Metric Cards
            pnlMetrics = CreateMetricsPanel()
            pnlMetrics.Location = New Point(0, ModernTheme.Space3)
            pnlLeft.Controls.Add(pnlMetrics)

            ' Charts
            pnlCharts = New BufferedPanel With {
                .Location = New Point(0, pnlMetrics.Bottom + ModernTheme.Space3),
                .Size = New Size(600, 300),
                .BackColor = ModernTheme.BgSecondary,
                .Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
            }
            AddHandler pnlCharts.Paint, AddressOf PnlCharts_Paint
            pnlLeft.Controls.Add(pnlCharts)

            ' Controls
            Dim pnlControls As New Panel With {
                .Location = New Point(0, pnlCharts.Bottom + ModernTheme.Space3),
                .Height = 50,
                .Anchor = AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
            }

            Dim lblInterval As New Label With {.Text = "Intervall:", .Location = New Point(0, 12), .AutoSize = True, .ForeColor = ModernTheme.TextSecondary}
            cmbInterval = New ComboBox With {.Location = New Point(65, 8), .Size = New Size(120, 25), .DropDownStyle = ComboBoxStyle.DropDownList, .BackColor = ModernTheme.BgTertiary, .ForeColor = ModernTheme.TextPrimary}
            cmbInterval.Items.AddRange(New Object() {"500ms", "1s", "2s", "5s", "10s"})
            cmbInterval.SelectedIndex = 1
            AddHandler cmbInterval.SelectedIndexChanged, AddressOf CmbInterval_SelectedIndexChanged

            btnStartMonitor = New ModernButton With {
                .Text = "▶ START",
                .ButtonVariant = ModernTheme.ButtonVariant.Primary,
                .Size = New Size(85, 30),
                .Location = New Point(200, 8),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontBodyS
            }
            AddHandler btnStartMonitor.Click, AddressOf BtnStartMonitor_Click

            btnStopMonitor = New ModernButton With {
                .Text = "⏹ STOP",
                .ButtonVariant = ModernTheme.ButtonVariant.Danger,
                .Size = New Size(85, 30),
                .Location = New Point(300, 8),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontBodyS,
                .Enabled = False
            }
            AddHandler btnStopMonitor.Click, AddressOf BtnStopMonitor_Click

            btnExportData = New ModernButton With {
                .Text = "📤 EXPORT",
                .ButtonVariant = ModernTheme.ButtonVariant.Secondary,
                .Size = New Size(85, 30),
                .Location = New Point(390, 8),
                .CornerRadius = ModernTheme.RadiusMd,
                .Font = ModernTheme.FontBodyS
            }
            AddHandler btnExportData.Click, AddressOf BtnExportData_Click

            pnlControls.Controls.AddRange({lblInterval, cmbInterval, btnStartMonitor, btnStopMonitor, btnExportData})
            pnlLeft.Controls.Add(pnlControls)

            ' Right: Log
            Dim pnlRight As New Panel With {
                .Dock = DockStyle.Fill,
                .Padding = New Padding(ModernTheme.Space4, 0, 0, 0)
            }

            Dim lblLogTitle As New Label With {
                .Text = "📋 Performance Log",
                .Font = ModernTheme.FontHeadingM,
                .ForeColor = ModernTheme.AccentSecondary,
                .Location = New Point(0, 0),
                .AutoSize = True
            }

            lstLog = New ListBox With {
                .Location = New Point(0, 35),
                .Size = New Size(pnlRight.Width - 20, pnlRight.Height - 45),
                .BackColor = ModernTheme.BgPrimary,
                .ForeColor = ModernTheme.AccentPrimary,
                .BorderStyle = BorderStyle.FixedSingle,
                .Font = ModernTheme.FontMonoSm,
                .ItemHeight = 20,
                .Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
            }
            ModernTheme.StyleListBox(lstLog)

            pnlRight.Controls.AddRange({lblLogTitle, lstLog})

            pnlMain.Controls.Add(pnlLeft, 0, 0)
            pnlMain.Controls.Add(pnlRight, 1, 0)
            Me.Controls.Add(pnlMain)

            ' Subscribe to metrics
            AddHandler _perfMonitor.MetricsUpdated, AddressOf OnMetricsUpdated
        End Sub

        ''' <summary>Creates the metrics panel with CPU, RAM, GPU, Disk, Network, Timer, Power Plan, Game cards.</summary>
        Private Function CreateMetricsPanel() As Panel
            Dim pnl = New Panel With {
                .Size = New Size(600, 200),
                .BackColor = Color.Transparent
            }

            lblCPU = New Label() : pgbCPU = New ProgressBar()
            lblRAM = New Label() : pgbRAM = New ProgressBar()
            lblGPU = New Label() : pgbGPU = New ProgressBar()
            lblDisk = New Label() : lblNet = New Label() : lblTimer = New Label()
            lblPowerPlan = New Label() : lblGame = New Label()

            Dim metrics As New List(Of Tuple(Of String, String, Label, ProgressBar)) From {
                New Tuple(Of String, String, Label, ProgressBar)("CPU", "", lblCPU, pgbCPU),
                New Tuple(Of String, String, Label, ProgressBar)("RAM", "", lblRAM, pgbRAM),
                New Tuple(Of String, String, Label, ProgressBar)("GPU", "", lblGPU, pgbGPU),
                New Tuple(Of String, String, Label, ProgressBar)("Disk I/O", "", lblDisk, Nothing),
                New Tuple(Of String, String, Label, ProgressBar)("Network", "", lblNet, Nothing),
                New Tuple(Of String, String, Label, ProgressBar)("Timer", "", lblTimer, Nothing),
                New Tuple(Of String, String, Label, ProgressBar)("Power Plan", "", lblPowerPlan, Nothing),
                New Tuple(Of String, String, Label, ProgressBar)("Game", "", lblGame, Nothing)
            }

            Dim x As Integer = 0, y As Integer = 0
            For i = 0 To metrics.Count - 1
                Dim m = metrics(i)
                Dim card = CreateMetricCard(m.Item1, m.Item2, m.Item3, m.Item4)
                card.Location = New Point(x, y)
                pnl.Controls.Add(card)

                x += 205
                If (i + 1) Mod 3 = 0 Then
                    x = 0
                    y += 105
                End If
            Next

            Return pnl
        End Function

        ''' <summary>Creates a single metric card with title, value label, and optional progress bar.</summary>
        Private Function CreateMetricCard(title As String, icon As String, lblValue As Label, pgb As ProgressBar) As Panel
            Dim pnl = New Panel With {
                .Size = New Size(195, 95),
                .BackColor = ModernTheme.BgSecondary
            }

            Dim pnlTop = New Panel With {
                .Height = 30,
                .Dock = DockStyle.Top,
                .BackColor = Color.Transparent
            }

            Dim lblIcon = New Label With {
                .Text = icon,
                .Font = New Font("Segoe UI", 14),
                .Location = New Point(10, 2),
                .AutoSize = True
            }

            Dim lblTitle = New Label With {
                .Text = title,
                .Font = ModernTheme.FontCaption,
                .ForeColor = ModernTheme.TextSecondary,
                .Location = New Point(40, 6),
                .AutoSize = True
            }

            pnlTop.Controls.AddRange({lblIcon, lblTitle})

            ModernTheme.StyleCardValue(lblValue)
            lblValue.Location = New Point(12, 35)

            If pgb IsNot Nothing Then
                pgb.Size = New Size(170, 10)
                pgb.Location = New Point(12, 65)
                pgb.Style = ProgressBarStyle.Continuous
                ModernTheme.StyleProgressBar(pgb)
                pgb.Maximum = 100
                pnl.Controls.Add(pgb)
            End If

            pnl.Controls.AddRange({pnlTop, lblValue})
            Return pnl
        End Function

        ''' <summary>Handles metrics updates from PerformanceMonitor.</summary>
        Private Sub OnMetricsUpdated(sender As Object, snapshot As PerformanceSnapshot)
            Me.Invoke(Sub()
                          UpdateMetrics(snapshot)
                          AddToHistory(snapshot)
                          pnlCharts.Invalidate()
                      End Sub)
        End Sub

        ''' <summary>Updates all metric labels and progress bars from snapshot.</summary>
        Private Sub UpdateMetrics(snapshot As PerformanceSnapshot)
            lblCPU.Text = $"{snapshot.CPUUsage:F1}%"
            pgbCPU.Value = Math.Min(100, CInt(snapshot.CPUUsage))

            If snapshot.RAMUsagePercent < 0 Then
                lblRAM.Text = "nicht verfügbar"
                pgbRAM.Value = 0
            Else
                lblRAM.Text = $"{snapshot.RAMUsageMB:N0} MB ({snapshot.RAMUsagePercent:F1}%)"
                pgbRAM.Value = Math.Min(100, CInt(snapshot.RAMUsagePercent))
            End If

            _gpuAvailable = snapshot.GPUAvailable
            If snapshot.GPUAvailable Then
                lblGPU.Text = $"{snapshot.GPUUsage:F1}%"
                pgbGPU.Value = Math.Min(100, CInt(snapshot.GPUUsage))
            Else
                lblGPU.Text = "nicht verfügbar"
                pgbGPU.Value = 0
            End If

            lblDisk.Text = $"R: {snapshot.DiskReadMBps:F1} MB/s  W: {snapshot.DiskWriteMBps:F1} MB/s"
            lblNet.Text = $"↑ {snapshot.NetworkSentMBps:F2}  ↓ {snapshot.NetworkReceivedMBps:F2} MB/s"
            lblTimer.Text = $"{snapshot.TimerResolutionMs:F3} ms"
            lblPowerPlan.Text = GetPowerPlanName(snapshot.PowerPlanGuid)
            lblGame.Text = If(String.IsNullOrEmpty(snapshot.GameProcessName), "Kein Spiel", snapshot.GameProcessName)
        End Sub

        ''' <summary>Converts a power plan GUID to display name.</summary>
        Private Function GetPowerPlanName(guid As String) As String
            Select Case guid.ToLower()
                Case "e9a42b02-d5df-448d-aa00-03f14749eb61" : Return "Ultimate Performance"
                Case "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c" : Return "High Performance"
                Case "381b4222-f694-41f0-9685-ff5bb260df2e" : Return "Balanced"
                Case "a1841308-3541-4fab-bc81-f71556f20b4a" : Return "Power Saver"
                Case Else : Return guid.Substring(0, 8) & "..."
            End Select
        End Function

        ''' <summary>Adds snapshot data to history lists for charting.</summary>
        Private Sub AddToHistory(snapshot As PerformanceSnapshot)
            historyCPU.Add(snapshot.CPUUsage)
            historyRAM.Add(If(snapshot.RAMUsagePercent < 0, 0, snapshot.RAMUsagePercent))
            If snapshot.GPUAvailable Then historyGPU.Add(snapshot.GPUUsage) Else historyGPU.Clear()

            historySnapshots.Add(snapshot)

            If historyCPU.Count > maxHistory Then
                historyCPU.RemoveAt(0)
                historyRAM.RemoveAt(0)
            End If
            If historyGPU.Count > maxHistory Then historyGPU.RemoveAt(0)
            If historySnapshots.Count > maxHistory Then historySnapshots.RemoveAt(0)
        End Sub

        ''' <summary>Paints the real-time charts for CPU, RAM, and GPU.</summary>
        Private Sub PnlCharts_Paint(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
            g.Clear(ModernTheme.BgSecondary)

            Dim rect = pnlCharts.ClientRectangle
            Dim padding = 40
            Dim chartW = rect.Width - 2 * padding
            Dim chartCount = If(_gpuAvailable, 3, 2)
            Dim chartH = (rect.Height - (chartCount + 1) * padding) \ chartCount

            ' Draw charts: CPU and RAM are always real; GPU only when the counter exists.
            DrawChart(g, historyCPU, New Rectangle(padding, padding, chartW, chartH), ModernTheme.AccentPrimary, "CPU %")
            DrawChart(g, historyRAM, New Rectangle(padding, padding * 2 + chartH, chartW, chartH), ModernTheme.AccentSecondary, "RAM %")
            If _gpuAvailable Then
                DrawChart(g, historyGPU, New Rectangle(padding, padding * 3 + chartH * 2, chartW, chartH), ModernTheme.AccentWarning, "GPU % (3D-Engines)")
            Else
                Using brush As New SolidBrush(ModernTheme.TextMuted)
                    Using font As New Font(ModernTheme.FontFamily, 9, FontStyle.Italic)
                        g.DrawString("GPU: nicht verfügbar (kein GPU-Engine-Counter)", font, brush, padding, padding * 3 + chartH * 2)
                    End Using
                End Using
            End If
        End Sub

        ''' <summary>Draws a single line chart with grid, title, and data points.</summary>
        Private Sub DrawChart(g As Graphics, data As List(Of Single), rect As Rectangle, color As Color, title As String)
            If data.Count < 2 Then Return

            ' Background
            Using brush As New SolidBrush(ModernTheme.BgPrimary)
                g.FillRectangle(brush, rect)
            End Using

            ' Border
            Using pen As New Pen(ModernTheme.BorderSubtle)
                g.DrawRectangle(pen, rect)
            End Using

            ' Title
            Using brush As New SolidBrush(ModernTheme.TextSecondary)
                g.DrawString(title, New Font(ModernTheme.FontFamily, 8, FontStyle.Bold), brush, rect.X + 5, rect.Y + 2)
            End Using

            ' Grid lines
            Using pen As New Pen(ModernTheme.BorderSubtle)
                For i = 1 To 4
                    Dim y = rect.Y + (rect.Height * i \ 5)
                    g.DrawLine(pen, rect.X, y, rect.Right, y)
                Next
                For i = 1 To 9
                    Dim x = rect.X + (rect.Width * i \ 10)
                    g.DrawLine(pen, x, rect.Y, x, rect.Bottom)
                Next
            End Using

            ' Data line
            Using pen As New Pen(color, 2)
                Dim points As New List(Of PointF)
                For i = 0 To data.Count - 1
                    Dim x As Single = CSng(rect.X + (i * rect.Width / maxHistory))
                    Dim y As Single = CSng(rect.Bottom - (data(i) / 100.0F * rect.Height))
                    points.Add(New PointF(x, y))
                Next
                If points.Count > 1 Then g.DrawLines(pen, points.ToArray())
            End Using

            ' Current value
            Using brush As New SolidBrush(color)
                Dim lastVal = data(data.Count - 1)
                g.DrawString($"{lastVal:F1}%", New Font(ModernTheme.FontFamily, 9, FontStyle.Bold), brush, rect.Right - 55, rect.Y + 2)
            End Using
        End Sub

        ''' <summary>Handles interval change - restarts monitor with new interval.</summary>
        Private Sub CmbInterval_SelectedIndexChanged(sender As Object, e As EventArgs)
            Dim interval = cmbInterval.SelectedItem.ToString()
            Dim ms As Integer
            Select Case interval
                Case "500ms" : ms = 500
                Case "1s" : ms = 1000
                Case "2s" : ms = 2000
                Case "5s" : ms = 5000
                Case "10s" : ms = 10000
                Case Else : ms = 1000
            End Select
            _perfMonitor.Stop()
            _perfMonitor.Start(ms)
            AddLog($"[Monitor] Intervall geändert: {interval}")
        End Sub

        ''' <summary>Starts the performance monitor with current interval.</summary>
        Private Sub BtnStartMonitor_Click(sender As Object, e As EventArgs)
            Dim ms As Integer
            Select Case cmbInterval.SelectedItem?.ToString()
                Case "500ms" : ms = 500
                Case "1s" : ms = 1000
                Case "2s" : ms = 2000
                Case "5s" : ms = 5000
                Case "10s" : ms = 10000
                Case Else : ms = 1000
            End Select
            _perfMonitor.Start(ms)
            btnStartMonitor.Enabled = False
            btnStopMonitor.Enabled = True
            AddLog("[Monitor] ✓ Gestartet")
        End Sub

        ''' <summary>Stops the performance monitor.</summary>
        Private Sub BtnStopMonitor_Click(sender As Object, e As EventArgs)
            _perfMonitor.Stop()
            btnStartMonitor.Enabled = True
            btnStopMonitor.Enabled = False
            AddLog("[Monitor] ⏹ Gestoppt")
        End Sub

        ''' <summary>Exports history snapshots to CSV file.</summary>
        Private Sub BtnExportData_Click(sender As Object, e As EventArgs)
            If historySnapshots.Count = 0 Then
                AddLog("[Monitor] Keine Messdaten zum Exportieren - Monitor zuerst starten", LogLevel.Warning)
                Return
            End If
            Using sfd As New SaveFileDialog With {
                .Filter = "CSV Datei (*.csv)|*.csv",
                .FileName = $"Jim-m-my_Performance_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            }
                If sfd.ShowDialog(Me) = DialogResult.OK Then
                    Try
                        Dim inv = Globalization.CultureInfo.InvariantCulture
                        Dim sb As New System.Text.StringBuilder()
                        sb.AppendLine("Timestamp,CPU%,RAM%,GPUAvailable,GPU%,DiskReadMBps,DiskWriteMBps,NetSentMBps,NetRecvMBps,TimerMs,PowerPlan,GameProcess")
                        For Each s In historySnapshots
                            Dim ram = If(s.RAMUsagePercent < 0, "n/a", s.RAMUsagePercent.ToString("F1", inv))
                            Dim gpu = If(s.GPUAvailable, s.GPUUsage.ToString("F1", inv), "n/a")
                            sb.AppendLine(String.Join(",", s.Timestamp.ToString("yyyy-MM-dd HH:mm:ss", inv),
                                                        s.CPUUsage.ToString("F1", inv), ram,
                                                        If(s.GPUAvailable, "1", "0"), gpu,
                                                        s.DiskReadMBps.ToString("F2", inv), s.DiskWriteMBps.ToString("F2", inv),
                                                        s.NetworkSentMBps.ToString("F3", inv), s.NetworkReceivedMBps.ToString("F3", inv),
                                                        s.TimerResolutionMs.ToString("F3", inv), s.PowerPlanGuid, s.GameProcessName))
                        Next
                        IO.File.WriteAllText(sfd.FileName, sb.ToString(), System.Text.Encoding.UTF8)
                        AddLog($"[Monitor] ✓ {historySnapshots.Count} Messpunkte exportiert: {sfd.FileName}")
                    Catch ex As Exception
                        AddLog($"[Monitor] ✗ Export fehlgeschlagen: {ex.Message}", LogLevel.Error)
                    End Try
                End If
            End Using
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

    ''' <summary>Double-buffered panel for flicker-free chart painting.</summary>
    Public Class BufferedPanel
        Inherits Panel

        ''' <summary>Initializes a new double-buffered panel.</summary>
        Public Sub New()
            DoubleBuffered = True
            ResizeRedraw = True
        End Sub
    End Class

End Namespace