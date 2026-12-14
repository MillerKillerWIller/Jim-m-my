Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.IO
Imports System.Linq
Imports System.Management
Imports System.Reflection
Imports System.Runtime.Serialization.Json
Imports System.Security.AccessControl
Imports System.Security.Principal
Imports System.ServiceProcess
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Threading
Imports System.Threading.Tasks
Imports Microsoft.Win32
Imports Jim_m_my.Core

Namespace Jim_m_my.Core

    ''' <summary>Global process provider with 5-tick cache to avoid repeated Process.GetProcesses() calls across modules.</summary>
    Public Interface IProcessProvider
        ''' <summary>Returns all cached processes (refreshed every 5 ticks).</summary>
        Function GetProcesses() As Process()
        ''' <summary>Returns cached processes filtered by name (case-insensitive).</summary>
        Function GetProcessesByName(processName As String) As Process()
        ''' <summary>Returns the cached process count.</summary>
        Function GetProcessCount() As Integer
        ''' <summary>Returns the detected game process name from cache (empty if none).</summary>
        Function FindGameProcess() As String
        ''' <summary>Invalidates the cache to force a refresh on the next call.</summary>
        Sub InvalidateCache()
    End Interface

    ''' <summary>Default implementation with 5-tick sliding cache.</summary>
    Public NotInheritable Class ProcessProvider
        Implements IProcessProvider

        ''' <summary>Singleton instance.</summary>
        Public Shared ReadOnly Instance As New ProcessProvider()

        Private _cachedProcesses As Process() = Array.Empty(Of Process)()
        Private _cachedByName As New Dictionary(Of String, Process())(StringComparer.OrdinalIgnoreCase)
        Private _cachedCount As Integer = 0
        Private _cachedGameProcess As String = ""
        Private _tick As Integer = 0
        Private ReadOnly _lock As New Object()

        ''' <summary>Returns all cached processes (refreshed every 5 ticks).</summary>
        Public Function GetProcesses() As Process() Implements IProcessProvider.GetProcesses
            SyncLock _lock
                EnsureCache()
                Return _cachedProcesses
            End SyncLock
        End Function

        ''' <summary>Returns cached processes filtered by name (case-insensitive).</summary>
        Public Function GetProcessesByName(processName As String) As Process() Implements IProcessProvider.GetProcessesByName
            SyncLock _lock
                EnsureCache()
                Dim result As Process() = Nothing
                If _cachedByName.TryGetValue(processName, result) Then Return result
                result = _cachedProcesses.Where(Function(p) p.ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase)).ToArray()
                _cachedByName(processName) = result
                Return result
            End SyncLock
        End Function

        ''' <summary>Returns the cached process count.</summary>
        Public Function GetProcessCount() As Integer Implements IProcessProvider.GetProcessCount
            SyncLock _lock
                EnsureCache()
                Return _cachedCount
            End SyncLock
        End Function

        ''' <summary>Returns the detected game process name from cache (empty if none).</summary>
        Public Function FindGameProcess() As String Implements IProcessProvider.FindGameProcess
            SyncLock _lock
                EnsureCache()
                Return _cachedGameProcess
            End SyncLock
        End Function

        ''' <summary>Invalidates the cache to force a refresh on the next call.</summary>
        Public Sub InvalidateCache() Implements IProcessProvider.InvalidateCache
            SyncLock _lock
                _tick = 0 ' Force refresh on next call
            End SyncLock
        End Sub

        Private Sub EnsureCache()
            _tick += 1
            If _tick Mod 5 = 1 OrElse _cachedProcesses.Length = 0 Then
                ' Dispose old processes to avoid handle leaks
                For Each p In _cachedProcesses
                    Try : p.Dispose() : Catch : End Try
                Next
                _cachedProcesses = Process.GetProcesses()
                _cachedCount = _cachedProcesses.Length
                _cachedByName.Clear()
                _cachedGameProcess = DetectGameProcessInternal(_cachedProcesses)
            End If
        End Sub

        Private Function DetectGameProcessInternal(allProcesses As Process()) As String
            For Each proc In allProcesses
                Try
                    If proc.MainWindowHandle <> IntPtr.Zero AndAlso proc.Id <> Process.GetCurrentProcess().Id Then
                        Dim name = proc.ProcessName.ToLower()
                        If name.Contains("game") OrElse name.Contains("play") OrElse
                           {"valorant", "cs2", "csgo", "fortnite", "pubg", "warzone", "apex", "overwatch", "destiny2", "eldenring", "cyberpunk2077", "witcher3", "rdr2", "gta5", "minecraft", "roblox", "leagueoflegends", "dota2", "wow", "ffxiv", "escapefromtarkov", "rust", "ark", "dayz", "arma3", "squad", "hellletloose", "battlefield", "callofduty", "modernwarfare", "coldwar", "vanguard"}.Any(Function(g) name.Contains(g)) Then
                            Return proc.ProcessName
                        End If
                    End If
                Catch
                End Try
            Next
            Return ""
        End Function

    End Class

    ''' <summary>Core service for ZeroHook integration via C# launcher.</summary>
    Public Class ZeroHookService
        Implements IDisposable

        Private ReadOnly _launcherPath As String
        Private _dataDir As String
        Private _settingsFile As String
        Private _blockedFilesLog As String
        Private _hookDetectionLog As String

        ''' <summary>Raised when a log message is generated.</summary>
        Public Event LogMessage As EventHandler(Of LogEventArgs)
        ''' <summary>Raised when progress changes.</summary>
        Public Event ProgressChanged As EventHandler(Of ProgressEventArgs)
        ''' <summary>Raised when an operation completes.</summary>
        Public Event OperationCompleted As EventHandler(Of OperationCompletedEventArgs)

        ''' <summary>Initializes a new instance with default paths.</summary>
        Public Sub New()
            _launcherPath = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "Jim-m-my.ZeroHookLauncher.exe")
            _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jim-m-my\ZeroHook")
            _settingsFile = Path.Combine(_dataDir, "settings.json")
            _blockedFilesLog = Path.Combine(_dataDir, "blocked_files.json")
            _hookDetectionLog = Path.Combine(_dataDir, "hook_detection.json")
            Directory.CreateDirectory(_dataDir)
        End Sub

        ''' <summary>Sets a custom data directory if allowed.</summary>
        Public Sub SetDataDir(dataDir As String)
            If AppSettingsStore.IsAllowedDataDir(dataDir) Then
                _dataDir = Path.Combine(Path.GetFullPath(dataDir), "ZeroHook")
                _settingsFile = Path.Combine(_dataDir, "settings.json")
                _blockedFilesLog = Path.Combine(_dataDir, "blocked_files.json")
                _hookDetectionLog = Path.Combine(_dataDir, "hook_detection.json")
                Directory.CreateDirectory(_dataDir)
            End If
        End Sub

        ''' <summary>Gets the current data directory.</summary>
        Public Function GetDataDir() As String
            Return _dataDir
        End Function

        ''' <summary>Checks if ZeroHook launcher executable exists.</summary>
        Public ReadOnly Property IsAvailable As Boolean
            Get
                Return File.Exists(_launcherPath)
            End Get
        End Property

        ''' <summary>Applies ZeroHook ACL blocking to overlay DLLs.</summary>
        ''' <param name="forceRescan">Force a fresh scan of running processes.</param>
        Public Function ApplyBlockAsync(Optional forceRescan As Boolean = False) As Task(Of ZeroHookResult)
            Return Task.Run(Function()
                                Return ApplyBlock(forceRescan)
                            End Function)
        End Function

        ''' <summary>Removes all ZeroHook blocks (full restore).</summary>
        Public Function RemoveBlockAsync() As Task(Of ZeroHookResult)
            Return Task.Run(Function() RemoveBlock())
        End Function

        ''' <summary>Scans running processes for overlay hooks.</summary>
        ''' <param name="targetPIDs">Optional specific PIDs to scan.</param>
        Public Function ScanHooksAsync(Optional targetPIDs As Integer() = Nothing) As Task(Of List(Of HookDetectionResult))
            Return Task.Run(Function() ScanHooks(targetPIDs))
        End Function

        ''' <summary>Gets current ZeroHook settings from JSON.</summary>
        Public Function GetSettings() As ZeroHookSettings
            If File.Exists(_settingsFile) Then
                Try
                    Dim json = File.ReadAllText(_settingsFile, Encoding.UTF8)
                    Return Deserialize(Of ZeroHookSettings)(json)
                Catch
                End Try
            End If
            Return New ZeroHookSettings()
        End Function

        ''' <summary>Gets the blocked files log.</summary>
        Public Function GetBlockedFiles() As List(Of BlockedFileEntry)
            If File.Exists(_blockedFilesLog) Then
                Try
                    Dim json = File.ReadAllText(_blockedFilesLog, Encoding.UTF8)
                    Dim log = Deserialize(Of BlockedFilesLog)(json)
                    If log IsNot Nothing AndAlso log.Files IsNot Nothing Then
                        Return log.Files
                    End If
                Catch
                End Try
            End If
            Return New List(Of BlockedFileEntry)()
        End Function

        ''' <summary>Gets the hook detection log.</summary>
        Public Function GetHookDetections() As List(Of HookDetectionResult)
            If File.Exists(_hookDetectionLog) Then
                Try
                    Dim json = File.ReadAllText(_hookDetectionLog, Encoding.UTF8)
                    Return Deserialize(Of List(Of HookDetectionResult))(json)
                Catch
                End Try
            End If
            Return New List(Of HookDetectionResult)()
        End Function

        ''' <summary>Add exclusion path. Returns True only if the path is present in the saved settings.</summary>
        Public Function AddExclusion(exclusionPath As String) As Boolean
            RunLauncher(New String() {"--addexclusion", "--path", exclusionPath})
            Return ContainsExclusion(exclusionPath)
        End Function

        ''' <summary>Remove exclusion path. Returns True only if the path is no longer present.</summary>
        Public Function RemoveExclusion(exclusionPath As String) As Boolean
            RunLauncher(New String() {"--removeexclusion", "--path", exclusionPath})
            Return Not ContainsExclusion(exclusionPath)
        End Function

        Private Function ContainsExclusion(exclusionPath As String) As Boolean
            Try
                Dim full = Path.GetFullPath(exclusionPath)
                Return GetSettings().ExcludedPaths.Any(Function(p) String.Equals(p, full, StringComparison.OrdinalIgnoreCase))
            Catch
                Return False
            End Try
        End Function

        ''' <summary>Checks if auto-run task is registered.</summary>
        Public Function IsAutoRunRegistered() As Boolean
            Try
                Dim psi As New ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe"), "/query /tn ""Jim-m-my_AutoAdmin""") With {
                    .CreateNoWindow = True, .UseShellExecute = False, .RedirectStandardOutput = True
                }
                Dim proc = Process.Start(psi)
                proc.WaitForExit(2000)
                Return proc.ExitCode = 0
            Catch
                Return False
            End Try
        End Function

        Private Function ApplyBlock(forceRescan As Boolean) As ZeroHookResult
            Log("Applying ZeroHook ACL block...")
            Dim args As New List(Of String) From {"--autoblock"}
            If forceRescan Then args.Add("--forcerescan")
            Dim result = RunLauncher(args)
            Return ParseResult(result)
        End Function

        Private Function RemoveBlock() As ZeroHookResult
            Log("Removing ZeroHook blocks (full restore)...")
            Dim result = RunLauncher(New String() {"--afterupdate"})
            Return ParseResult(result)
        End Function

        Private Function ScanHooks(targetPIDs As Integer()) As List(Of HookDetectionResult)
            Log("Scanning for overlay hooks...")
            Dim args As New List(Of String) From {"--showallapps"}
            If targetPIDs IsNot Nothing AndAlso targetPIDs.Length > 0 Then
                args.Add("--pids")
                args.Add(String.Join(",", targetPIDs))
            End If
            RunLauncher(args)
            Return GetHookDetections()
        End Function

        Private _lastLauncherExitCode As Integer = -1

        Private Function RunLauncher(args As IEnumerable(Of String)) As String
            Try
                Dim fullArgs As New List(Of String)(args)
                Dim hasDataDir = fullArgs.Any(Function(a) String.Equals(a, "--datadir", StringComparison.OrdinalIgnoreCase))
                If Not hasDataDir Then
                    fullArgs.Add("--datadir")
                    fullArgs.Add(_dataDir)
                End If

                Dim psi As New ProcessStartInfo(_launcherPath) With {
                    .CreateNoWindow = True,
                    .UseShellExecute = False,
                    .RedirectStandardOutput = True,
                    .RedirectStandardError = True,
                    .StandardOutputEncoding = Encoding.UTF8,
                    .StandardErrorEncoding = Encoding.UTF8
                }
                For Each arg In fullArgs
                    psi.ArgumentList.Add(arg)
                Next
                Dim proc = Process.Start(psi)
                Dim outputTask = proc.StandardOutput.ReadToEndAsync()
                Dim errorTask = proc.StandardError.ReadToEndAsync()
                If Not proc.WaitForExit(60000) Then
                    Try
                        proc.Kill()
                    Catch
                    End Try
                    _lastLauncherExitCode = -1
                    Log("Launcher timeout after 60 seconds", LogLevel.Error)
                    Return ""
                End If

                Dim output = outputTask.Result
                Dim errors = errorTask.Result
                _lastLauncherExitCode = proc.ExitCode

                If Not String.IsNullOrEmpty(errors) Then
                    Log($"Launcher stderr: {errors}", LogLevel.Warning)
                End If
                Return output
            Catch ex As Exception
                _lastLauncherExitCode = -1
                Log($"Launcher error: {ex.Message}", LogLevel.Error)
                Return ""
            End Try
        End Function

        Private Function ParseResult(output As String) As ZeroHookResult
            Dim result As New ZeroHookResult With {.Success = True, .Output = output}
            If output.Contains("ERROR") OrElse output.Contains("Failed") Then
                result.Success = False
            End If
            If _lastLauncherExitCode <> 0 Then
                result.Success = False
                result.ErrorMessage = $"Launcher exit code {_lastLauncherExitCode}"
            End If
            If Not output.Contains("RESULT:") Then
                result.Success = False
                If String.IsNullOrWhiteSpace(result.ErrorMessage) Then
                    result.ErrorMessage = "Launcher lieferte keine Ergebniszeile."
                End If
            End If
            ' Extract machine-readable result line, e.g. "RESULT: Blocked=3 AlreadyBlocked=1 Failed=0"
            Dim blockedMatch = Regex.Match(output, "Blocked=(\d+)")
            If blockedMatch.Success Then result.BlockedCount = Integer.Parse(blockedMatch.Groups(1).Value)
            Dim restoredMatch = Regex.Match(output, "Restored=(\d+)")
            If restoredMatch.Success Then result.BlockedCount = Integer.Parse(restoredMatch.Groups(1).Value)
            Dim failedMatch = Regex.Match(output, "Failed=(\d+)")
            If failedMatch.Success Then result.FailedCount = Integer.Parse(failedMatch.Groups(1).Value)
            Return result
        End Function

        Private Sub Log(message As String, Optional level As LogLevel = LogLevel.Info)
            RaiseEvent LogMessage(Me, New LogEventArgs(message, level))
        End Sub

        Private Function Deserialize(Of T)(json As String) As T
            Return Newtonsoft.Json.JsonConvert.DeserializeObject(Of T)(json)
        End Function

        Public Sub Dispose() Implements IDisposable.Dispose
        End Sub
    End Class

    ''' <summary>Result of a ZeroHook operation.</summary>
    Public Class ZeroHookResult
        ''' <summary>Whether the operation succeeded.</summary>
        Public Property Success As Boolean
        ''' <summary>Number of DLLs blocked.</summary>
        Public Property BlockedCount As Integer
        ''' <summary>Number of DLLs that failed to block.</summary>
        Public Property FailedCount As Integer
        ''' <summary>Raw output from the launcher.</summary>
        Public Property Output As String
        ''' <summary>Error message if operation failed.</summary>
        Public Property ErrorMessage As String
    End Class

    ''' <summary>Log container for blocked files.</summary>
    Public Class BlockedFilesLog
        ''' <summary>Timestamp of the log entry.</summary>
        Public Property Timestamp As DateTime
        ''' <summary>Number of DLLs blocked.</summary>
        Public Property BlockedCount As Integer
        ''' <summary>Number of DLLs that failed to block.</summary>
        Public Property FailedCount As Integer
        ''' <summary>List of blocked file entries.</summary>
        Public Property Files As List(Of BlockedFileEntry)
    End Class

    ''' <summary>Windows Service Management (WinUtil/Sophia style).</summary>
    Public Class ServiceManager
        ''' <summary>Raised when a log message is generated.</summary>
        Public Event LogMessage As EventHandler(Of LogEventArgs)

        Private ReadOnly _gamingServices As List(Of ServiceTarget)
        Private ReadOnly _originalFile As String
        Private ReadOnly _originals As New Dictionary(Of String, ServiceOriginalState)(StringComparer.OrdinalIgnoreCase)

        ''' <summary>Initializes a new instance and loads persisted original states.</summary>
        Public Sub New()
            _originalFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                         "Jim-m-my", "service_originals.json")
            _gamingServices = GetDefaultGamingServices()
            For Each svc In _gamingServices
                svc.OriginalStartup = CType(-1, ServiceStartMode)
            Next
            LoadOriginals()
        End Sub

        ''' <summary>Gets the list of known gaming services.</summary>
        Public ReadOnly Property GamingServices As IReadOnlyList(Of ServiceTarget)
            Get
                Return _gamingServices
            End Get
        End Property

        Private Function IsKnownService(serviceName As String) As Boolean
            If String.IsNullOrWhiteSpace(serviceName) Then Return False
            Return _gamingServices.Any(Function(s) String.Equals(s.Name, serviceName, StringComparison.OrdinalIgnoreCase))
        End Function

        Private Sub LoadOriginals()
            Try
                If Not File.Exists(_originalFile) Then Return
                Dim json = File.ReadAllText(_originalFile, Encoding.UTF8)
                Dim loaded = Newtonsoft.Json.JsonConvert.DeserializeObject(Of Dictionary(Of String, ServiceOriginalState))(json)
                If loaded Is Nothing Then Return
                For Each kvp In loaded
                    Dim svc = _gamingServices.FirstOrDefault(
                        Function(s) String.Equals(s.Name, kvp.Key, StringComparison.OrdinalIgnoreCase))
                    If svc Is Nothing OrElse kvp.Value Is Nothing Then Continue For
                    Select Case kvp.Value.Startup
                        Case ServiceStartMode.Automatic, ServiceStartMode.Manual, ServiceStartMode.Disabled
                            Dim state As New ServiceOriginalState With {
                                .Startup = kvp.Value.Startup,
                                .WasRunning = kvp.Value.WasRunning
                            }
                            _originals(svc.Name) = state
                            svc.OriginalStartup = state.Startup
                    End Select
                Next
            Catch ex As Exception
                Log($"Could not load service originals: {ex.Message}", LogLevel.Warning)
            End Try
        End Sub

        Private Function SaveOriginals() As Boolean
            Try
                Dim folder = Path.GetDirectoryName(_originalFile)
                If Not String.IsNullOrWhiteSpace(folder) Then Directory.CreateDirectory(folder)
                Dim json = Newtonsoft.Json.JsonConvert.SerializeObject(_originals, Newtonsoft.Json.Formatting.Indented)
                File.WriteAllText(_originalFile, json, Encoding.UTF8)
                Return True
            Catch ex As Exception
                Log($"Could not save service originals: {ex.Message}", LogLevel.Error)
                Return False
            End Try
        End Function

        ''' <summary>Optimizes services for gaming (stops + sets startup type).</summary>
        Public Function OptimizeAsync() As Task(Of ServiceOperationResult)
            Return Task.Run(Function() Optimize())
        End Function

        ''' <summary>Restores services to their original state.</summary>
        Public Function RestoreAsync() As Task(Of ServiceOperationResult)
            Return Task.Run(Function() Restore())
        End Function

        ''' <summary>Gets current status of all gaming services.</summary>
        Public Function GetStatus() As Dictionary(Of String, ServiceStatusInfo)
            Dim result As New Dictionary(Of String, ServiceStatusInfo)
            For Each svc In _gamingServices
                Try
                    Using sc As New ServiceController(svc.Name)
                        result(svc.Name) = New ServiceStatusInfo With {
                            .Name = svc.Name,
                            .DisplayName = svc.DisplayName,
                            .Status = sc.Status,
                            .StartupType = sc.StartType,
                            .TargetStartup = svc.TargetStartup,
                            .IsOptimized = (sc.StartType = svc.TargetStartup AndAlso sc.Status = ServiceControllerStatus.Stopped)
                        }
                    End Using
                Catch
                    result(svc.Name) = New ServiceStatusInfo With {
                        .Name = svc.Name,
                        .DisplayName = svc.DisplayName,
                        .Status = ServiceControllerStatus.Stopped,
                        .StartupType = ServiceStartMode.Disabled,
                        .TargetStartup = svc.TargetStartup,
                        .IsOptimized = False
                    }
                End Try
            Next
            Return result
        End Function

        ''' <summary>Reads the current start mode of a single service.</summary>
        Public Function GetServiceStartup(serviceName As String) As ServiceStartMode
            Try
                Using sc As New ServiceController(serviceName)
                    Return sc.StartType
                End Using
            Catch
                Return CType(-1, ServiceStartMode)
            End Try
        End Function

        ''' <summary>Sets the start mode of one service (used by game profiles and undo).
        ''' Uses WMI Win32_Service.ChangeStartMode (locale-independent, no sc.exe).</summary>
        Public Function SetServiceStartupAsync(serviceName As String, startup As ServiceStartMode) As Task(Of Boolean)
            Return Task.Run(Function()
                                If Not IsKnownService(serviceName) Then
                                    Log($"[{serviceName}] Startup change refused: service is not in the gaming service list", LogLevel.Warning)
                                    Return False
                                End If
                                Try
                                    Dim wmiStartup As String
                                    Select Case startup
                                        Case ServiceStartMode.Boot : wmiStartup = "Boot"
                                        Case ServiceStartMode.System : wmiStartup = "System"
                                        Case ServiceStartMode.Automatic : wmiStartup = "Automatic"
                                        Case ServiceStartMode.Manual : wmiStartup = "Manual"
                                        Case ServiceStartMode.Disabled : wmiStartup = "Disabled"
                                        Case Else
                                            Log($"[{serviceName}] Invalid startup mode: {startup}", LogLevel.Warning)
                                            Return False
                                    End Select

                                    Using searcher As New ManagementObjectSearcher($"SELECT * FROM Win32_Service WHERE Name = '{serviceName}'")
                                        For Each serviceObj As ManagementObject In searcher.Get()
                                            Dim inParams = serviceObj.GetMethodParameters("ChangeStartMode")
                                            inParams("StartMode") = wmiStartup
                                            Dim outParams = serviceObj.InvokeMethod("ChangeStartMode", inParams, Nothing)
                                            Dim returnValue = Convert.ToUInt32(outParams("ReturnValue"))
                                            If returnValue <> 0 Then
                                                Log($"[{serviceName}] Startup change failed (WMI ReturnValue: {returnValue})", LogLevel.Warning)
                                                Return False
                                            End If
                                            Exit For
                                        Next
                                    End Using
                                    Log($"[{serviceName}] Startup set to {startup}")
                                    Return True
                                Catch ex As Exception
                                    Log($"[{serviceName}] Startup change failed: {ex.Message}", LogLevel.Warning)
                                    Return False
                                End Try
                            End Function)
        End Function

        ''' <summary>Start one service (used by undo).</summary>
        Public Function StartServiceAsync(serviceName As String) As Task(Of Boolean)
            Return Task.Run(Function()
                                If Not IsKnownService(serviceName) Then
                                    Log($"[{serviceName}] Start refused: service is not in the gaming service list", LogLevel.Warning)
                                    Return False
                                End If
                                Try
                                    Using sc As New ServiceController(serviceName)
                                        If sc.Status <> ServiceControllerStatus.Running Then
                                            sc.Start()
                                            sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(5))
                                        End If
                                    End Using
                                    Log($"[{serviceName}] Started")
                                    Return True
                                Catch ex As Exception
                                    Log($"[{serviceName}] Start failed: {ex.Message}", LogLevel.Warning)
                                    Return False
                                End Try
                            End Function)
        End Function

        ''' <summary>Restore one service to its persisted original state (used by per-entry undo).</summary>
        Public Function RestoreServiceAsync(serviceName As String) As Task(Of Boolean)
            Return Task.Run(Function()
                                If Not IsKnownService(serviceName) Then Return False
                                Dim svc = _gamingServices.FirstOrDefault(
                                    Function(s) String.Equals(s.Name, serviceName, StringComparison.OrdinalIgnoreCase))
                                If svc Is Nothing Then Return False
                                Dim result As New ServiceOperationResult()
                                RestoreOne(svc, result)
                                Return result.Success
                            End Function)
        End Function

        Private Function Optimize() As ServiceOperationResult
            Dim result As New ServiceOperationResult()
            Log("Optimizing services for gaming...")
            For Each svc In _gamingServices
                Try
                    Using sc As New ServiceController(svc.Name)
                        Dim original = sc.StartType
                        Dim wasRunning = (sc.Status = ServiceControllerStatus.Running)

                        ' Persist the first observed original state before changing anything.
                        If Not _originals.ContainsKey(svc.Name) Then
                            _originals(svc.Name) = New ServiceOriginalState With {
                                .Startup = original,
                                .WasRunning = wasRunning
                            }
                            If Not SaveOriginals() Then
                                _originals.Remove(svc.Name)
                                result.Errors(svc.Name) = "Original state could not be saved"
                                Continue For
                            End If
                        End If
                        svc.OriginalStartup = _originals(svc.Name).Startup

                        ' Change startup type if needed (WMI approach - .NET 9 StartType setter not available in 9.0.0 package)
                        If sc.StartType <> svc.TargetStartup Then
                            If SetServiceStartupAsync(svc.Name, svc.TargetStartup).Result Then
                                Log($"  [{svc.Name}] Startup: {original} -> {svc.TargetStartup}")
                                result.Changed.Add(svc.Name)
                            Else
                                result.Errors(svc.Name) = "Startup change failed"
                            End If
                        End If

                        ' Stop if running
                        If sc.Status = ServiceControllerStatus.Running Then
                            sc.Stop()
                            sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(5))
                            Log($"  [{svc.Name}] Stopped")
                            result.Stopped.Add(svc.Name)
                        End If
                    End Using
                Catch ex As Exception
                    Log($"  [{svc.Name}] Error: {ex.Message}", LogLevel.Warning)
                    result.Errors(svc.Name) = ex.Message
                End Try
            Next
            result.Success = result.Errors.Count = 0
            Return result
        End Function

        Private Function Restore() As ServiceOperationResult
            Dim result As New ServiceOperationResult()
            Log("Restoring services...")
            For Each svc In _gamingServices
                RestoreOne(svc, result)
            Next
            result.Success = result.Errors.Count = 0
            Return result
        End Function

        Private Sub RestoreOne(svc As ServiceTarget, result As ServiceOperationResult)
            Dim state As ServiceOriginalState = Nothing
            If Not _originals.TryGetValue(svc.Name, state) Then
                ' Never touch a service for which no original state was recorded.
                Return
            End If

            Dim serviceOk = True
            Try
                Using sc As New ServiceController(svc.Name)
                    If state.Startup <> CType(-1, ServiceStartMode) AndAlso sc.StartType <> state.Startup Then
                        If SetServiceStartupAsync(svc.Name, state.Startup).Result Then
                            Log($"  [{svc.Name}] Startup restored to {state.Startup}")
                            result.Changed.Add(svc.Name)
                        Else
                            result.Errors(svc.Name) = "Startup restore failed"
                            serviceOk = False
                        End If
                    End If

                    ' Only start services that were running before the first optimize.
                    If state.WasRunning AndAlso sc.Status = ServiceControllerStatus.Stopped Then
                        sc.Start()
                        sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(5))
                        Log($"  [{svc.Name}] Started")
                        result.Started.Add(svc.Name)
                    End If
                End Using
            Catch ex As Exception
                Log($"  [{svc.Name}] Error: {ex.Message}", LogLevel.Warning)
                result.Errors(svc.Name) = ex.Message
                serviceOk = False
            End Try

            If Not serviceOk Then Return
            _originals.Remove(svc.Name)
            If SaveOriginals() Then
                svc.OriginalStartup = CType(-1, ServiceStartMode)
            Else
                ' Keep the entry in memory and on disk so a later restore can retry.
                _originals(svc.Name) = state
                result.Errors(svc.Name) = "Restore applied, but service_originals.json could not be updated"
            End If
        End Sub

        Private Sub Log(message As String, Optional level As LogLevel = LogLevel.Info)
            RaiseEvent LogMessage(Me, New LogEventArgs(message, level))
        End Sub

        Private Function GetDefaultGamingServices() As List(Of ServiceTarget)
            Return New List(Of ServiceTarget) From {
                New ServiceTarget With {.Name = "SysMain", .DisplayName = "Superfetch / SysMain", .TargetStartup = ServiceStartMode.Disabled, .Description = "Causes disk spikes", .Category = "Performance", .RiskLevel = RiskLevel.Low},
                New ServiceTarget With {.Name = "WSearch", .DisplayName = "Windows Search Indexer", .TargetStartup = ServiceStartMode.Disabled, .Description = "High CPU/Disk during indexing", .Category = "Performance", .RiskLevel = RiskLevel.Low},
                New ServiceTarget With {.Name = "DiagTrack", .DisplayName = "Connected User Experiences and Telemetry", .TargetStartup = ServiceStartMode.Disabled, .Description = "Windows telemetry", .Category = "Telemetry", .RiskLevel = RiskLevel.Low},
                New ServiceTarget With {.Name = "WerSvc", .DisplayName = "Windows Error Reporting", .TargetStartup = ServiceStartMode.Disabled, .Description = "Crash reporting overhead", .Category = "Telemetry", .RiskLevel = RiskLevel.Low},
                New ServiceTarget With {.Name = "MapsBroker", .DisplayName = "Downloaded Maps Manager", .TargetStartup = ServiceStartMode.Disabled, .Description = "Unused for gaming", .Category = "Bloatware", .RiskLevel = RiskLevel.Low},
                New ServiceTarget With {.Name = "RetailDemo", .DisplayName = "Retail Demo Service", .TargetStartup = ServiceStartMode.Disabled, .Description = "Retail mode only", .Category = "Bloatware", .RiskLevel = RiskLevel.Low},
                New ServiceTarget With {.Name = "dmwappushservice", .DisplayName = "WAP Push Message Routing", .TargetStartup = ServiceStartMode.Disabled, .Description = "Unused", .Category = "Bloatware", .RiskLevel = RiskLevel.Low},
                New ServiceTarget With {.Name = "XblAuthManager", .DisplayName = "Xbox Live Auth Manager", .TargetStartup = ServiceStartMode.Manual, .Description = "Xbox services (stop if not using MS Store games)", .Category = "Xbox", .RiskLevel = RiskLevel.Medium},
                New ServiceTarget With {.Name = "XblGameSave", .DisplayName = "Xbox Live Game Save", .TargetStartup = ServiceStartMode.Manual, .Description = "Xbox cloud saves", .Category = "Xbox", .RiskLevel = RiskLevel.Medium},
                New ServiceTarget With {.Name = "XboxNetApiSvc", .DisplayName = "Xbox Live Networking", .TargetStartup = ServiceStartMode.Manual, .Description = "Xbox networking", .Category = "Xbox", .RiskLevel = RiskLevel.Medium},
                New ServiceTarget With {.Name = "SharedAccess", .DisplayName = "Internet Connection Sharing", .TargetStartup = ServiceStartMode.Manual, .Description = "Hotspot sharing", .Category = "Network", .RiskLevel = RiskLevel.Medium},
                New ServiceTarget With {.Name = "StorSvc", .DisplayName = "Storage Service", .TargetStartup = ServiceStartMode.Manual, .Description = "Storage tiering", .Category = "Storage", .RiskLevel = RiskLevel.Medium},
                New ServiceTarget With {.Name = "DoSvc", .DisplayName = "Delivery Optimization", .TargetStartup = ServiceStartMode.Disabled, .Description = "P2P update sharing", .Category = "Network", .RiskLevel = RiskLevel.Low}
            }
        End Function
    End Class

    Public Class ServiceStatusInfo
        Public Property Name As String
        Public Property DisplayName As String
        Public Property Status As ServiceControllerStatus
        Public Property StartupType As ServiceStartMode
        Public Property TargetStartup As ServiceStartMode
        Public Property IsOptimized As Boolean
    End Class

    ''' <summary>Persisted original state of a gaming service.</summary>
    Public Class ServiceOriginalState
        Public Property Startup As ServiceStartMode
        Public Property WasRunning As Boolean
    End Class

    Public Class ServiceOperationResult
        Public Property Success As Boolean
        Public Property Stopped As New List(Of String)
        Public Property Started As New List(Of String)
        Public Property Changed As New List(Of String)
        Public Property Errors As New Dictionary(Of String, String)
    End Class

    ''' <summary>Registry Tweak Manager (WinUtil/Sophia/Atlas declarative style)</summary>
    Public Class RegistryTweakManager
        Public Event LogMessage As EventHandler(Of LogEventArgs)

        Private Const MissingValue As String = "__JIM_M_MY_VALUE_MISSING__"

        Private ReadOnly _tweaks As List(Of RegistryTweak)
        Private ReadOnly _originalValues As New Dictionary(Of String, String)
        Private ReadOnly _originalFile As String

        Public Sub New()
            _tweaks = GetDefaultTweaks()
            Dim dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jim-m-my")
            Directory.CreateDirectory(dataDir)
            _originalFile = Path.Combine(dataDir, "registry_originals.json")
            LoadOriginals()
        End Sub

        Public ReadOnly Property Tweaks As IReadOnlyList(Of RegistryTweak)
            Get
                Return _tweaks
            End Get
        End Property

        Public Function ApplyAsync(Optional categories As IEnumerable(Of String) = Nothing) As Task(Of TweakOperationResult)
            Return Task.Run(Function() Apply(categories))
        End Function

        Public Function RevertAsync(Optional categories As IEnumerable(Of String) = Nothing) As Task(Of TweakOperationResult)
            Return Task.Run(Function() Revert(categories))
        End Function

        Public Function GetCurrentState() As Dictionary(Of String, Object)
            Dim result As New Dictionary(Of String, Object)
            For Each tweak In _tweaks
                Try
                    Dim key = RegistryKey.OpenBaseKey(If(tweak.Path.StartsWith("HKLM"), RegistryHive.LocalMachine, RegistryHive.CurrentUser), RegistryView.Registry64)
                    Dim subKey = key.OpenSubKey(tweak.Path.Substring(tweak.Path.IndexOf("\") + 1), False)
                    If subKey IsNot Nothing Then
                        result($"{tweak.Path}\{tweak.Name}") = subKey.GetValue(tweak.Name)
                    Else
                        result($"{tweak.Path}\{tweak.Name}") = "KEY_NOT_FOUND"
                    End If
                Catch
                    result($"{tweak.Path}\{tweak.Name}") = "ERROR"
                End Try
            Next
            Return result
        End Function

        Private Function Apply(categories As IEnumerable(Of String)) As TweakOperationResult
            Dim result As New TweakOperationResult()
            Dim filtered = If(categories IsNot Nothing, _tweaks.Where(Function(t) categories.Contains(t.Category)).ToList(), _tweaks)

            Log($"Applying {filtered.Count} registry tweaks...")
            For Each tweak In filtered
                Try
                    Dim root = If(tweak.Path.StartsWith("HKLM"), RegistryHive.LocalMachine, RegistryHive.CurrentUser)
                    Dim subPath = tweak.Path.Substring(tweak.Path.IndexOf("\") + 1)

                    Using baseKey = RegistryKey.OpenBaseKey(root, RegistryView.Registry64)
                        Using subKey = baseKey.CreateSubKey(subPath, RegistryKeyPermissionCheck.ReadWriteSubTree)
                            ' Store the real current value (sentinel when the value does not exist)
                            Dim current = subKey.GetValue(tweak.Name, MissingValue)
                            _originalValues($"{tweak.Path}\{tweak.Name}") = Convert.ToString(current, Globalization.CultureInfo.InvariantCulture)

                            ' Apply
                            subKey.SetValue(tweak.Name, tweak.Value, tweak.Type)
                            Log($"  [APPLIED] {tweak.Path}\{tweak.Name} = {tweak.Value} ({tweak.Description})")
                            result.Applied.Add(tweak.Name)
                        End Using
                    End Using
                Catch ex As Exception
                    Log($"  [{tweak.Name}] Error: {ex.Message}", LogLevel.Warning)
                    result.Errors(tweak.Name) = ex.Message
                End Try
            Next
            SaveOriginals()
            result.Success = result.Errors.Count = 0
            Return result
        End Function

        ''' <summary>Revert one tweak by name or full path (used by change-log undo).</summary>
        Public Function RevertTweakAsync(tweakNameOrPath As String) As Task(Of Boolean)
            Return Task.Run(Function()
                                Dim matches = _tweaks.Where(Function(t) t.Name = tweakNameOrPath OrElse
                                                                   $"{t.Path}\{t.Name}" = tweakNameOrPath).ToList()
                                If matches.Count = 0 Then Return False
                                Dim allOk = True
                                For Each tweak In matches
                                    allOk = RevertSingle(tweak) AndAlso allOk
                                Next
                                SaveOriginals()
                                Return allOk
                            End Function)
        End Function

        ''' <summary>Apply a custom registry tweak from profile override (saves original value for undo).</summary>
        Public Function ApplyCustomTweakAsync(path As String, name As String, value As Object, kind As RegistryValueKind, description As String) As Task(Of Boolean)
            Return Task.Run(Function()
                                Try
                                    Dim root = If(path.StartsWith("HKLM"), RegistryHive.LocalMachine, RegistryHive.CurrentUser)
                                    Dim subPath = path.Substring(path.IndexOf("\") + 1)
                                    Dim valueKey = $"{path}\{name}"

                                    Using baseKey = RegistryKey.OpenBaseKey(root, RegistryView.Registry64)
                                        Using subKey = baseKey.CreateSubKey(subPath, RegistryKeyPermissionCheck.ReadWriteSubTree)
                                            ' Store original value
                                            Dim current = subKey.GetValue(name, MissingValue)
                                            _originalValues(valueKey) = Convert.ToString(current, Globalization.CultureInfo.InvariantCulture)

                                            ' Apply new value
                                            subKey.SetValue(name, value, kind)
                                            Log($"  [PROFILE OVERRIDE] {valueKey} = {value} ({kind}) - {description}")
                                        End Using
                                    End Using
                                    SaveOriginals()
                                    Return True
                                Catch ex As Exception
                                    Log($"  [PROFILE OVERRIDE ERROR] {path}\{name}: {ex.Message}", LogLevel.Warning)
                                    Return False
                                End Try
                            End Function)
        End Function

        ''' <summary>Revert a custom registry tweak from profile override (used by undo).</summary>
        Public Function RevertCustomTweakAsync(path As String, name As String) As Task(Of Boolean)
            Return Task.Run(Function()
                                Try
                                    Dim root = If(path.StartsWith("HKLM"), RegistryHive.LocalMachine, RegistryHive.CurrentUser)
                                    Dim subPath = path.Substring(path.IndexOf("\") + 1)
                                    Dim valueKey = $"{path}\{name}"

                                    Using baseKey = RegistryKey.OpenBaseKey(root, RegistryView.Registry64)
                                        Using subKey = baseKey.OpenSubKey(subPath, True)
                                            If subKey Is Nothing Then Return False

                                            Dim raw As String = Nothing
                                            If Not _originalValues.TryGetValue(valueKey, raw) Then Return False

                                            If raw = MissingValue Then
                                                subKey.DeleteValue(name, False)
                                                Log($"  [PROFILE OVERRIDE REVERT] {valueKey} (value removed)")
                                            Else
                                                Dim kind = GetRegistryValueKind(subKey.GetValueKind(name))
                                                subKey.SetValue(name, ConvertOriginal(raw, kind), kind)
                                                Log($"  [PROFILE OVERRIDE REVERT] {valueKey} = {raw}")
                                            End If
                                            Return True
                                        End Using
                                    End Using
                                Catch ex As Exception
                                    Log($"  [PROFILE OVERRIDE REVERT ERROR] {path}\{name}: {ex.Message}", LogLevel.Warning)
                                    Return False
                                End Try
                            End Function)
        End Function

        Private Function GetRegistryValueKind(kind As RegistryValueKind) As RegistryValueKind
            Return kind
        End Function

        Private Function Revert(categories As IEnumerable(Of String)) As TweakOperationResult
            Dim result As New TweakOperationResult()
            Dim filtered = If(categories IsNot Nothing, _tweaks.Where(Function(t) categories.Contains(t.Category)).ToList(), _tweaks)

            Log($"Reverting {filtered.Count} registry tweaks...")
            For Each tweak In filtered
                Try
                    If RevertSingle(tweak) Then
                        result.Reverted.Add(tweak.Name)
                    Else
                        result.Errors(tweak.Name) = "Revert failed"
                    End If
                Catch ex As Exception
                    Log($"  [{tweak.Name}] Error: {ex.Message}", LogLevel.Warning)
                    result.Errors(tweak.Name) = ex.Message
                End Try
            Next
            SaveOriginals()
            result.Success = result.Errors.Count = 0
            Return result
        End Function

        Private Function RevertSingle(tweak As RegistryTweak) As Boolean
            Try
                Dim root = If(tweak.Path.StartsWith("HKLM"), RegistryHive.LocalMachine, RegistryHive.CurrentUser)
                Dim subPath = tweak.Path.Substring(tweak.Path.IndexOf("\") + 1)
                Dim valueKey = $"{tweak.Path}\{tweak.Name}"

                Using baseKey = RegistryKey.OpenBaseKey(root, RegistryView.Registry64)
                    Using subKey = baseKey.OpenSubKey(subPath, True)
                        If subKey Is Nothing Then Return False

                        Dim raw As String = Nothing
                        If Not _originalValues.TryGetValue(valueKey, raw) Then
                            raw = Convert.ToString(tweak.OriginalValue, Globalization.CultureInfo.InvariantCulture)
                        End If

                        If raw = MissingValue Then
                            subKey.DeleteValue(tweak.Name, False)
                            Log($"  [REVERTED] {valueKey} (value removed)")
                        Else
                            subKey.SetValue(tweak.Name, ConvertOriginal(raw, tweak.Type), tweak.Type)
                            Log($"  [REVERTED] {valueKey} = {raw}")
                        End If
                        Return True
                    End Using
                End Using
            Catch ex As Exception
                Log($"  [{tweak.Name}] Revert error: {ex.Message}", LogLevel.Warning)
                Return False
            End Try
        End Function

        Private Shared Function ConvertOriginal(raw As String, kind As RegistryValueKind) As Object
            Select Case kind
                Case RegistryValueKind.DWord
                    Return Convert.ToInt32(raw, Globalization.CultureInfo.InvariantCulture)
                Case RegistryValueKind.QWord
                    Return Convert.ToInt64(raw, Globalization.CultureInfo.InvariantCulture)
                Case RegistryValueKind.Binary
                    Return Convert.FromBase64String(raw)
                Case Else
                    Return raw
            End Select
        End Function

        Private Sub LoadOriginals()
            Try
                If File.Exists(_originalFile) Then
                    Dim json = File.ReadAllText(_originalFile, Encoding.UTF8)
                    Dim loaded = Newtonsoft.Json.JsonConvert.DeserializeObject(Of Dictionary(Of String, String))(json)
                    If loaded IsNot Nothing Then
                        For Each kvp In loaded
                            _originalValues(kvp.Key) = kvp.Value
                        Next
                    End If
                End If
            Catch
            End Try
        End Sub

        Private Sub SaveOriginals()
            Try
                File.WriteAllText(_originalFile, Newtonsoft.Json.JsonConvert.SerializeObject(_originalValues), Encoding.UTF8)
            Catch
            End Try
        End Sub

        Private Sub Log(message As String, Optional level As LogLevel = LogLevel.Info)
            RaiseEvent LogMessage(Me, New LogEventArgs(message, level))
        End Sub

        Private Function GetDefaultTweaks() As List(Of RegistryTweak)
            Dim tweaks As New List(Of RegistryTweak)
                ' Network & Responsiveness (WinUtil/Atlas)
                tweaks.Add(New RegistryTweak With {.Path = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", .Name = "NetworkThrottlingIndex", .Value = -1, .Type = RegistryValueKind.DWord, .OriginalValue = 10, .Category = "Network", .Description = "Disable network throttling for multimedia", .Source = "WinUtil/Atlas", .RequiresAdmin = True})
                tweaks.Add(New RegistryTweak With {.Path = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", .Name = "SystemResponsiveness", .Value = 0, .Type = RegistryValueKind.DWord, .OriginalValue = 20, .Category = "Responsiveness", .Description = "Maximum system responsiveness for games", .Source = "WinUtil/Atlas", .RequiresAdmin = True})
                tweaks.Add(New RegistryTweak With {.Path = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", .Name = "Priority", .Value = 6, .Type = RegistryValueKind.DWord, .OriginalValue = 0, .Category = "Responsiveness", .Description = "High priority for multimedia tasks", .Source = "Atlas", .RequiresAdmin = True})

                ' HAGS
                tweaks.Add(New RegistryTweak With {.Path = "HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", .Name = "HwSchMode", .Value = 2, .Type = RegistryValueKind.DWord, .OriginalValue = 1, .Category = "Graphics", .Description = "Enable Hardware Accelerated GPU Scheduling", .Source = "WinUtil", .RequiresAdmin = True, .RequiresReboot = True})

                ' Game Mode (documented value; keep Game Mode enabled for gaming)
                tweaks.Add(New RegistryTweak With {.Path = "HKCU:\SOFTWARE\Microsoft\GameBar", .Name = "AutoGameModeEnabled", .Value = 1, .Type = RegistryValueKind.DWord, .OriginalValue = 1, .Category = "GameMode", .Description = "Enable Game Mode", .Source = "WinUtil"})

                ' Game Bar / DVR background recording (reversible via captured original values)
                tweaks.Add(New RegistryTweak With {.Path = "HKCU:\System\GameConfigStore", .Name = "GameDVR_Enabled", .Value = 0, .Type = RegistryValueKind.DWord, .OriginalValue = 1, .Category = "GameBar", .Description = "Disable Game DVR background recording", .Source = "WinUtil"})
                tweaks.Add(New RegistryTweak With {.Path = "HKCU:\Software\Microsoft\Windows\CurrentVersion\GameDVR", .Name = "AppCaptureEnabled", .Value = 0, .Type = RegistryValueKind.DWord, .OriginalValue = 1, .Category = "GameBar", .Description = "Disable Game Bar app capture", .Source = "WinUtil"})

                ' Windows Error Reporting
                tweaks.Add(New RegistryTweak With {.Path = "HKLM:\SOFTWARE\Microsoft\Windows\Windows Error Reporting", .Name = "Disabled", .Value = 1, .Type = RegistryValueKind.DWord, .OriginalValue = 0, .Category = "Telemetry", .Description = "Disable WER", .Source = "Sophia", .RequiresAdmin = True})

                ' Prefetch/Superfetch
                tweaks.Add(New RegistryTweak With {.Path = "HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters", .Name = "EnableSuperfetch", .Value = 0, .Type = RegistryValueKind.DWord, .OriginalValue = 3, .Category = "Performance", .Description = "Disable Superfetch", .Source = "WinUtil", .RequiresAdmin = True})
                tweaks.Add(New RegistryTweak With {.Path = "HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters", .Name = "EnablePrefetcher", .Value = 0, .Type = RegistryValueKind.DWord, .OriginalValue = 3, .Category = "Performance", .Description = "Disable Prefetcher", .Source = "WinUtil", .RequiresAdmin = True})

                ' Telemetry
                tweaks.Add(New RegistryTweak With {.Path = "HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection", .Name = "AllowTelemetry", .Value = 0, .Type = RegistryValueKind.DWord, .OriginalValue = 1, .Category = "Telemetry", .Description = "Disable telemetry (policy)", .Source = "Sophia/WinUtil", .RequiresAdmin = True})
                tweaks.Add(New RegistryTweak With {.Path = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", .Name = "AllowTelemetry", .Value = 0, .Type = RegistryValueKind.DWord, .OriginalValue = 1, .Category = "Telemetry", .Description = "Disable telemetry (legacy)", .Source = "Sophia", .RequiresAdmin = True})

                ' Delivery Optimization
                tweaks.Add(New RegistryTweak With {.Path = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Config", .Name = "DODownloadMode", .Value = 0, .Type = RegistryValueKind.DWord, .OriginalValue = 99, .Category = "Network", .Description = "Disable P2P delivery optimization", .Source = "WinUtil", .RequiresAdmin = True})

                ' Visual Effects - Best Performance
                tweaks.Add(New RegistryTweak With {.Path = "HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", .Name = "VisualFXSetting", .Value = 2, .Type = RegistryValueKind.DWord, .OriginalValue = 0, .Category = "Visual", .Description = "Adjust for best performance", .Source = "Atlas"})

                ' Background Apps
                tweaks.Add(New RegistryTweak With {.Path = "HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", .Name = "GlobalUserDisabled", .Value = 1, .Type = RegistryValueKind.DWord, .OriginalValue = 0, .Category = "BackgroundApps", .Description = "Disable background apps globally", .Source = "WinUtil"})

                ' Search Indexing
                tweaks.Add(New RegistryTweak With {.Path = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\SearchSettings", .Name = "IsDynamicIndexingEnabled", .Value = 0, .Type = RegistryValueKind.DWord, .OriginalValue = 1, .Category = "Search", .Description = "Disable dynamic indexing", .Source = "Sophia", .RequiresAdmin = True})

                ' Widgets
                tweaks.Add(New RegistryTweak With {.Path = "HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Dsh", .Name = "IsWidgetsAllowed", .Value = 0, .Type = RegistryValueKind.DWord, .OriginalValue = 1, .Category = "UI", .Description = "Disable Widgets", .Source = "WinUtil"})

                ' Consumer Features (ads/suggestions)
                tweaks.Add(New RegistryTweak With {.Path = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", .Name = "DisableConsumerFeatures", .Value = 1, .Type = RegistryValueKind.DWord, .OriginalValue = 0, .Category = "Bloatware", .Description = "Disable consumer features", .Source = "WinUtil/Sophia", .RequiresAdmin = True})

                ' IPv6
                tweaks.Add(New RegistryTweak With {.Path = "HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters", .Name = "DisabledComponents", .Value = &HFF, .Type = RegistryValueKind.DWord, .OriginalValue = 0, .Category = "Network", .Description = "Disable IPv6", .Source = "WinUtil", .RequiresAdmin = True, .RequiresReboot = True})
            Return tweaks
        End Function
    End Class

    Public Class TweakOperationResult
        Public Property Success As Boolean
        Public Property Applied As New List(Of String)
        Public Property Reverted As New List(Of String)
        Public Property Errors As New Dictionary(Of String, String)
    End Class

    ''' <summary>Power Plan Manager</summary>
    Public Class PowerPlanManager
        Public Event LogMessage As EventHandler(Of LogEventArgs)

        Public Shared ReadOnly Plans As New Dictionary(Of String, PowerPlan) From {
            {"UltimatePerformance", New PowerPlan With {.Guid = "e9a42b02-d5df-448d-aa00-03f14749eb61", .Name = "Ultimate Performance", .Description = "Atlas/WinUtil - Maximum performance, no power saving", .IsDefault = False}},
            {"HighPerformance", New PowerPlan With {.Guid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", .Name = "High Performance", .Description = "Standard high performance plan", .IsDefault = False}},
            {"Balanced", New PowerPlan With {.Guid = "381b4222-f694-41f0-9685-ff5bb260df2e", .Name = "Balanced", .Description = "Default Windows balanced plan", .IsDefault = True}},
            {"PowerSaver", New PowerPlan With {.Guid = "a1841308-3541-4fab-bc81-f71556f20b4a", .Name = "Power Saver", .Description = "Maximum power saving", .IsDefault = False}}
        }

        Public Function SetPlanAsync(planKey As String) As Task(Of Boolean)
            Return Task.Run(Function() SetPlan(planKey))
        End Function

        Public Function GetCurrentPlan() As String
            Try
                Dim psi As New ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "powercfg.exe"), "/getactivescheme") With {.CreateNoWindow = True, .UseShellExecute = False, .RedirectStandardOutput = True}
                Dim proc = Process.Start(psi)
                Dim output = proc.StandardOutput.ReadToEnd()
                proc.WaitForExit()
                Dim match = Regex.Match(output, "([0-9a-f-]{36})")
                If match.Success Then Return match.Groups(1).Value.ToLower()
            Catch
            End Try
            Return ""
        End Function

        Public Function GetCurrentPlanName() As String
            Dim guid = GetCurrentPlan()
            For Each kvp In Plans
                If kvp.Value.Guid.Equals(guid, StringComparison.OrdinalIgnoreCase) Then Return kvp.Value.Name
            Next
            Return "Unknown"
        End Function

        Private Function SetPlan(planKeyOrGuid As String) As Boolean
            If String.IsNullOrWhiteSpace(planKeyOrGuid) Then Return False

            Dim plan As PowerPlan = Nothing
            If Plans.ContainsKey(planKeyOrGuid) Then
                plan = Plans(planKeyOrGuid)
            Else
                plan = Plans.Values.FirstOrDefault(Function(p) p.Guid.Equals(planKeyOrGuid, StringComparison.OrdinalIgnoreCase))
            End If
            If plan Is Nothing Then
                Log($"Unknown power plan: {planKeyOrGuid}", LogLevel.Warning)
                Return False
            End If

            Try
                Dim exitCode = RunPowerCfg($"/setactive {plan.Guid}")
                ' Ultimate Performance is not present on every Windows edition; create it on demand.
                If exitCode <> 0 AndAlso plan.Guid = Plans("UltimatePerformance").Guid Then
                    RunPowerCfg("-duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61")
                    exitCode = RunPowerCfg($"/setactive {plan.Guid}")
                End If
                If exitCode = 0 Then
                    Log($"Power plan set to: {plan.Name}")
                    Return True
                End If
                Log($"Power plan could not be activated: {plan.Name}", LogLevel.Warning)
                Return False
            Catch ex As Exception
                Log($"Power plan error: {ex.Message}", LogLevel.Error)
                Return False
            End Try
        End Function

        Private Shared Function RunPowerCfg(arguments As String) As Integer
            Dim psi As New ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "powercfg.exe"), arguments) With {
                .CreateNoWindow = True,
                .UseShellExecute = False,
                .RedirectStandardOutput = True,
                .RedirectStandardError = True
            }
            Using proc = Process.Start(psi)
                proc.WaitForExit(10000)
                Return proc.ExitCode
            End Using
        End Function

        Private Sub Log(message As String, Optional level As LogLevel = LogLevel.Info)
            RaiseEvent LogMessage(Me, New LogEventArgs(message, level))
        End Sub
    End Class

    ''' <summary>Timer Resolution Manager (1ms for gaming)</summary>
    Public Class TimerResolutionManager
        Public Event LogMessage As EventHandler(Of LogEventArgs)

        Private _isSet As Boolean = False

        <System.Runtime.InteropServices.DllImport("ntdll.dll")>
        Private Shared Function NtSetTimerResolution(DesiredResolution As UInteger, SetResolution As Boolean, ByRef CurrentResolution As UInteger) As Integer
        End Function

        <System.Runtime.InteropServices.DllImport("winmm.dll")>
        Private Shared Function timeBeginPeriod(uPeriod As UInteger) As UInteger
        End Function

        <System.Runtime.InteropServices.DllImport("winmm.dll")>
        Private Shared Function timeEndPeriod(uPeriod As UInteger) As UInteger
        End Function

        Public ReadOnly Property IsActive As Boolean
            Get
                Return _isSet
            End Get
        End Property

        Public Function SetResolutionAsync(enable As Boolean) As Task(Of Boolean)
            Return Task.Run(Function() SetResolution(enable))
        End Function

        Public Function GetCurrentResolution() As Single
            Try
                Dim current As UInteger = 0
                NtSetTimerResolution(0, False, current)
                Return CSng(current / 10000.0) ' Convert 100ns units to ms
            Catch
                Return 15.6 ' Default Windows resolution
            End Try
        End Function

        Private Function SetResolution(enable As Boolean) As Boolean
            Try
                If enable AndAlso Not _isSet Then
                    Dim result = NtSetTimerResolution(10000, True, 0) ' 1ms = 10000 * 100ns
                    If result <> 0 Then
                        ' Fallback to winmm
                        timeBeginPeriod(1)
                    End If
                    _isSet = True
                    Log("Timer resolution set to 1ms")
                    Return True
                ElseIf Not enable AndAlso _isSet Then
                    Dim result = NtSetTimerResolution(0, False, 0)
                    If result <> 0 Then
                        timeEndPeriod(1)
                    End If
                    _isSet = False
                    Log("Timer resolution restored to default")
                    Return True
                End If
                Return True
            Catch ex As Exception
                Log($"Timer resolution error: {ex.Message}", LogLevel.Error)
                Return False
            End Try
        End Function

        Private Sub Log(message As String, Optional level As LogLevel = LogLevel.Info)
            RaiseEvent LogMessage(Me, New LogEventArgs(message, level))
        End Sub
    End Class

    ''' <summary>RGB/Peripheral Software Manager</summary>
    Public Class RGBManager
        Public Event LogMessage As EventHandler(Of LogEventArgs)

        Private ReadOnly _rgbProcesses As String() = {
            "razer synapse", "razer central", "razerchromasdk", "rzsynapse",
            "logitech gaming software", "lghub", "lcore", "g-hub",
            "corsair icue", "icue", "corsair.service",
            "steelseries engine", "steelseriesengine", "steelseriesengine3",
            "msi dragon center", "dragoncenter", "msicenter",
            "asus aura", "aura", "lightingservice", "armourycrateservice",
            "gigabyte rgb fusion", "rgbfusion", "fusion",
            "asus armory crate", "armourycrate",
            "openrgb", "openrgb-server",
            "signalrgb", "signalrgb-service",
            "jacknet rgb sync", "jacknetrgbsync",
            "artemis", "artemis-rgb"
        }

        Public Function StopRGBAsync() As Task(Of RGBResult)
            Return Task.Run(Function() StopRGB())
        End Function

        Public Function RestoreRGBAsync() As Task(Of RGBResult)
            Return Task.Run(Function() RestoreRGB())
        End Function

        Public Function GetRGBStatus() As Dictionary(Of String, Boolean)
            Dim result As New Dictionary(Of String, Boolean)
            For Each name In _rgbProcesses
                Try
                    result(name) = Process.GetProcessesByName(name).Length > 0
                Catch
                    result(name) = False
                End Try
            Next
            Return result
        End Function

        Private Function StopRGB() As RGBResult
            Dim result As New RGBResult()
            Log("Stopping RGB/peripheral software...")
            For Each name In _rgbProcesses
                Try
                    Dim procs = Process.GetProcessesByName(name)
                    For Each proc In procs
                        proc.CloseMainWindow()
                        Thread.Sleep(500)
                        If Not proc.HasExited Then proc.Kill()
                        result.Stopped.Add($"{proc.ProcessName} (PID: {proc.Id})")
                        Log($"  Stopped: {proc.ProcessName}")
                    Next
                Catch ex As Exception
                    result.Errors(name) = ex.Message
                End Try
            Next
            result.Success = result.Errors.Count = 0
            Return result
        End Function

        Private Function RestoreRGB() As RGBResult
            Dim result As New RGBResult()
            Log("RGB software restore requested (manual restart needed)")
            result.Success = True
            Return result
        End Function

        Private Sub Log(message As String, Optional level As LogLevel = LogLevel.Info)
            RaiseEvent LogMessage(Me, New LogEventArgs(message, level))
        End Sub
    End Class

    Public Class RGBResult
        Public Property Success As Boolean
        Public Property Stopped As New List(Of String)
        Public Property Errors As New Dictionary(Of String, String)
    End Class

    ''' <summary>Game Profile Manager</summary>
    Public Class GameProfileManager
        Public Event LogMessage As EventHandler(Of LogEventArgs)

        Private ReadOnly _profilesDir As String
        Private ReadOnly _profiles As New Dictionary(Of String, GameProfile)

        Public Sub New()
            _profilesDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jim-m-my\GameProfiles")
            Directory.CreateDirectory(_profilesDir)
            LoadProfiles()
        End Sub

        Public ReadOnly Property Profiles As IReadOnlyDictionary(Of String, GameProfile)
            Get
                Return _profiles
            End Get
        End Property

        Public Function CreateProfile(profile As GameProfile) As Boolean
            Try
                profile.Id = Guid.NewGuid().ToString()
                profile.CreatedAt = DateTime.Now
                _profiles(profile.Id) = profile
                SaveProfile(profile)
                Log($"Created profile: {profile.Name}")
                Return True
            Catch ex As Exception
                Log($"Create profile error: {ex.Message}", LogLevel.Error)
                Return False
            End Try
        End Function

        Public Function UpdateProfile(profile As GameProfile) As Boolean
            Try
                ' Usage stats (LastUsed/UseCount) are owned by the apply path, not by plain edits.
                _profiles(profile.Id) = profile
                SaveProfile(profile)
                Return True
            Catch ex As Exception
                Log($"Update profile error: {ex.Message}", LogLevel.Error)
                Return False
            End Try
        End Function

        Public Function DeleteProfile(id As String) As Boolean
            Try
                If _profiles.Remove(id) Then
                    Dim filePath = Path.Combine(_profilesDir, $"{id}.json")
                    If File.Exists(filePath) Then File.Delete(filePath)
                    Log($"Deleted profile: {id}")
                    Return True
                End If
                Return False
            Catch ex As Exception
                Log($"Delete profile error: {ex.Message}", LogLevel.Error)
                Return False
            End Try
        End Function

        Public Function DetectGameProcess() As GameProfile
            ' Try to find running game and match to profile
            For Each proc In Process.GetProcesses()
                Try
                    If proc.MainWindowHandle <> IntPtr.Zero AndAlso proc.Id <> Process.GetCurrentProcess().Id Then
                        For Each profile In _profiles.Values
                            If profile.ExecutableNames.Any(Function(n) n.Equals(proc.ProcessName, StringComparison.OrdinalIgnoreCase)) Then
                                Return profile
                            End If
                        Next
                    End If
                Catch
                End Try
            Next
            Return Nothing
        End Function

        ''' <summary>Imports a Magpie configuration (ScaleModels.json and config.json) into a game profile.</summary>
        ''' <param name="magpieConfigPath">Path to Magpie config.json or folder containing it.</param>
        ''' <param name="profileName">Optional profile name (default: auto-detected from config).</param>
        Public Function ImportMagpieConfig(magpieConfigPath As String, Optional profileName As String = "") As GameProfile
            Try
                Dim configFile As String = ""
                Dim scaleModelsFile As String = ""

                If File.Exists(magpieConfigPath) AndAlso Path.GetFileName(magpieConfigPath).Equals("config.json", StringComparison.OrdinalIgnoreCase) Then
                    configFile = magpieConfigPath
                    scaleModelsFile = Path.Combine(Path.GetDirectoryName(magpieConfigPath), "ScaleModels.json")
                ElseIf Directory.Exists(magpieConfigPath) Then
                    configFile = Path.Combine(magpieConfigPath, "config.json")
                    scaleModelsFile = Path.Combine(magpieConfigPath, "ScaleModels.json")
                Else
                    Throw New ArgumentException("Invalid Magpie config path. Must be config.json file or folder containing it.")
                End If

                If Not File.Exists(configFile) Then Throw New FileNotFoundException($"Magpie config.json not found at {configFile}")
                If Not File.Exists(scaleModelsFile) Then Log($"[Magpie Import] ScaleModels.json not found at {scaleModelsFile} (optional)", LogLevel.Warning)

                Dim configJson = File.ReadAllText(configFile, Encoding.UTF8)
                Dim config = Newtonsoft.Json.JsonConvert.DeserializeObject(Of MagpieConfigJson)(configJson)

                Dim profile As New GameProfile() With {
                    .Id = Guid.NewGuid().ToString(),
                    .Name = If(String.IsNullOrWhiteSpace(profileName), "Magpie Import - " & DateTime.Now.ToString("yyyyMMdd_HHmmss"), profileName),
                    .CreatedAt = DateTime.Now,
                    .EnableZeroHook = True,
                    .EnableTimerResolution = True
                }

                ' Map Magpie config to profile
                If config IsNot Nothing Then
                    ' Target executable (from targetProcess or gameExecutable)
                    If Not String.IsNullOrWhiteSpace(config.targetProcess) Then
                        profile.ExecutableNames.Add(config.targetProcess)
                    ElseIf Not String.IsNullOrWhiteSpace(config.gameExecutable) Then
                        profile.ExecutableNames.Add(config.gameExecutable)
                    End If

                    ' Magpie-specific settings
                    profile.Upscaling.Magpie.Enabled = True
                    profile.Upscaling.Magpie.MagpiePath = Path.GetDirectoryName(configFile)
                    profile.Upscaling.Magpie.ScaleModel = config.scaleModel
                    profile.Upscaling.Magpie.Quality = config.quality
                    profile.Upscaling.Magpie.EnableFrameGen = config.enableFrameGen
                    profile.Upscaling.Magpie.FrameGenQuality = config.frameGenQuality
                    profile.Upscaling.Magpie.EnableHDR = config.enableHDR
                    profile.Upscaling.Magpie.Sharpness = config.sharpness
                    profile.Upscaling.Magpie.AutoDetectWindow = config.autoDetectWindow
                    profile.Upscaling.Magpie.WindowClassName = config.windowClassName
                    profile.Upscaling.Magpie.WindowTitle = config.windowTitle
                    profile.Upscaling.Magpie.ScaleFactor = config.scaleFactor
                    profile.Upscaling.Magpie.AdditionalArgs = config.additionalArgs

                    ' Map to generic upscaling config
                    profile.Upscaling.Mode = MapMagpieModeToUpscaleMode(config.scaleModel)
                    profile.Upscaling.Quality = MapMagpieQualityToUpscaleQuality(config.quality)
                    profile.Upscaling.FrameGen = If(config.enableFrameGen, FrameGenMode.FSR3, FrameGenMode.Off)
                    profile.Upscaling.EnableHDR = config.enableHDR
                    profile.Upscaling.Sharpness = config.sharpness
                    profile.Upscaling.CustomResolutionScale = config.scaleFactor
                End If

                ' Read ScaleModels.json if available for model list
                If File.Exists(scaleModelsFile) Then
                    Try
                        Dim modelsJson = File.ReadAllText(scaleModelsFile, Encoding.UTF8)
                        Dim models = Newtonsoft.Json.JsonConvert.DeserializeObject(Of List(Of MagpieScaleModel))(modelsJson)
                        If models IsNot Nothing AndAlso models.Count > 0 Then
                            profile.Upscaling.Magpie.AdditionalArgs &= " | AvailableModels: " & String.Join(", ", models.Select(Function(m) m.name))
                        End If
                    Catch
                    End Try
                End If

                _profiles(profile.Id) = profile
                SaveProfile(profile)
                Log($"[Magpie Import] Created profile: {profile.Name} from {configFile}")
                Return profile
            Catch ex As Exception
                Log($"[Magpie Import] Error: {ex.Message}", LogLevel.Error)
                Return Nothing
            End Try
        End Function

        ''' <summary>Imports an OptiScaler configuration (OptiScaler.ini) into a game profile.</summary>
        ''' <param name="optiscalerIniPath">Path to OptiScaler.ini file or folder containing it.</param>
        ''' <param name="profileName">Optional profile name.</param>
        Public Function ImportOptiScalerConfig(optiscalerIniPath As String, Optional profileName As String = "") As GameProfile
            Try
                Dim iniFile As String = ""

                If File.Exists(optiscalerIniPath) AndAlso Path.GetFileName(optiscalerIniPath).Equals("OptiScaler.ini", StringComparison.OrdinalIgnoreCase) Then
                    iniFile = optiscalerIniPath
                ElseIf Directory.Exists(optiscalerIniPath) Then
                    iniFile = Path.Combine(optiscalerIniPath, "OptiScaler.ini")
                Else
                    Throw New ArgumentException("Invalid OptiScaler path. Must be OptiScaler.ini file or folder containing it.")
                End If

                If Not File.Exists(iniFile) Then Throw New FileNotFoundException($"OptiScaler.ini not found at {iniFile}")

                Dim iniContent = File.ReadAllText(iniFile, Encoding.UTF8)
                Dim iniSections = ParseIniFile(iniContent)

                Dim profile As New GameProfile() With {
                    .Id = Guid.NewGuid().ToString(),
                    .Name = If(String.IsNullOrWhiteSpace(profileName), "OptiScaler Import - " & DateTime.Now.ToString("yyyyMMdd_HHmmss"), profileName),
                    .CreatedAt = DateTime.Now,
                    .EnableZeroHook = True,
                    .EnableTimerResolution = True
                }

                ' Map INI sections to profile
                Dim upscalers = iniSections("Upscalers")
                Dim frameGen = iniSections("FrameGen")
                Dim quality = iniSections("Quality")
                Dim logging = iniSections("Logging")

                ' Try to find target executable from game folder
                Dim gameFolder = Path.GetDirectoryName(iniFile)
                If Directory.Exists(gameFolder) Then
                    Dim exes = Directory.GetFiles(gameFolder, "*.exe", SearchOption.TopDirectoryOnly)
                    For Each exe In exes
                        profile.ExecutableNames.Add(Path.GetFileNameWithoutExtension(exe))
                    Next
                End If

                profile.Upscaling.OptiScaler.Enabled = True
                profile.Upscaling.OptiScaler.OptiScalerPath = gameFolder

                If upscalers IsNot Nothing Then
                    profile.Upscaling.OptiScaler.Upscaler = GetIniValue(upscalers, "Upscaler", "FSR2")
                    profile.Upscaling.Mode = MapOptiScalerUpscalerToMode(profile.Upscaling.OptiScaler.Upscaler)
                End If

                If frameGen IsNot Nothing Then
                    profile.Upscaling.OptiScaler.FrameGen = GetIniValue(frameGen, "Enable", "Off")
                    profile.Upscaling.FrameGen = If(profile.Upscaling.OptiScaler.FrameGen.Equals("FSR3", StringComparison.OrdinalIgnoreCase), FrameGenMode.FSR3, FrameGenMode.Off)
                End If

                If quality IsNot Nothing Then
                    profile.Upscaling.OptiScaler.Quality = GetIniValue(quality, "Quality", "Quality")
                    profile.Upscaling.Quality = MapOptiScalerQualityToUpscaleQuality(profile.Upscaling.OptiScaler.Quality)
                    profile.Upscaling.OptiScaler.EnableHDR = GetIniValue(quality, "HDR", "false").Equals("true", StringComparison.OrdinalIgnoreCase)
                    profile.Upscaling.EnableHDR = profile.Upscaling.OptiScaler.EnableHDR
                    profile.Upscaling.OptiScaler.Sharpness = Single.Parse(GetIniValue(quality, "Sharpness", "0"), Globalization.CultureInfo.InvariantCulture)
                    profile.Upscaling.Sharpness = profile.Upscaling.OptiScaler.Sharpness
                    profile.Upscaling.OptiScaler.EnableCAS = GetIniValue(quality, "CAS", "true").Equals("true", StringComparison.OrdinalIgnoreCase)
                    profile.Upscaling.OptiScaler.ResolutionScale = Single.Parse(GetIniValue(quality, "ResolutionScale", "1.0"), Globalization.CultureInfo.InvariantCulture)
                    profile.Upscaling.CustomResolutionScale = profile.Upscaling.OptiScaler.ResolutionScale
                    profile.Upscaling.OptiScaler.EnableLowLatency = GetIniValue(quality, "LowLatency", "true").Equals("true", StringComparison.OrdinalIgnoreCase)
                End If

                ' Store all INI overrides for round-trip
                For Each section In iniSections
                    For Each kvp In section.Value
                        profile.Upscaling.OptiScaler.IniOverrides($"{section.Key}.{kvp.Key}") = kvp.Value
                    Next
                Next

                _profiles(profile.Id) = profile
                SaveProfile(profile)
                Log($"[OptiScaler Import] Created profile: {profile.Name} from {iniFile}")
                Return profile
            Catch ex As Exception
                Log($"[OptiScaler Import] Error: {ex.Message}", LogLevel.Error)
                Return Nothing
            End Try
        End Function

        ''' <summary>Auto-detects game executables in common installation folders.</summary>
        ''' <returns>List of detected game executables with paths.</returns>
        Public Function AutoDetectGamesAsync() As Task(Of List(Of DetectedGame))
            Return Task.Run(Function()
                                Dim detected As New List(Of DetectedGame)
                                Dim searchPaths As New List(Of String) From {
                                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
                                    "C:\Games",
                                    "D:\Games",
                                    "E:\Games"
                                }
                                Dim steamPaths = GetSteamLibraryFolders()
                                searchPaths.AddRange(steamPaths)

                                For Each searchPath In searchPaths
                                    If Not Directory.Exists(searchPath) Then Continue For
                                    Try
                                        Dim exeFiles = Directory.GetFiles(searchPath, "*.exe", SearchOption.AllDirectories)
                                        For Each exe In exeFiles
                                            Try
                                                Dim fi = New FileInfo(exe)
                                                If fi.Length < 1024 * 1024 Then Continue For ' Skip tiny files (<1MB)
                                                Dim name = Path.GetFileNameWithoutExtension(exe)
                                                ' Skip common non-game executables
                                                Dim skipNames = {"unins", "uninst", "setup", "install", "update", "launcher", "crash", "repair", "config", "settings", "benchmark", "redist", "vcredist", "dxsetup", "dotnet", "msxml", "directx", "physx", "vc_redist"}
                                                If skipNames.Any(Function(s) name.ToLower().Contains(s)) Then Continue For
                                                detected.Add(New DetectedGame With {
                                                    .Name = name,
                                                    .ExecutablePath = exe,
                                                    .Folder = fi.DirectoryName,
                                                    .SizeMB = fi.Length \ (1024 * 1024)
                                                })
                                            Catch
                                            End Try
                                        Next
                                    Catch
                                    End Try
                                Next

                                ' Deduplicate by name, keep largest
                                Dim deduped = detected.GroupBy(Function(g) g.Name.ToLower()).
                                    Select(Function(g) g.OrderByDescending(Function(x) x.SizeMB).First()).ToList()

                                Return deduped.OrderBy(Function(g) g.Name).ToList()
                            End Function)
        End Function

        ''' <summary>Gets Steam library folders from libraryfolders.vdf.</summary>
        Private Function GetSteamLibraryFolders() As List(Of String)
            Dim folders As New List(Of String)
            Try
                Dim steamPath = GetSteamInstallPath()
                If String.IsNullOrEmpty(steamPath) Then Return folders
                Dim vdfPath = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf")
                If Not File.Exists(vdfPath) Then Return folders
                Dim content = File.ReadAllText(vdfPath)
                ' Simple VDF parsing for "path" entries
                Dim matches = Regex.Matches(content, """path""\s+""([^""]+)""")
                For Each m As Match In matches
                    Dim path = m.Groups(1).Value.Replace("\\", "\")
                    Dim steamapps = IO.Path.Combine(path, "steamapps", "common")
                    If Directory.Exists(steamapps) Then folders.Add(steamapps)
                Next
            Catch
            End Try
            Return folders
        End Function

        Private Function GetSteamInstallPath() As String
            Try
                Using key = Registry.CurrentUser.OpenSubKey("Software\Valve\Steam")
                    Return key?.GetValue("SteamPath")?.ToString()
                End Using
            Catch
                Return ""
            End Try
        End Function

        ''' <summary>Maps Magpie scale model to UpscaleMode.</summary>
        Private Function MapMagpieModeToUpscaleMode(scaleModel As String) As UpscaleMode
            If String.IsNullOrWhiteSpace(scaleModel) Then Return UpscaleMode.Off
            Dim lower = scaleModel.ToLower()
            If lower.Contains("fsr2") OrElse lower.Contains("fsr 2") Then Return UpscaleMode.FSR2
            If lower.Contains("fsr3") OrElse lower.Contains("fsr 3") Then Return UpscaleMode.FSR3
            If lower.Contains("xess") OrElse lower.Contains("xe ss") Then Return UpscaleMode.XeSS
            If lower.Contains("dlss") Then Return UpscaleMode.XeSS ' Closest match
            If lower.Contains("bicubic") Then Return UpscaleMode.IntegerScaling
            If lower.Contains("anime4k") Then Return UpscaleMode.IntegerScaling
            Return UpscaleMode.FSR2
        End Function

        ''' <summary>Maps Magpie quality to UpscaleQuality.</summary>
        Private Function MapMagpieQualityToUpscaleQuality(quality As String) As UpscaleQuality
            If String.IsNullOrWhiteSpace(quality) Then Return UpscaleQuality.Balanced
            Dim lower = quality.ToLower()
            If lower.Contains("ultra") AndAlso lower.Contains("quality") Then Return UpscaleQuality.UltraQuality
            If lower.Contains("quality") Then Return UpscaleQuality.Quality
            If lower.Contains("balanced") Then Return UpscaleQuality.Balanced
            If lower.Contains("performance") AndAlso Not lower.Contains("ultra") Then Return UpscaleQuality.Performance
            If lower.Contains("ultra") AndAlso lower.Contains("performance") Then Return UpscaleQuality.UltraPerformance
            Return UpscaleQuality.Balanced
        End Function

        ''' <summary>Maps OptiScaler upscaler to UpscaleMode.</summary>
        Private Function MapOptiScalerUpscalerToMode(upscaler As String) As UpscaleMode
            If String.IsNullOrWhiteSpace(upscaler) Then Return UpscaleMode.FSR2
            Dim lower = upscaler.ToLower()
            If lower.Contains("fsr2") Then Return UpscaleMode.FSR2
            If lower.Contains("fsr3") Then Return UpscaleMode.FSR3
            If lower.Contains("xess") Then Return UpscaleMode.XeSS
            If lower.Contains("dlss") Then Return UpscaleMode.XeSS ' Closest
            Return UpscaleMode.FSR2
        End Function

        ''' <summary>Maps OptiScaler quality to UpscaleQuality.</summary>
        Private Function MapOptiScalerQualityToUpscaleQuality(quality As String) As UpscaleQuality
            If String.IsNullOrWhiteSpace(quality) Then Return UpscaleQuality.Balanced
            Dim lower = quality.ToLower()
            If lower.Contains("ultra") AndAlso lower.Contains("quality") Then Return UpscaleQuality.UltraQuality
            If lower.Contains("quality") Then Return UpscaleQuality.Quality
            If lower.Contains("balanced") Then Return UpscaleQuality.Balanced
            If lower.Contains("performance") AndAlso Not lower.Contains("ultra") Then Return UpscaleQuality.Performance
            If lower.Contains("ultra") AndAlso lower.Contains("performance") Then Return UpscaleQuality.UltraPerformance
            Return UpscaleQuality.Balanced
        End Function

        ''' <summary>Parses INI file content into sections.</summary>
        Private Function ParseIniFile(content As String) As Dictionary(Of String, Dictionary(Of String, String))
            Dim result As New Dictionary(Of String, Dictionary(Of String, String))(StringComparer.OrdinalIgnoreCase)
            Dim currentSection As String = ""
            Dim sectionDict As Dictionary(Of String, String) = Nothing
            For Each line In content.Split({vbCrLf, vbLf}, StringSplitOptions.None)
                Dim trimmed = line.Trim()
                If String.IsNullOrEmpty(trimmed) OrElse trimmed.StartsWith(";") OrElse trimmed.StartsWith("#") Then Continue For
                Dim sectionMatch = Regex.Match(trimmed, "^\[(.+)\]$")
                If sectionMatch.Success Then
                    currentSection = sectionMatch.Groups(1).Value
                    sectionDict = New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
                    result(currentSection) = sectionDict
                ElseIf sectionDict IsNot Nothing Then
                    Dim eqIdx = trimmed.IndexOf("="c)
                    If eqIdx > 0 Then
                        Dim key = trimmed.Substring(0, eqIdx).Trim()
                        Dim value = trimmed.Substring(eqIdx + 1).Trim()
                        sectionDict(key) = value
                    End If
                End If
            Next
            Return result
        End Function

        Private Function GetIniValue(section As Dictionary(Of String, String), key As String, defaultValue As String) As String
            Dim val As String = Nothing
            If section.TryGetValue(key, val) Then Return val
            Return defaultValue
        End Function

        ''' <summary>Detected game from auto-scan.</summary>
        Public Class DetectedGame
            Public Property Name As String
            Public Property ExecutablePath As String
            Public Property Folder As String
            Public Property SizeMB As Long
        End Class

        ''' <summary>Magpie config.json structure for deserialization.</summary>
        Private Class MagpieConfigJson
            Public Property targetProcess As String
            Public Property gameExecutable As String
            Public Property scaleModel As String
            Public Property quality As String
            Public Property enableFrameGen As Boolean
            Public Property frameGenQuality As String
            Public Property enableHDR As Boolean
            Public Property sharpness As Single
            Public Property autoDetectWindow As Boolean
            Public Property windowClassName As String
            Public Property windowTitle As String
            Public Property scaleFactor As Single
            Public Property additionalArgs As String
        End Class

        ''' <summary>Magpie ScaleModels.json entry.</summary>
        Private Class MagpieScaleModel
            Public Property name As String
            Public Property description As String
            Public Property effects As List(Of String)
            Public Property scale As Single
        End Class

        Private Sub LoadProfiles()
            For Each filePath In Directory.GetFiles(_profilesDir, "*.json")
                Try
                    Dim json = File.ReadAllText(filePath, Encoding.UTF8)
                    Dim profile = Deserialize(Of GameProfile)(json)
                    _profiles(profile.Id) = profile
                Catch ex As Exception
                    Log($"Load profile error ({Path.GetFileName(filePath)}): {ex.Message}", LogLevel.Warning)
                End Try
            Next
        End Sub

        Private Sub SaveProfile(profile As GameProfile)
            Dim filePath = Path.Combine(_profilesDir, $"{profile.Id}.json")
            Dim json = Serialize(profile)
            File.WriteAllText(filePath, json, Encoding.UTF8)
        End Sub

        Private Sub Log(message As String, Optional level As LogLevel = LogLevel.Info)
            RaiseEvent LogMessage(Me, New LogEventArgs(message, level))
        End Sub

        Private Function Serialize(Of T)(obj As T) As String
            ' Newtonsoft (already used across Core) roundtrips DateTime as-is; DataContractJsonSerializer
            ' converted DateTime.MinValue to UTC and threw on positive UTC offsets (e.g. Germany).
            Return Newtonsoft.Json.JsonConvert.SerializeObject(obj, Newtonsoft.Json.Formatting.Indented)
        End Function

        Private Function Deserialize(Of T)(json As String) As T
            Return Newtonsoft.Json.JsonConvert.DeserializeObject(Of T)(json)
        End Function
    End Class

    ''' <summary>Change Log / System Restore Manager</summary>
    Public Class ChangeLogManager
        Public Event LogMessage As EventHandler(Of LogEventArgs)

        Private ReadOnly _logFile As String
        Private ReadOnly _changes As New List(Of ChangeLogEntry)
        Private ReadOnly _lock As New Object()
        Private _zeroHook As ZeroHookService
        Private _serviceMgr As ServiceManager
        Private _registryMgr As RegistryTweakManager
        Private _powerPlanMgr As PowerPlanManager
        Private _timerMgr As TimerResolutionManager
        Private _rgbMgr As RGBManager

        Public Sub New(Optional zeroHook As ZeroHookService = Nothing,
                       Optional serviceMgr As ServiceManager = Nothing,
                       Optional registryMgr As RegistryTweakManager = Nothing,
                       Optional powerPlanMgr As PowerPlanManager = Nothing,
                       Optional timerMgr As TimerResolutionManager = Nothing,
                       Optional rgbMgr As RGBManager = Nothing)
            Dim dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jim-m-my")
            Directory.CreateDirectory(dataDir)
            _logFile = Path.Combine(dataDir, "changelog.json")
            _zeroHook = zeroHook
            _serviceMgr = serviceMgr
            _registryMgr = registryMgr
            _powerPlanMgr = powerPlanMgr
            _timerMgr = timerMgr
            _rgbMgr = rgbMgr
            LoadLog()
        End Sub

        Public ReadOnly Property Changes As IReadOnlyList(Of ChangeLogEntry)
            Get
                SyncLock _lock
                    Return _changes.OrderByDescending(Function(c) c.Timestamp).ToList()
                End SyncLock
            End Get
        End Property

        Public Sub LogChange(entry As ChangeLogEntry)
            SyncLock _lock
                entry.Id = Guid.NewGuid().ToString()
                entry.Timestamp = DateTime.Now
                _changes.Add(entry)
                SaveLog()
            End SyncLock
        End Sub

        ''' <summary>Convenience overload used by modules that report a single action.</summary>
        Public Sub LogChange(moduleName As String, action As ChangeAction, target As String,
                             previousState As String, newState As String, success As Boolean,
                             Optional detail As String = "", Optional canUndo As Boolean = True)
            LogChange(New ChangeLogEntry With {
                .ModuleName = moduleName,
                .Action = action,
                .Target = target,
                .PreviousState = previousState,
                .NewState = newState,
                .Success = success,
                .Detail = detail,
                .CanUndo = canUndo AndAlso success,
                .UndoStatus = ""
            })
        End Sub

        Public Function UndoLast(Optional moduleFilter As String = Nothing) As Boolean
            SyncLock _lock
                Dim toUndo = If(String.IsNullOrEmpty(moduleFilter),
                    _changes.LastOrDefault(Function(c) c.CanUndo),
                    _changes.LastOrDefault(Function(c) c.CanUndo AndAlso c.ModuleName = moduleFilter))

                If toUndo Is Nothing Then Return False

                Dim success = PerformUndo(toUndo)
                If success Then
                    toUndo.CanUndo = False
                    toUndo.UndoStatus = "Undone"
                    SaveLog()
                    Log($"Undid: {toUndo.ModuleName} - {toUndo.Action} on {toUndo.Target}")
                Else
                    toUndo.UndoStatus = "Failed"
                    SaveLog()
                End If
                Return success
            End SyncLock
        End Function

        Public Function UndoById(changeId As String) As Boolean
            SyncLock _lock
                Dim toUndo = _changes.FirstOrDefault(Function(c) c.Id = changeId AndAlso c.CanUndo)
                If toUndo Is Nothing Then Return False

                Dim success = PerformUndo(toUndo)
                If success Then
                    toUndo.CanUndo = False
                    toUndo.UndoStatus = "Undone"
                    SaveLog()
                    Log($"Undid by ID: {toUndo.ModuleName} - {toUndo.Action} on {toUndo.Target}")
                Else
                    toUndo.UndoStatus = "Failed"
                    SaveLog()
                End If
                Return success
            End SyncLock
        End Function

        Public Sub ClearLog()
            SyncLock _lock
                _changes.Clear()
                SaveLog()
            End SyncLock
        End Sub

        Private Shared Function SplitTargets(target As String) As IEnumerable(Of String)
            If String.IsNullOrWhiteSpace(target) Then Return Enumerable.Empty(Of String)()
            Return target.Split({","c}, StringSplitOptions.RemoveEmptyEntries).
                Select(Function(s) s.Trim()).
                Where(Function(s) s.Length > 0)
        End Function

        Private Function PerformUndo(entry As ChangeLogEntry) As Boolean
            Try
                Select Case entry.Action
                    Case ChangeAction.Blocked
                        If _zeroHook IsNot Nothing AndAlso _zeroHook.IsAvailable Then
                            Dim result = _zeroHook.RemoveBlockAsync().Result
                            Return result.Success
                        End If
                        Return False
                    Case ChangeAction.Unblocked
                        If _zeroHook IsNot Nothing AndAlso _zeroHook.IsAvailable Then
                            Dim result = _zeroHook.ApplyBlockAsync().Result
                            Return result.Success
                        End If
                        Return False
                    Case ChangeAction.ServiceStopped
                        If _serviceMgr Is Nothing Then Return False
                        ' Restore only the service(s) named by this entry, using the
                        ' persisted startup type and running state.
                        Dim ok = True
                        For Each name In SplitTargets(entry.Target)
                            ok = _serviceMgr.RestoreServiceAsync(name).Result AndAlso ok
                        Next
                        Return ok
                    Case ChangeAction.ServiceStarted
                        ' No reliable original state was recorded for a plain start.
                        Return False
                    Case ChangeAction.ServiceStartupChanged
                        If _serviceMgr Is Nothing Then Return False
                        Dim originalMode = ServiceStartMode.Automatic
                        If Not String.IsNullOrEmpty(entry.PreviousState) Then
                            [Enum].TryParse(entry.PreviousState, originalMode)
                        End If
                        Dim ok = True
                        For Each name In SplitTargets(entry.Target)
                            ok = _serviceMgr.SetServiceStartupAsync(name, originalMode).Result AndAlso ok
                        Next
                        Return ok
                    Case ChangeAction.RegistryChanged
                        If _registryMgr Is Nothing Then Return False
                        Dim ok = True
                        For Each name In SplitTargets(entry.Target)
                            ' Check if this is a profile override (Detail contains "Profile: ")
                            If entry.Detail.Contains("Profile: ") Then
                                ' Profile registry override - use RevertCustomTweakAsync
                                Dim pathName = name
                                Dim lastSlash = pathName.LastIndexOf("\"c)
                                If lastSlash > 0 Then
                                    Dim path = pathName.Substring(0, lastSlash)
                                    Dim nameOnly = pathName.Substring(lastSlash + 1)
                                    ok = _registryMgr.RevertCustomTweakAsync(path, nameOnly).Result AndAlso ok
                                Else
                                    ok = False
                                End If
                            Else
                                ' Regular tweak - use RevertTweakAsync
                                ok = _registryMgr.RevertTweakAsync(name).Result AndAlso ok
                            End If
                        Next
                        Return ok
                    Case ChangeAction.PowerPlanChanged
                        If _powerPlanMgr IsNot Nothing AndAlso Not String.IsNullOrEmpty(entry.PreviousState) Then
                            Return _powerPlanMgr.SetPlanAsync(entry.PreviousState).Result
                        End If
                        Return False
                    Case ChangeAction.TimerResolutionChanged
                        If _timerMgr IsNot Nothing Then
                            Dim result = _timerMgr.SetResolutionAsync(False).Result
                            Return result
                        End If
                        Return False
                    Case ChangeAction.RGBStopped
                        If _rgbMgr IsNot Nothing Then
                            Dim result = _rgbMgr.RestoreRGBAsync().Result
                            Return result.Success
                        End If
                        Return False
                    Case Else
                        Return False
                End Select
            Catch ex As Exception
                Log($"Undo failed: {ex.Message}", LogLevel.Error)
                Return False
            End Try
        End Function

        Private Sub LoadLog()
            If File.Exists(_logFile) Then
                Try
                    Dim json = File.ReadAllText(_logFile, Encoding.UTF8)
                    Dim list = Deserialize(Of List(Of ChangeLogEntry))(json)
                    _changes.AddRange(list)
                Catch
                End Try
            End If
        End Sub

        Private Sub SaveLog()
            Dim json = Serialize(_changes)
            File.WriteAllText(_logFile, json, Encoding.UTF8)
        End Sub

        Private Sub Log(message As String, Optional level As LogLevel = LogLevel.Info)
            RaiseEvent LogMessage(Me, New LogEventArgs(message, level))
        End Sub

        Private Function Serialize(Of T)(obj As T) As String
            Dim serializer As New DataContractJsonSerializer(GetType(T))
            Using ms As New MemoryStream()
                serializer.WriteObject(ms, obj)
                Return Encoding.UTF8.GetString(ms.ToArray())
            End Using
        End Function

        Private Function Deserialize(Of T)(json As String) As T
            Dim serializer As New DataContractJsonSerializer(GetType(T))
            Using ms As New MemoryStream(Encoding.UTF8.GetBytes(json))
                Return CType(serializer.ReadObject(ms), T)
            End Using
        End Function
    End Class

    ''' <summary>Performance Monitor</summary>
    Public Class PerformanceMonitor
        Public Event MetricsUpdated As EventHandler(Of PerformanceSnapshot)
        Public Event LogMessage As EventHandler(Of LogEventArgs)

        Private _timer As Timer
        Private _running As Boolean = False
        Private _cpuCounter As PerformanceCounter
        Private _ramCounter As PerformanceCounter
        Private _diskReadCounter As PerformanceCounter
        Private _diskWriteCounter As PerformanceCounter
        Private _gpuCounters As New Dictionary(Of String, PerformanceCounter)
        Private _gpuCategoryAvailable As Boolean = False
        Private _sampling As Integer = 0
        Private _tick As Integer = 0
        Private _lastNetSentBytes As Long = -1
        Private _lastNetRecvBytes As Long = -1
        Private _lastNetSample As DateTime = DateTime.MinValue

        Public Sub New()
            Try
                _cpuCounter = New PerformanceCounter("Processor", "% Processor Time", "_Total")
                _ramCounter = New PerformanceCounter("Memory", "Available MBytes")
                _cpuCounter.NextValue() ' Initialize
                _ramCounter.NextValue()
            Catch
            End Try
            Try
                _diskReadCounter = New PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total")
                _diskWriteCounter = New PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total")
                _diskReadCounter.NextValue()
                _diskWriteCounter.NextValue()
            Catch
            End Try
            RefreshGpuCounters()
        End Sub

        Public Sub Start(intervalMs As Integer)
            If _running Then Return
            _running = True
            _timer = New Threading.Timer(AddressOf Callback, Nothing, 0, intervalMs)
            Log("Performance monitor started")
        End Sub

        Public Sub [Stop]()
            _running = False
            _timer?.Dispose()
            _timer = Nothing
            Threading.Interlocked.Exchange(_sampling, 0)
            Log("Performance monitor stopped")
        End Sub

        Private Sub Callback(state As Object)
            If Not _running Then Return
            ' A slow counter read must not start a second overlapping sample.
            If Threading.Interlocked.Exchange(_sampling, 1) = 1 Then Return
            Try
                _tick += 1

                ' Refresh dynamic counter instances every 10 ticks (GPU engines and NICs come and go).
                If _tick Mod 10 = 1 Then RefreshGpuCounters()

                ' Use global ProcessProvider (5-tick cache) for process count and game detection
                Dim provider = ProcessProvider.Instance
                Dim activeCount = provider.GetProcessCount()
                Dim gameProc = provider.FindGameProcess()

                Dim totalMb = GetTotalMemoryMB()
                Dim availMb As Long = -1
                If _ramCounter IsNot Nothing Then
                    Try
                        availMb = CLng(_ramCounter.NextValue())
                    Catch
                    End Try
                End If

                Dim cpuUsage As Single = 0
                If _cpuCounter IsNot Nothing Then
                    Try
                        cpuUsage = _cpuCounter.NextValue()
                    Catch
                    End Try
                End If

                Dim diskRead As Single = 0, diskWrite As Single = 0
                If _diskReadCounter IsNot Nothing Then
                    Try
                        diskRead = CSng(_diskReadCounter.NextValue() / 1048576.0)
                        diskWrite = CSng(_diskWriteCounter.NextValue() / 1048576.0)
                    Catch
                    End Try
                End If

                Dim netSent As Single = 0, netRecv As Single = 0
                ReadNetworkRates(netSent, netRecv)

                Dim ramMb As Long = 0
                Dim ramPercent As Single = -1
                If availMb >= 0 AndAlso totalMb > 0 Then
                    ramMb = Math.Max(0, totalMb - availMb)
                    ramPercent = CSng(ramMb / totalMb * 100.0)
                End If

                Dim snapshot As New PerformanceSnapshot With {
                    .Timestamp = DateTime.Now,
                    .CPUUsage = Math.Max(0, Math.Min(100, cpuUsage)),
                    .RAMUsageMB = ramMb,
                    .RAMUsagePercent = ramPercent,
                    .GPUUsage = ReadGpuUsage(),
                    .GPUAvailable = _gpuCategoryAvailable,
                    .DiskReadMBps = Math.Max(0, diskRead),
                    .DiskWriteMBps = Math.Max(0, diskWrite),
                    .NetworkSentMBps = netSent,
                    .NetworkReceivedMBps = netRecv,
                    .ActiveProcessCount = activeCount,
                    .TimerResolutionMs = GetTimerResolution(),
                    .PowerPlanGuid = GetActivePowerPlan(),
                    .GameProcessName = gameProc
                }
                RaiseEvent MetricsUpdated(Me, snapshot)
            Catch ex As Exception
                Log($"Performance monitor error: {ex.Message}", LogLevel.Warning)
            Finally
                Threading.Interlocked.Exchange(_sampling, 0)
            End Try
        End Sub

        ''' <summary>Rebuilds the GPU Engine 3D counters. Returns False when the category/instances are missing.</summary>
        Private Sub RefreshGpuCounters()
            Try
                If Not PerformanceCounterCategory.Exists("GPU Engine") Then
                    _gpuCategoryAvailable = False
                    Return
                End If
                Dim names = New PerformanceCounterCategory("GPU Engine").GetInstanceNames().
                    Where(Function(n) n.IndexOf("engtype_3D", StringComparison.OrdinalIgnoreCase) >= 0).ToArray()
                _gpuCategoryAvailable = names.Length > 0
                Dim refreshed As New Dictionary(Of String, PerformanceCounter)
                For Each name In names
                    Dim counter As PerformanceCounter = Nothing
                    If _gpuCounters.TryGetValue(name, counter) Then
                        refreshed(name) = counter
                    Else
                        Try
                            counter = New PerformanceCounter("GPU Engine", "Utilization Percentage", name, True)
                            counter.NextValue() ' initialize rate base
                            refreshed(name) = counter
                        Catch
                        End Try
                    End If
                Next
                For Each oldCounter In _gpuCounters
                    If Not refreshed.ContainsKey(oldCounter.Key) Then oldCounter.Value.Dispose()
                Next
                _gpuCounters = refreshed
            Catch
                _gpuCategoryAvailable = False
            End Try
        End Sub

        Private Function ReadGpuUsage() As Single
            If Not _gpuCategoryAvailable Then Return 0
            Dim total As Single = 0
            For Each counter In _gpuCounters.Values
                Try
                    total += counter.NextValue()
                Catch
                    ' Counter vanished; a full refresh happens every 10 ticks.
                End Try
            Next
            ' Engines can overlap; clamp to the 0-100% range the UI expects.
            Return Math.Max(0, Math.Min(100, total))
        End Function

        ''' <summary>Network rates from NIC byte counters (no localized performance-counter names needed).</summary>
        Private Sub ReadNetworkRates(ByRef sentMBps As Single, ByRef recvMBps As Single)
            Try
                Dim totalSent As Long = 0, totalRecv As Long = 0
                For Each nic In System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                    If nic.OperationalStatus <> System.Net.NetworkInformation.OperationalStatus.Up Then Continue For
                    If nic.NetworkInterfaceType = System.Net.NetworkInformation.NetworkInterfaceType.Loopback OrElse
                       nic.NetworkInterfaceType = System.Net.NetworkInformation.NetworkInterfaceType.Tunnel Then Continue For
                    Try
                        Dim stats = nic.GetIPv4Statistics()
                        totalSent += stats.BytesSent
                        totalRecv += stats.BytesReceived
                    Catch
                    End Try
                Next
                Dim now = DateTime.UtcNow
                If _lastNetSample <> DateTime.MinValue Then
                    Dim seconds = (now - _lastNetSample).TotalSeconds
                    If seconds > 0 Then
                        sentMBps = CSng(Math.Max(0, totalSent - _lastNetSentBytes) / seconds / 1048576.0)
                        recvMBps = CSng(Math.Max(0, totalRecv - _lastNetRecvBytes) / seconds / 1048576.0)
                    End If
                End If
                _lastNetSentBytes = totalSent
                _lastNetRecvBytes = totalRecv
                _lastNetSample = now
            Catch
            End Try
        End Sub

        <System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)>
        Private Structure MEMORYSTATUSEX
            Public dwLength As UInteger
            Public dwMemoryLoad As UInteger
            Public ullTotalPhys As ULong
            Public ullAvailPhys As ULong
            Public ullTotalPageFile As ULong
            Public ullAvailPageFile As ULong
            Public ullTotalVirtual As ULong
            Public ullAvailVirtual As ULong
            Public ullAvailExtendedVirtual As ULong
        End Structure

        <System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError:=True)>
        Private Shared Function GlobalMemoryStatusEx(ByRef lpBuffer As MEMORYSTATUSEX) As Boolean
        End Function

        Private Function GetTotalMemoryMB() As Long
            Try
                Dim mem As New MEMORYSTATUSEX With {.dwLength = CUInt(System.Runtime.InteropServices.Marshal.SizeOf(GetType(MEMORYSTATUSEX)))}
                If GlobalMemoryStatusEx(mem) Then
                    Return CLng(mem.ullTotalPhys \ (1024UL * 1024UL))
                End If
            Catch
            End Try
            Return GC.GetGCMemoryInfo().TotalAvailableMemoryBytes \ (1024 * 1024)
        End Function

        Private Function GetTimerResolution() As Single
            Try
                Dim current As UInteger = 0
                NtSetTimerResolution(0, False, current)
                Return CSng(current / 10000.0)
            Catch
                Return 15.6
            End Try
        End Function

        Private Function GetActivePowerPlan() As String
            Try
                Dim psi As New ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "powercfg.exe"), "/getactivescheme") With {.CreateNoWindow = True, .UseShellExecute = False, .RedirectStandardOutput = True}
                Dim proc = Process.Start(psi)
                Dim output = proc.StandardOutput.ReadToEnd()
                proc.WaitForExit()
                Dim match = Regex.Match(output, "([0-9a-f-]{36})")
                If match.Success Then Return match.Groups(1).Value.ToLower()
            Catch
            End Try
            Return ""
        End Function

        Private Function DetectGameProcess() As String
            For Each proc In Process.GetProcesses()
                Try
                    If proc.MainWindowHandle <> IntPtr.Zero AndAlso proc.Id <> Process.GetCurrentProcess().Id Then
                        Dim name = proc.ProcessName.ToLower()
                        If name.Contains("game") OrElse name.Contains("play") OrElse
                           {"valorant", "cs2", "csgo", "fortnite", "pubg", "warzone", "apex", "overwatch", "destiny2", "eldenring", "cyberpunk2077", "witcher3", "rdr2", "gta5", "minecraft", "roblox", "leagueoflegends", "dota2", "wow", "ffxiv", "escapefromtarkov", "rust", "ark", "dayz", "arma3", "squad", "hellletloose", "battlefield", "callofduty", "modernwarfare", "coldwar", "vanguard"}.Any(Function(g) name.Contains(g)) Then
                            Return proc.ProcessName
                        End If
                    End If
                Catch
                End Try
            Next
            Return ""
        End Function

        <System.Runtime.InteropServices.DllImport("ntdll.dll")>
        Private Shared Function NtSetTimerResolution(DesiredResolution As UInteger, SetResolution As Boolean, ByRef CurrentResolution As UInteger) As Integer
        End Function

        Private Sub Log(message As String, Optional level As LogLevel = LogLevel.Info)
            RaiseEvent LogMessage(Me, New LogEventArgs(message, level))
        End Sub
    End Class

    ''' <summary>Event Args</summary>
    Public Class LogEventArgs : Inherits EventArgs
        Public Property Message As String
        Public Property Level As LogLevel
        Public Property Timestamp As DateTime = DateTime.Now
        Public Sub New(msg As String, level As LogLevel)
            Message = msg : Level = level
        End Sub
    End Class

    Public Class ProgressEventArgs : Inherits EventArgs
        Public Property Percent As Integer
        Public Property Status As String
        Public Sub New(pct As Integer, status As String)
            Percent = pct : Status = status
        End Sub
    End Class

    Public Class OperationCompletedEventArgs : Inherits EventArgs
        Public Property Success As Boolean
        Public Property Message As String
        Public Property Data As Object
        Public Sub New(success As Boolean, msg As String, Optional data As Object = Nothing)
            Success = success : Message = msg : Data = data
        End Sub
    End Class

End Namespace
