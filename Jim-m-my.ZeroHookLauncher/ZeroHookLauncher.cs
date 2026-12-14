using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Jim_m_my.ZeroHookLauncher
{
    internal static class Program
    {
        private static readonly string Version = "1.0.0";
        private static readonly string ZeroHookScriptName = "ZeroHook.ps1";

        [STAThread]
        private static int Main(string[] args)
        {
            Console.WriteLine($"[LAUNCHER] Starting ZeroHookLauncher v{Version}");
            Console.WriteLine($"[LAUNCHER] Args: {string.Join(" ", args)}");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var options = ParseArguments(args);

            if (options.ShowHelp)
            {
                PrintHelp();
                return 0;
            }

            if (options.ShowVersion)
            {
                Console.WriteLine($"Jim-m-my ZeroHook Launcher v{Version}");
                return 0;
            }

            return RunZeroHook(options);
        }

        private static ZeroHookOptions ParseArguments(string[] args)
        {
            var options = new ZeroHookOptions();

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i].ToLowerInvariant())
                {
                    case "--autoblock":
                    case "-ab":
                        options.AutoBlock = true;
                        break;
                    case "--forcerescan":
                    case "-fr":
                        options.ForceRescan = true;
                        break;
                    case "--debuglog":
                    case "-dl":
                        options.DebugLog = true;
                        break;
                    case "--reapplylaunchers":
                    case "-rl":
                        options.ForceRescan = true;
                        break;
                    case "--showallapps":
                    case "-sa":
                        options.ShowAllApps = true;
                        break;
                    case "--pids":
                        if (i + 1 < args.Length)
                        {
                            options.Pids = args[++i];
                        }
                        break;
                    case "--addexclusion":
                        options.AddExclusion = true;
                        break;
                    case "--removeexclusion":
                        options.RemoveExclusion = true;
                        break;
                    case "--path":
                        if (i + 1 < args.Length)
                        {
                            options.ExclusionPath = args[++i];
                        }
                        break;
                    case "--afterupdate":
                    case "-au":
                        options.AfterUpdate = true;
                        break;
                    case "--datadir":
                    case "-dd":
                        if (i + 1 < args.Length)
                        {
                            options.DataDir = args[++i];
                        }
                        break;
                    case "--help":
                    case "-h":
                    case "/?":
                        options.ShowHelp = true;
                        break;
                    case "--version":
                    case "-v":
                        options.ShowVersion = true;
                        break;
                    default:
                        if (args[i].StartsWith("--") || args[i].StartsWith("-"))
                        {
                            Console.Error.WriteLine($"Unknown argument: {args[i]}");
                            options.ShowHelp = true;
                        }
                        break;
                }
            }

            return options;
        }

        private static void PrintHelp()
        {
            Console.WriteLine($@"Jim-m-my ZeroHook Launcher v{Version}
Usage: Jim-m-my.ZeroHookLauncher [options]

ZeroHook Core Options:
  --autoblock, -ab          Block known overlay DLLs
  --forcerescan, -fr        Deep scan of program/user folders before blocking
  --reapplylaunchers, -rl   Alias for --forcerescan
  --debuglog, -dl           Enable debug logging
  --showallapps, -sa        Scan running processes for overlay hooks
  --pids <id,id>            Restrict hook scan to specific process IDs
  --addexclusion --path <p> Add an exclusion path
  --removeexclusion --path <p> Remove an exclusion path
  --afterupdate, -au        Restore all saved original ACLs
  --datadir, -dd <path>     Custom data directory
  --help, -h, /?            Show this help
  --version, -v             Show version

Examples:
  Jim-m-my.ZeroHookLauncher --autoblock --forcerescan
  Jim-m-my.ZeroHookLauncher --showallapps --pids 1234,5678
  Jim-m-my.ZeroHookLauncher --addexclusion --path ""C:\Games\MyGame""
");
        }

        private static int RunZeroHook(ZeroHookOptions options)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(options.DataDir) && !IsAllowedDataDir(options.DataDir))
                {
                    MessageBox.Show("The data directory must be under LocalAppData, AppData or ProgramData.",
                        "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }

                string? scriptContent = GetEmbeddedScript();
                if (string.IsNullOrEmpty(scriptContent))
                {
                    MessageBox.Show("ZeroHook.ps1 not found as embedded resource!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }

                // Write script to temp file
                string tempScriptPath = Path.Combine(Path.GetTempPath(), $"ZeroHook_{Guid.NewGuid():N}.ps1");
                File.WriteAllText(tempScriptPath, scriptContent, Encoding.UTF8);

                // Build arguments
                var args = new List<string> {
                    "-NoProfile",
                    "-ExecutionPolicy", "Bypass",
                    "-File", $"\"{tempScriptPath}\""
                };

                if (options.AutoBlock) args.Add("-AutoBlock");
                if (options.ForceRescan) args.Add("-ForceRescan");
                if (options.DebugLog) args.Add("-DebugLog");
                if (options.ShowAllApps) args.Add("-ShowAllApps");
                if (!string.IsNullOrEmpty(options.Pids)) args.Add($"-Pids \"{options.Pids}\"");
                if (options.AddExclusion) args.Add("-AddExclusion");
                if (options.RemoveExclusion) args.Add("-RemoveExclusion");
                if (!string.IsNullOrEmpty(options.ExclusionPath)) args.Add($"-ExclusionPath \"{options.ExclusionPath}\"");
                if (options.AfterUpdate) args.Add("-AfterUpdate");
                if (!string.IsNullOrEmpty(options.DataDir)) args.Add($"-DataDir \"{options.DataDir}\"");

                string arguments = string.Join(" ", args);

                // Try pwsh (PowerShell 7+) first, then powershell.exe (Windows PowerShell 5.1)
                var psi = new ProcessStartInfo
                {
                    FileName = "pwsh.exe",
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                int exitCode = 1;
                string stdOut = "";
                string stdErr = "";

                try
                {
                    using (var proc = Process.Start(psi))
                    {
                        if (proc != null)
                        {
                            stdOut = proc.StandardOutput?.ReadToEnd() ?? "";
                            stdErr = proc.StandardError?.ReadToEnd() ?? "";
                            proc.WaitForExit(300000); // 5 min timeout
                            exitCode = proc.ExitCode;
                        }
                    }
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    // pwsh not found, try powershell.exe
                    psi.FileName = "powershell.exe";
                    using (var proc = Process.Start(psi))
                    {
                        if (proc != null)
                        {
                            stdOut = proc.StandardOutput?.ReadToEnd() ?? "";
                            stdErr = proc.StandardError?.ReadToEnd() ?? "";
                            proc.WaitForExit(300000);
                            exitCode = proc.ExitCode;
                        }
                    }
                }

                // Log output
                if (options.DebugLog)
                {
                    Console.WriteLine($"[STDOUT] {stdOut}");
                    if (!string.IsNullOrEmpty(stdErr))
                        Console.Error.WriteLine($"[STDERR] {stdErr}");
                }

                // Check for errors in output
                bool hadErrors = exitCode != 0 || !string.IsNullOrEmpty(stdErr);
                if (hadErrors && !string.IsNullOrEmpty(stdErr))
                {
                    // Filter out non-fatal PowerShell warnings
                    var errorLines = stdErr.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                        .Where(l => !l.Contains("WARNUNG") && !l.Contains("WARNING") && !l.Contains("Verbose:"))
                        .ToArray();
                    if (errorLines.Length > 0)
                        hadErrors = true;
                    else
                        hadErrors = false;
                }

                // Cleanup temp script
                try { File.Delete(tempScriptPath); } catch { }

                return hadErrors ? 1 : 0;
            }
            catch (Exception ex)
            {
                WriteLauncherError(options, ex);
                MessageBox.Show($"Failed to run ZeroHook: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        private static void WriteLauncherError(ZeroHookOptions options, Exception ex)
        {
            try
            {
                var dataDir = string.IsNullOrWhiteSpace(options.DataDir)
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jim-m-my", "ZeroHook")
                    : options.DataDir;
                if (!IsAllowedDataDir(dataDir))
                {
                    dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jim-m-my", "ZeroHook");
                }
                Directory.CreateDirectory(dataDir);
                var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\r\n";
                File.AppendAllText(Path.Combine(dataDir, "launcher_error.log"), line, Encoding.UTF8);
            }
            catch
            {
                // Logging must never mask the original failure.
            }
            Console.Error.WriteLine($"[ERROR] {ex.Message}");
        }

        private static bool IsAllowedDataDir(string dataDir)
        {
            try
            {
                var full = Path.GetFullPath(dataDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var folders = new[]
                {
                    Environment.SpecialFolder.LocalApplicationData,
                    Environment.SpecialFolder.ApplicationData,
                    Environment.SpecialFolder.CommonApplicationData
                };
                foreach (var folder in folders)
                {
                    var root = Path.GetFullPath(Environment.GetFolderPath(folder))
                        .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (string.IsNullOrWhiteSpace(root)) continue;
                    if (full.Equals(root, StringComparison.OrdinalIgnoreCase) ||
                        full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static string? GetEmbeddedScript()
        {
            var assembly = Assembly.GetExecutingAssembly();
            var resourceName = assembly.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith(ZeroHookScriptName, StringComparison.OrdinalIgnoreCase));

            if (resourceName == null)
            {
                return null;
            }

            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
            {
                return null;
            }

            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }
    }

    internal class ZeroHookOptions
    {
        public bool AutoBlock { get; set; }
        public bool ForceRescan { get; set; }
        public bool DebugLog { get; set; }
        public bool ShowAllApps { get; set; }
        public string Pids { get; set; } = "";
        public bool AddExclusion { get; set; }
        public bool RemoveExclusion { get; set; }
        public string ExclusionPath { get; set; } = "";
        public bool AfterUpdate { get; set; }
        public string DataDir { get; set; } = "";
        public bool ShowHelp { get; set; }
        public bool ShowVersion { get; set; }
    }
}