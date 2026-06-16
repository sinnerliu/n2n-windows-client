using System;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace WindowsClient.Infrastructure.Processes
{
    public class ProbeResult
    {
        private readonly bool _isValid;
        private readonly string _versionText;
        private readonly string _error;

        public ProbeResult(bool isValid, string versionText, string error)
        {
            _isValid = isValid;
            _versionText = versionText;
            _error = error;
        }

        public bool IsValid { get { return _isValid; } }
        public string VersionText { get { return _versionText; } }
        public string Error { get { return _error; } }
    }

    public class EdgeProcessProbe
    {
        private static readonly Regex VersionRegex = new Regex(@"Welcome to n2n v\.(?<version>[^\s]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public virtual ProbeResult Probe(string executablePath)
        {
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = executablePath,
                    Arguments = "-h",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };

                using (var process = new Process { StartInfo = startInfo })
                {
                    process.Start();

                    string stderr = string.Empty;
                    var stderrThread = new System.Threading.Thread(() =>
                    {
                        try
                        {
                            stderr = process.StandardError.ReadToEnd();
                        }
                        catch
                        {
                        }
                    });
                    stderrThread.Start();

                    var stdout = process.StandardOutput.ReadToEnd();
                    stderrThread.Join();
                    process.WaitForExit();

                    var combined = stdout + Environment.NewLine + stderr;
                    var version = ParseVersionText(combined);

                    return new ProbeResult(true, version, string.Empty);
                }
            }
            catch (Exception ex)
            {
                return new ProbeResult(false, string.Empty, ex.Message);
            }
        }

        public static string ParseVersionText(string output)
        {
            var match = VersionRegex.Match(output);
            return match.Success ? match.Groups["version"].Value : string.Empty;
        }
    }
}
