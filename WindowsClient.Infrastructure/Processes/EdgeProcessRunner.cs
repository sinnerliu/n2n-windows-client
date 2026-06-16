using System;
using System.Collections.Generic;
using System.Diagnostics;
using WindowsClient.Core.Interfaces;
using WindowsClient.Core.Models;

namespace WindowsClient.Infrastructure.Processes
{
    public sealed class EdgeProcessRunner : IEdgeProcessRunner
    {
        public EdgeProcessHandle Start(EdgeCommandModel command, Action<string, string> onOutput)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = command.ExecutablePath,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };

            var argsList = new List<string>();
            foreach (var arg in command.Arguments)
            {
                if (arg.Contains(" ") && !arg.StartsWith("\"") && !arg.EndsWith("\""))
                {
                    argsList.Add("\"" + arg + "\"");
                }
                else
                {
                    argsList.Add(arg);
                }
            }
            startInfo.Arguments = string.Join(" ", argsList.ToArray());

            var process = new Process
            {
                StartInfo = startInfo,
                EnableRaisingEvents = true,
            };

            process.OutputDataReceived += (sender, e) =>
            {
                try
                {
                    if (e.Data != null && e.Data.Trim().Length > 0)
                    {
                        if (onOutput != null)
                        {
                            onOutput("Info", e.Data);
                        }
                    }
                }
                catch
                {
                }
            };

            process.ErrorDataReceived += (sender, e) =>
            {
                try
                {
                    if (e.Data != null && e.Data.Trim().Length > 0)
                    {
                        if (onOutput != null)
                        {
                            onOutput("Error", e.Data);
                        }
                    }
                }
                catch
                {
                }
            };

            if (!process.Start())
            {
                throw new InvalidOperationException(string.Format("Failed to start process {0}.", command.ExecutablePath));
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            var stopping = false;
            Action<int> unexpectedExitHandler = null;

            process.Exited += (sender, e) =>
            {
                if (!stopping)
                {
                    var handler = unexpectedExitHandler;
                    if (handler != null)
                    {
                        try
                        {
                            handler(process.ExitCode);
                        }
                        catch
                        {
                        }
                    }
                }
            };

            Action stopAction = () =>
            {
                stopping = true;
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill();
                        process.WaitForExit();
                    }
                }
                catch
                {
                    // 忽略异常
                }
                process.Dispose();
            };

            return new EdgeProcessHandle(process.Id, stopAction, handler => unexpectedExitHandler = handler);
        }


    }
}
