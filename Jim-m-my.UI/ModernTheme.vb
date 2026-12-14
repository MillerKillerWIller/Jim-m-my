Imports System
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

Namespace Jim_m_my.UI

    ''' <summary>Modern dark theme with accent colors for consistent UI styling.</summary>
    Public NotInheritable Class ModernTheme

        Private Sub New()
        End Sub

        ' ===== COLOR PALETTE =====
        ''' <summary>Primary background (deep dark).</summary>
        Public Shared ReadOnly BgPrimary As Color = Color.FromArgb(16, 16, 20)
        ''' <summary>Secondary background (cards, panels).</summary>
        Public Shared ReadOnly BgSecondary As Color = Color.FromArgb(22, 22, 28)
        ''' <summary>Tertiary background (hover states, inputs).</summary>
        Public Shared ReadOnly BgTertiary As Color = Color.FromArgb(30, 30, 38)
        ''' <summary>Border color (subtle).</summary>
        Public Shared ReadOnly BorderSubtle As Color = Color.FromArgb(45, 45, 55)
        ''' <summary>Border color (focused).</summary>
        Public Shared ReadOnly BorderFocus As Color = Color.FromArgb(0, 180, 110)

        ''' <summary>Primary accent (green-teal).</summary>
        Public Shared ReadOnly AccentPrimary As Color = Color.FromArgb(0, 200, 120)
        ''' <summary>Primary accent hover.</summary>
        Public Shared ReadOnly AccentPrimaryHover As Color = Color.FromArgb(20, 220, 140)
        ''' <summary>Primary accent pressed.</summary>
        Public Shared ReadOnly AccentPrimaryPressed As Color = Color.FromArgb(0, 160, 100)

        ''' <summary>Secondary accent (blue).</summary>
        Public Shared ReadOnly AccentSecondary As Color = Color.FromArgb(0, 150, 220)
        ''' <summary>Danger accent (red).</summary>
        Public Shared ReadOnly AccentDanger As Color = Color.FromArgb(220, 70, 70)
        ''' <summary>Danger accent hover.</summary>
        Public Shared ReadOnly AccentDangerHover As Color = Color.FromArgb(240, 90, 90)
        ''' <summary>Warning accent (orange).</summary>
        Public Shared ReadOnly AccentWarning As Color = Color.FromArgb(255, 170, 0)
        ''' <summary>Purple accent.</summary>
        Public Shared ReadOnly AccentPurple As Color = Color.FromArgb(180, 100, 255)

        ''' <summary>Primary text (white).</summary>
        Public Shared ReadOnly TextPrimary As Color = Color.FromArgb(245, 245, 250)
        ''' <summary>Secondary text (muted).</summary>
        Public Shared ReadOnly TextSecondary As Color = Color.FromArgb(160, 160, 175)
        ''' <summary>Tertiary text (very muted).</summary>
        Public Shared ReadOnly TextMuted As Color = Color.FromArgb(100, 100, 120)
        ''' <summary>Text on accent backgrounds.</summary>
        Public Shared ReadOnly TextOnAccent As Color = Color.White

        ''' <summary>Success green.</summary>
        Public Shared ReadOnly Success As Color = Color.FromArgb(0, 200, 120)
        ''' <summary>Error red.</summary>
        Public Shared ReadOnly ErrorColor As Color = Color.FromArgb(230, 80, 80)
        ''' <summary>Warning orange.</summary>
        Public Shared ReadOnly Warning As Color = Color.FromArgb(255, 180, 0)

        ' ===== SPACING =====
        ''' <summary>Base spacing unit (8px).</summary>
        Public Shared ReadOnly Space1 As Integer = 4
        Public Shared ReadOnly Space2 As Integer = 8
        Public Shared ReadOnly Space3 As Integer = 12
        Public Shared ReadOnly Space4 As Integer = 16
        Public Shared ReadOnly Space5 As Integer = 24
        Public Shared ReadOnly Space6 As Integer = 32
        Public Shared ReadOnly Space8 As Integer = 48

        ' ===== RADIUS =====
        ''' <summary>Small radius (4px).</summary>
        Public Shared ReadOnly RadiusSm As Integer = 4
        ''' <summary>Medium radius (8px).</summary>
        Public Shared ReadOnly RadiusMd As Integer = 8
        ''' <summary>Large radius (12px).</summary>
        Public Shared ReadOnly RadiusLg As Integer = 12
        ''' <summary>Full radius (pill).</summary>
        Public Shared ReadOnly RadiusFull As Integer = 999

        ' ===== TYPOGRAPHY =====
        ''' <summary>UI Font family.</summary>
        Public Shared ReadOnly FontFamily As String = "Segoe UI"
        Private Shared ReadOnly _safeFontFamily As String
        Private Shared ReadOnly _safeMonoFontFamily As String

        ''' <summary>Heading XL (24px, bold).</summary>
        Public Shared ReadOnly FontHeadingXl As Font
        ''' <summary>Heading L (20px, bold).</summary>
        Public Shared ReadOnly FontHeadingL As Font
        ''' <summary>Heading M (16px, semibold).</summary>
        Public Shared ReadOnly FontHeadingM As Font
        ''' <summary>Heading S (14px, semibold).</summary>
        Public Shared ReadOnly FontHeadingS As Font
        ''' <summary>Body L (14px, regular).</summary>
        Public Shared ReadOnly FontBodyL As Font
        ''' <summary>Body M (13px, regular).</summary>
        Public Shared ReadOnly FontBodyM As Font
        ''' <summary>Body S (12px, regular).</summary>
        Public Shared ReadOnly FontBodyS As Font
        ''' <summary>Caption (11px, regular).</summary>
        Public Shared ReadOnly FontCaption As Font
        ''' <summary>Small (10px, regular).</summary>
        Public Shared ReadOnly FontSmall As Font
        ''' <summary>Mono (for logs, code).</summary>
        Public Shared ReadOnly FontMono As Font
        ''' <summary>Mono small.</summary>
        Public Shared ReadOnly FontMonoSm As Font

        Shared Sub New()
            ' Determine safe font families with fallbacks
            Dim safeUI As String = "Microsoft Sans Serif"
            Try
                Using testFont As New Font(FontFamily, 8)
                    safeUI = FontFamily
                End Using
            Catch
            End Try
            _safeFontFamily = safeUI

            Dim safeMono As String = "Courier New"
            Try
                Using testFont As New Font("Consolas", 8)
                    safeMono = "Consolas"
                End Using
            Catch
            End Try
            _safeMonoFontFamily = safeMono

            ' Create all fonts
            FontHeadingXl = New Font(_safeFontFamily, 24, FontStyle.Bold)
            FontHeadingL = New Font(_safeFontFamily, 20, FontStyle.Bold)
            FontHeadingM = New Font(_safeFontFamily, 16, FontStyle.Bold)
            FontHeadingS = New Font(_safeFontFamily, 14, FontStyle.Bold)
            FontBodyL = New Font(_safeFontFamily, 14, FontStyle.Regular)
            FontBodyM = New Font(_safeFontFamily, 13, FontStyle.Regular)
            FontBodyS = New Font(_safeFontFamily, 12, FontStyle.Regular)
            FontCaption = New Font(_safeFontFamily, 11, FontStyle.Regular)
            FontSmall = New Font(_safeFontFamily, 10, FontStyle.Regular)
            FontMono = New Font(_safeMonoFontFamily, 11, FontStyle.Regular)
            FontMonoSm = New Font(_safeMonoFontFamily, 9.5F, FontStyle.Regular)
        End Sub

        ' ===== SHADOWS =====
        ''' <summary>Subtle shadow color.</summary>
        Public Shared ReadOnly ShadowColor As Color = Color.FromArgb(30, 0, 0, 0)
        ''' <summary>Medium shadow color.</summary>
        Public Shared ReadOnly ShadowColorMed As Color = Color.FromArgb(50, 0, 0, 0)

        ''' <summary>Applies modern styling to a flat button.</summary>
        Public Shared Sub StyleButton(btn As Button, Optional buttonVariant As ButtonVariant = ButtonVariant.Primary, Optional rounded As Boolean = True)
            btn.FlatStyle = FlatStyle.Flat
            btn.FlatAppearance.BorderSize = 0
            btn.Cursor = Cursors.Hand
            btn.Font = FontBodyM
            btn.TextAlign = ContentAlignment.MiddleCenter
            btn.UseCompatibleTextRendering = True

            If rounded Then
                btn.Region = New Region(CreateRoundedRect(btn.ClientRectangle, RadiusMd))
            End If

            Select Case buttonVariant
                Case ButtonVariant.Primary
                    btn.BackColor = AccentPrimary
                    btn.ForeColor = TextOnAccent
                    AddHandler btn.MouseEnter, Sub() btn.BackColor = AccentPrimaryHover
                    AddHandler btn.MouseLeave, Sub() btn.BackColor = AccentPrimary
                    AddHandler btn.MouseDown, Sub() btn.BackColor = AccentPrimaryPressed
                Case ButtonVariant.Secondary
                    btn.BackColor = BgTertiary
                    btn.ForeColor = TextPrimary
                    btn.FlatAppearance.BorderSize = 1
                    btn.FlatAppearance.BorderColor = BorderSubtle
                    AddHandler btn.MouseEnter, Sub()
                                                 btn.BackColor = Color.FromArgb(40, 40, 50)
                                                 btn.FlatAppearance.BorderColor = BorderFocus
                                             End Sub
                    AddHandler btn.MouseLeave, Sub()
                                                 btn.BackColor = BgTertiary
                                                 btn.FlatAppearance.BorderColor = BorderSubtle
                                             End Sub
                Case ButtonVariant.Danger
                    btn.BackColor = AccentDanger
                    btn.ForeColor = TextOnAccent
                    AddHandler btn.MouseEnter, Sub() btn.BackColor = AccentDangerHover
                    AddHandler btn.MouseLeave, Sub() btn.BackColor = AccentDanger
                Case ButtonVariant.Ghost
                    btn.BackColor = Color.Transparent
                    btn.ForeColor = TextSecondary
                    AddHandler btn.MouseEnter, Sub()
                                                 btn.BackColor = BgTertiary
                                                 btn.ForeColor = TextPrimary
                                             End Sub
                    AddHandler btn.MouseLeave, Sub()
                                                 btn.BackColor = Color.Transparent
                                                 btn.ForeColor = TextSecondary
                                             End Sub
            End Select
        End Sub

        ''' <summary>
        ''' Creates a responsive module header with the title on the left, optional filters
        ''' on the right and action buttons in a wrapping row below.
        ''' </summary>
        Public Shared Function CreateModuleHeader(title As Label, actions As Control(), Optional filters As Control() = Nothing) As TableLayoutPanel
            Dim header As New TableLayoutPanel With {
                .Dock = DockStyle.Fill,
                .AutoSize = True,
                .AutoSizeMode = AutoSizeMode.GrowAndShrink,
                .ColumnCount = 2,
                .RowCount = 2,
                .Margin = New Padding(0),
                .Padding = New Padding(0),
                .BackColor = Color.Transparent
            }
            header.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
            header.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
            header.RowStyles.Add(New RowStyle(SizeType.Absolute, 56))
            header.RowStyles.Add(New RowStyle(SizeType.AutoSize))

            title.AutoSize = False
            title.Dock = DockStyle.Fill
            title.AutoEllipsis = True
            title.TextAlign = ContentAlignment.MiddleLeft
            title.Margin = New Padding(0)
            header.Controls.Add(title, 0, 0)

            If filters IsNot Nothing AndAlso filters.Length > 0 Then
                Dim filterFlow As New FlowLayoutPanel With {
                    .AutoSize = True,
                    .AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    .Anchor = AnchorStyles.Right,
                    .FlowDirection = FlowDirection.LeftToRight,
                    .WrapContents = False,
                    .Margin = New Padding(12, 0, 0, 0),
                    .BackColor = Color.Transparent
                }
                For Each filter As Control In filters
                    filterFlow.Controls.Add(filter)
                Next
                header.Controls.Add(filterFlow, 1, 0)
            End If

            Dim actionFlow As New FlowLayoutPanel With {
                .Dock = DockStyle.Top,
                .AutoSize = False,
                .Height = 42,
                .FlowDirection = FlowDirection.LeftToRight,
                .WrapContents = True,
                .Margin = New Padding(0, 6, 0, 0),
                .BackColor = Color.Transparent
            }
            For Each action As Control In actions
                Dim textWidth = TextRenderer.MeasureText(action.Text, action.Font, New Size(Integer.MaxValue, 0), TextFormatFlags.SingleLine).Width
                action.Size = New Size(Math.Max(action.Width, textWidth + 32), 36)
                action.Margin = New Padding(0, 0, 6, 6)
                actionFlow.Controls.Add(action)
            Next
            AddHandler actionFlow.SizeChanged, AddressOf ResizeModuleActionFlow
            header.Controls.Add(actionFlow, 0, 1)
            header.SetColumnSpan(actionFlow, 2)

            Return header
        End Function

        ''' <summary>Keeps the wrapping action row at its real wrapped height.</summary>
        Private Shared Sub ResizeModuleActionFlow(sender As Object, e As EventArgs)
            Dim flow = DirectCast(sender, FlowLayoutPanel)
            Dim width = Math.Max(1, flow.ClientSize.Width)
            Dim preferred = flow.GetPreferredSize(New Size(width, 0)).Height
            If preferred > 0 AndAlso flow.Height <> preferred Then
                flow.Height = preferred
            End If
        End Sub

        ''' <summary>Applies modern card styling to a panel.</summary>
        Public Shared Sub StyleCard(pnl As Panel, Optional elevated As Boolean = False)
            pnl.BackColor = BgSecondary
            If elevated Then
                ' Paint shadow in OnPaint
                AddHandler pnl.Paint, AddressOf PaintCardShadow
            End If
        End Sub

        ''' <summary>Paints a subtle shadow behind a card panel.</summary>
        Private Shared Sub PaintCardShadow(sender As Object, e As PaintEventArgs)
            Dim pnl = DirectCast(sender, Panel)
            Using path As New GraphicsPath()
                Dim rect = New Rectangle(2, 2, pnl.Width - 4, pnl.Height - 4)
                path.AddArc(rect.X, rect.Y, RadiusMd * 2, RadiusMd * 2, 180, 90)
                path.AddArc(rect.Right - RadiusMd * 2, rect.Y, RadiusMd * 2, RadiusMd * 2, 270, 90)
                path.AddArc(rect.Right - RadiusMd * 2, rect.Bottom - RadiusMd * 2, RadiusMd * 2, RadiusMd * 2, 0, 90)
                path.AddArc(rect.X, rect.Bottom - RadiusMd * 2, RadiusMd * 2, RadiusMd * 2, 90, 90)
                path.CloseFigure()

                Using brush As New SolidBrush(ShadowColor)
                    e.Graphics.FillPath(brush, path)
                End Using
            End Using
        End Sub

        ''' <summary>Creates a rounded rectangle path with guards for invalid dimensions.</summary>
        Public Shared Function CreateRoundedRect(rect As Rectangle, radius As Integer) As GraphicsPath
            Dim path As New GraphicsPath()
            If rect.Width <= 0 OrElse rect.Height <= 0 Then
                Return path ' Empty path
            End If

            Dim r = Math.Max(0, radius)
            Dim d = r * 2
            If d > rect.Width Then d = rect.Width
            If d > rect.Height Then d = rect.Height
            If d <= 0 Then
                path.AddRectangle(rect)
                path.CloseFigure()
                Return path
            End If

            path.AddArc(rect.X, rect.Y, d, d, 180, 90)
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90)
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90)
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90)
            path.CloseFigure()
            Return path
        End Function

        ''' <summary>Styles a TextBox with modern look.</summary>
        Public Shared Sub StyleTextBox(tb As TextBox)
            tb.BorderStyle = BorderStyle.None
            tb.BackColor = BgTertiary
            tb.ForeColor = TextPrimary
            tb.Font = FontBodyM
            tb.Padding = New Padding(Space2, Space2, Space2, Space2)
        End Sub

        ''' <summary>Styles a ComboBox with modern look.</summary>
        Public Shared Sub StyleComboBox(cb As ComboBox)
            cb.FlatStyle = FlatStyle.Flat
            cb.BackColor = BgTertiary
            cb.ForeColor = TextPrimary
            cb.Font = FontBodyM
            cb.DropDownStyle = ComboBoxStyle.DropDownList
        End Sub

        ''' <summary>Styles a DataGridView with modern look.</summary>
        Public Shared Sub StyleDataGridView(dgv As DataGridView)
            dgv.BackgroundColor = BgPrimary
            dgv.BorderStyle = BorderStyle.None
            dgv.GridColor = BorderSubtle
            dgv.EnableHeadersVisualStyles = False
            dgv.ColumnHeadersDefaultCellStyle = New DataGridViewCellStyle With {
                .BackColor = BgSecondary,
                .ForeColor = TextPrimary,
                .Font = FontHeadingS,
                .Padding = New Padding(Space3, Space2, Space3, Space2),
                .SelectionBackColor = BgSecondary,
                .SelectionForeColor = TextPrimary
            }
            dgv.DefaultCellStyle = New DataGridViewCellStyle With {
                .BackColor = BgPrimary,
                .ForeColor = TextPrimary,
                .Font = FontBodyS,
                .Padding = New Padding(Space2, Space2, Space2, Space2),
                .SelectionBackColor = AccentPrimary,
                .SelectionForeColor = TextOnAccent
            }
            dgv.RowHeadersVisible = False
            dgv.AllowUserToAddRows = False
            dgv.AllowUserToDeleteRows = False
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect
            dgv.MultiSelect = False
            dgv.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells
            dgv.AlternatingRowsDefaultCellStyle = New DataGridViewCellStyle With {.BackColor = BgSecondary}
        End Sub

        ''' <summary>Styles a ListBox with modern look.</summary>
        Public Shared Sub StyleListBox(lb As ListBox)
            lb.BorderStyle = BorderStyle.None
            lb.BackColor = BgPrimary
            lb.ForeColor = TextSecondary
            lb.Font = FontMonoSm
            lb.ItemHeight = 20
        End Sub

        ''' <summary>Styles a TabControl with modern look.</summary>
        Public Shared Sub StyleTabControl(tc As TabControl)
            tc.DrawMode = TabDrawMode.OwnerDrawFixed
            tc.ItemSize = New Size(140, 36)
            tc.Font = FontBodyM
            AddHandler tc.DrawItem, AddressOf DrawModernTab
        End Sub

        Private Shared Sub DrawModernTab(sender As Object, e As DrawItemEventArgs)
            Dim tc = DirectCast(sender, TabControl)
            Dim tab = tc.TabPages(e.Index)
            Dim rect = tc.GetTabRect(e.Index)
            Dim selected = (e.State And DrawItemState.Selected) = DrawItemState.Selected

            Dim backColor = If(selected, AccentPrimary, BgSecondary)
            Dim textColor = If(selected, TextOnAccent, TextSecondary)

            Using brush As New SolidBrush(backColor)
                e.Graphics.FillRectangle(brush, rect)
            End Using

            Using brush As New SolidBrush(textColor)
                Dim sf As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center}
                e.Graphics.DrawString(tab.Text, tc.Font, brush, rect, sf)
            End Using

            ' Bottom accent line for selected
            If selected Then
                Using pen As New Pen(AccentPrimary, 3)
                    e.Graphics.DrawLine(pen, rect.X + 8, rect.Bottom - 2, rect.Right - 8, rect.Bottom - 2)
                End Using
            End If
        End Sub

        ''' <summary>Styles a ProgressBar with modern look.</summary>
        Public Shared Sub StyleProgressBar(pb As ProgressBar, Optional accent As Color? = Nothing)
            pb.Style = ProgressBarStyle.Continuous
            pb.ForeColor = If(accent.HasValue, accent.Value, AccentPrimary)
            pb.BackColor = BgTertiary
            pb.Maximum = 100
        End Sub

        ''' <summary>Styles a Label as a section header.</summary>
        Public Shared Sub StyleSectionHeader(lbl As Label)
            lbl.Font = FontHeadingS
            lbl.ForeColor = AccentPrimary
            lbl.AutoSize = True
        End Sub

        ''' <summary>Styles a Label as a card title.</summary>
        Public Shared Sub StyleCardTitle(lbl As Label)
            lbl.Font = FontHeadingS
            lbl.ForeColor = TextSecondary
            lbl.AutoSize = True
        End Sub

        ''' <summary>Styles a Label as a card value.</summary>
        Public Shared Sub StyleCardValue(lbl As Label)
            lbl.Font = FontHeadingL
            lbl.ForeColor = TextPrimary
            lbl.AutoSize = True
        End Sub

        ''' <summary>Styles a Label as a card description.</summary>
        Public Shared Sub StyleCardDesc(lbl As Label)
            lbl.Font = FontCaption
            lbl.ForeColor = TextMuted
            lbl.AutoSize = True
        End Sub

        ''' <summary>Creates a modern separator line.</summary>
        Public Shared Function CreateSeparator() As Panel
            Dim sep = New Panel With {
                .Height = 1,
                .BackColor = BorderSubtle,
                .Dock = DockStyle.Top,
                .Margin = New Padding(0, Space3, 0, Space3)
            }
            Return sep
        End Function

        ''' <summary>Button style variants.</summary>
        Public Enum ButtonVariant
            Primary
            Secondary
            Danger
            Ghost
        End Enum

    End Class

    ''' <summary>Modern button with rounded corners, hover/pressed states, and optional icon.</summary>
    Public Class ModernButton
        Inherits Button

        Private _variant As ModernTheme.ButtonVariant = ModernTheme.ButtonVariant.Primary
        Private _cornerRadius As Integer = ModernTheme.RadiusMd
        Private _icon As Image = Nothing
        Private _iconAlign As ContentAlignment = ContentAlignment.MiddleLeft
        Private _textOffset As Integer = 0

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            FlatStyle = FlatStyle.Flat
            FlatAppearance.BorderSize = 0
            Cursor = Cursors.Hand
            Font = ModernTheme.FontBodyM
            TextAlign = ContentAlignment.MiddleCenter
            UseCompatibleTextRendering = True
            Size = New Size(160, 40)
            ApplyVariant()
        End Sub

        Public Property ButtonVariant As ModernTheme.ButtonVariant
            Get
                Return _variant
            End Get
            Set(value As ModernTheme.ButtonVariant)
                _variant = value
                ApplyVariant()
            End Set
        End Property

        Public Property CornerRadius As Integer
            Get
                Return _cornerRadius
            End Get
            Set(value As Integer)
                _cornerRadius = Math.Max(0, value)
                Invalidate()
            End Set
        End Property

        Public Property Icon As Image
            Get
                Return _icon
            End Get
            Set(value As Image)
                _icon = value
                Invalidate()
            End Set
        End Property

        Public Property IconAlign As ContentAlignment
            Get
                Return _iconAlign
            End Get
            Set(value As ContentAlignment)
                _iconAlign = value
                Invalidate()
            End Set
        End Property

        Private Sub ApplyVariant()
            Select Case _variant
                Case ModernTheme.ButtonVariant.Primary
                    BackColor = ModernTheme.AccentPrimary
                    ForeColor = ModernTheme.TextOnAccent
                Case ModernTheme.ButtonVariant.Secondary
                    BackColor = ModernTheme.BgTertiary
                    ForeColor = ModernTheme.TextPrimary
                    FlatAppearance.BorderSize = 1
                    FlatAppearance.BorderColor = ModernTheme.BorderSubtle
                Case ModernTheme.ButtonVariant.Danger
                    BackColor = ModernTheme.AccentDanger
                    ForeColor = ModernTheme.TextOnAccent
                Case ModernTheme.ButtonVariant.Ghost
                    BackColor = ModernTheme.BgSecondary
                    ForeColor = ModernTheme.TextSecondary
            End Select
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            ' Do NOT call MyBase.OnPaint(e) - it causes double text rendering with UseCompatibleTextRendering=True
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias
            e.Graphics.TextRenderingHint = Drawing.Text.TextRenderingHint.ClearTypeGridFit

            Dim rect = ClientRectangle

            ' Background - if Transparent, paint parent's background
            Dim bgColor = BackColor
            If bgColor.A = 0 Then ' Color.Transparent
                If Parent IsNot Nothing Then
                    bgColor = Parent.BackColor
                Else
                    bgColor = ModernTheme.BgSecondary
                End If
            End If

            Using path = ModernTheme.CreateRoundedRect(rect, _cornerRadius)
                Using brush As New SolidBrush(bgColor)
                    e.Graphics.FillPath(brush, path)
                End Using
            End Using

            ' Border for secondary
            If _variant = ModernTheme.ButtonVariant.Secondary Then
                Using path = ModernTheme.CreateRoundedRect(rect, _cornerRadius)
                    Using pen As New Pen(ModernTheme.BorderSubtle)
                        e.Graphics.DrawPath(pen, path)
                    End Using
                End Using
            End If

            ' Text + Icon
            Dim textRect = rect
            textRect.Inflate(-16, -8)

            If _icon IsNot Nothing Then
                Dim iconSize = Math.Min(20, rect.Height - 16)
                Dim iconRect As Rectangle
                Select Case _iconAlign
                    Case ContentAlignment.MiddleLeft
                        iconRect = New Rectangle(textRect.X, (rect.Height - iconSize) \ 2, iconSize, iconSize)
                        textRect.X += iconSize + 8
                        textRect.Width -= iconSize + 8
                    Case ContentAlignment.MiddleRight
                        iconRect = New Rectangle(textRect.Right - iconSize, (rect.Height - iconSize) \ 2, iconSize, iconSize)
                        textRect.Width -= iconSize + 8
                    Case Else
                        iconRect = New Rectangle((rect.Width - iconSize) \ 2, (rect.Height - iconSize) \ 2, iconSize, iconSize)
                End Select
                e.Graphics.DrawImage(_icon, iconRect)
            End If

            Using brush As New SolidBrush(ForeColor)
                Dim sf As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center, .Trimming = StringTrimming.EllipsisCharacter}
                e.Graphics.DrawString(Text, Font, brush, textRect, sf)
            End Using
        End Sub

        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            MyBase.OnMouseEnter(e)
            Select Case _variant
                Case ModernTheme.ButtonVariant.Primary : BackColor = ModernTheme.AccentPrimaryHover
                Case ModernTheme.ButtonVariant.Secondary
                    BackColor = Color.FromArgb(40, 40, 50)
                    FlatAppearance.BorderColor = ModernTheme.BorderFocus
                Case ModernTheme.ButtonVariant.Danger : BackColor = ModernTheme.AccentDangerHover
                Case ModernTheme.ButtonVariant.Ghost
                    BackColor = ModernTheme.BgTertiary
                    ForeColor = ModernTheme.TextPrimary
            End Select
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            ApplyVariant()
        End Sub

        Protected Overrides Sub OnParentBackColorChanged(e As EventArgs)
            MyBase.OnParentBackColorChanged(e)
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            If _variant = ModernTheme.ButtonVariant.Primary Then BackColor = ModernTheme.AccentPrimaryPressed
        End Sub

        Protected Overrides Sub OnResize(e As EventArgs)
            MyBase.OnResize(e)
            If Width > 0 AndAlso Height > 0 Then
                Region = New Region(ModernTheme.CreateRoundedRect(ClientRectangle, _cornerRadius))
            End If
        End Sub
    End Class

    ''' <summary>Modern card panel with optional elevation shadow.</summary>
    Public Class ModernCard
        Inherits Panel

        Private _elevated As Boolean = False
        Private _cornerRadius As Integer = ModernTheme.RadiusMd

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BackColor = ModernTheme.BgSecondary
            Padding = New Padding(ModernTheme.Space4)
        End Sub

        Public Property Elevated As Boolean
            Get
                Return _elevated
            End Get
            Set(value As Boolean)
                _elevated = value
                Invalidate()
            End Set
        End Property

        Public Property CornerRadius As Integer
            Get
                Return _cornerRadius
            End Get
            Set(value As Integer)
                _cornerRadius = Math.Max(0, value)
                Invalidate()
            End Set
        End Property

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias

            Dim rect = ClientRectangle

            ' Shadow
            If _elevated Then
                Using shadowPath = ModernTheme.CreateRoundedRect(New Rectangle(2, 2, rect.Width - 4, rect.Height - 4), _cornerRadius)
                    Using brush As New SolidBrush(ModernTheme.ShadowColorMed)
                        e.Graphics.FillPath(brush, shadowPath)
                    End Using
                End Using
            End If

            ' Background
            Using path = ModernTheme.CreateRoundedRect(rect, _cornerRadius)
                Using brush As New SolidBrush(BackColor)
                    e.Graphics.FillPath(brush, path)
                End Using
            End Using

            ' Subtle border
            Using path = ModernTheme.CreateRoundedRect(rect, _cornerRadius)
                Using pen As New Pen(ModernTheme.BorderSubtle)
                    e.Graphics.DrawPath(pen, path)
                End Using
            End Using
        End Sub

        Protected Overrides Sub OnResize(e As EventArgs)
            MyBase.OnResize(e)
            If Width > 0 AndAlso Height > 0 Then
                Region = New Region(ModernTheme.CreateRoundedRect(ClientRectangle, _cornerRadius))
            End If
        End Sub
    End Class

    ''' <summary>Modern text box with rounded corners and focus state.</summary>
    Public Class ModernTextBox
        Inherits TextBox

        Private _cornerRadius As Integer = ModernTheme.RadiusMd
        Private _focused As Boolean = False

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BorderStyle = BorderStyle.None
            BackColor = ModernTheme.BgTertiary
            ForeColor = ModernTheme.TextPrimary
            Font = ModernTheme.FontBodyM
            Padding = New Padding(ModernTheme.Space3, ModernTheme.Space2, ModernTheme.Space3, ModernTheme.Space2)
        End Sub

        Public Property CornerRadius As Integer
            Get
                Return _cornerRadius
            End Get
            Set(value As Integer)
                _cornerRadius = Math.Max(0, value)
                Invalidate()
            End Set
        End Property

        Protected Overrides Sub OnEnter(e As EventArgs)
            MyBase.OnEnter(e)
            _focused = True
            Invalidate()
        End Sub

        Protected Overrides Sub OnLeave(e As EventArgs)
            MyBase.OnLeave(e)
            _focused = False
            Invalidate()
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias

            Dim rect = ClientRectangle
            Using path = ModernTheme.CreateRoundedRect(rect, _cornerRadius)
                Using brush As New SolidBrush(BackColor)
                    e.Graphics.FillPath(brush, path)
                End Using
            End Using

            ' Border
            Dim borderColor = If(_focused, ModernTheme.BorderFocus, ModernTheme.BorderSubtle)
            Using path = ModernTheme.CreateRoundedRect(rect, _cornerRadius)
                Using pen As New Pen(borderColor, If(_focused, 2, 1))
                    e.Graphics.DrawPath(pen, path)
                End Using
            End Using
        End Sub

        Protected Overrides Sub OnResize(e As EventArgs)
            MyBase.OnResize(e)
            If Width > 0 AndAlso Height > 0 Then
                Region = New Region(ModernTheme.CreateRoundedRect(ClientRectangle, _cornerRadius))
            End If
        End Sub
    End Class

End Namespace