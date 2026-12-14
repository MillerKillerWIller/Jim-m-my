Imports System
Imports System.Windows.Forms

Namespace Jim_m_my.UI

    ''' <summary>
    ''' Application entry point. Checks for administrator privileges and starts the main form.
    ''' </summary>
    Module Program

        ''' <summary>
        ''' The main entry point for the application.
        ''' </summary>
        <STAThread>
        Public Sub Main()
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2)
            Application.EnableVisualStyles()
            Application.SetCompatibleTextRenderingDefault(False)

            ' Check admin rights
            Dim isAdmin = New System.Security.Principal.WindowsPrincipal(
                System.Security.Principal.WindowsIdentity.GetCurrent()
            ).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator)
            If Not isAdmin Then
                Dim result = MessageBox.Show(
                    "Jim-m-my benötigt Administratorrechte für volle Funktionalität (ZeroHook ACL-Blockierung, Dienst-Management, Registry-Tweaks)." & vbCrLf & vbCrLf &
                    "Als Administrator neu starten?",
                    "Administratorrechte erforderlich",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning
                )

                If result = DialogResult.Yes Then
                    RestartAsAdmin()
                    Return
                End If
            End If

#If DEBUG Then
            ' H-01: explizite FFX-Struct-Größen prüfen (Size >= letztes FieldOffset)
            Jim_m_my.Core.NativeInterop.ValidateStructLayouts()
#End If

            Application.Run(New MainForm())
        End Sub

        ''' <summary>
        ''' Restarts the application with administrator privileges using the "runas" verb.
        ''' </summary>
        Private Sub RestartAsAdmin()
            ' Use ProcessPath (netcore) or Application.ExecutablePath to get the .exe, not the .dll
            Dim exePath As String = If(String.IsNullOrEmpty(Environment.ProcessPath),
                                       Application.ExecutablePath,
                                       Environment.ProcessPath)
            Dim startInfo = New ProcessStartInfo(exePath) With {
                .UseShellExecute = True,
                .Verb = "runas"
            }
            Try
                Process.Start(startInfo)
            Catch ex As Exception
                MessageBox.Show($"Neustart als Administrator fehlgeschlagen: {ex.Message}", "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
            Environment.Exit(0)
        End Sub

    End Module

End Namespace