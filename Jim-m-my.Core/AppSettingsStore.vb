Imports System
Imports System.IO
Imports Newtonsoft.Json

Namespace Jim_m_my.Core

    ''' <summary>Loads and saves the application settings as JSON.</summary>
    Public NotInheritable Class AppSettingsStore

        Private Sub New()
        End Sub

        Public Shared ReadOnly Property ConfigPath As String
            Get
                Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                    "Jim-m-my", "config.json")
            End Get
        End Property

        Public Shared Function Load() As AppSettings
            If File.Exists(ConfigPath) Then
                Try
                    Dim json = File.ReadAllText(ConfigPath)
                    Dim loaded = JsonConvert.DeserializeObject(Of AppSettings)(json)
                    If loaded IsNot Nothing Then Return loaded
                Catch
                End Try
            End If
            Return New AppSettings With {
                .GuardIntervalMs = 3000,
                .Theme = "Dark",
                .Language = "Deutsch",
                .LogLevel = LogLevel.Info
            }
        End Function

        Public Shared Function IsAllowedDataDir(dataDir As String) As Boolean
            If String.IsNullOrWhiteSpace(dataDir) Then Return False
            Try
                Dim full = Path.GetFullPath(dataDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                Dim folders = {
                    Environment.SpecialFolder.LocalApplicationData,
                    Environment.SpecialFolder.ApplicationData,
                    Environment.SpecialFolder.CommonApplicationData
                }
                For Each folder In folders
                    Dim root = Path.GetFullPath(Environment.GetFolderPath(folder)).TrimEnd(
                        Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    If String.IsNullOrWhiteSpace(root) Then Continue For
                    If full.Equals(root, StringComparison.OrdinalIgnoreCase) OrElse
                       full.StartsWith(root & Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) Then
                        Return True
                    End If
                Next
            Catch
            End Try
            Return False
        End Function

        Public Shared Sub Save(settings As AppSettings)
            Dim json = JsonConvert.SerializeObject(settings, Formatting.Indented)
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath))
            File.WriteAllText(ConfigPath, json, Text.Encoding.UTF8)
        End Sub

    End Class

End Namespace
