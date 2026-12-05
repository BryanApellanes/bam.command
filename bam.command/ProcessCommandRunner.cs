using System.ComponentModel;
using System.Diagnostics;
using Bam.CommandLine;

namespace Bam.Command
{
    /// <summary>
    /// Runs a tool executable (bam.command#5). The context name, the first argument, is dropped, and every argument after it
    /// is passed through <see cref="ProcessStartInfo.ArgumentList"/> unchanged, so spaces and quotes inside an argument
    /// reach the tool as they were typed.
    /// </summary>
    /// <remarks>
    /// By default the tool is passed through: it shares <c>bam</c>'s console (standard input, output and error), so its
    /// prompts and output appear as it writes them, and its exit code becomes <c>bam</c>'s. With
    /// <see cref="PassThrough"/> off, its output and error output are captured into the result instead.
    /// </remarks>
    public class ProcessCommandRunner : IBrokeredCommandRunner
    {
        /// <summary>
        /// Gets or sets how long a tool may run before it is stopped and reported as timed out, in milliseconds.
        /// Default <see cref="Timeout.Infinite"/>: a tool such as a log tail runs until it ends or is interrupted.
        /// </summary>
        public int TimeoutMilliseconds { get; set; } = Timeout.Infinite;

        /// <summary>Gets or sets whether the tool shares the console (the default) rather than having its output captured.</summary>
        public bool PassThrough { get; set; } = true;

        /// <summary>Runs the command's executable with the arguments after the context name.</summary>
        /// <param name="command">A <see cref="ProcessCommand"/>.</param>
        /// <param name="arguments">The full command line, context name first.</param>
        /// <returns>The tool's exit code, and its output when it was captured; a failed result when it couldn't start.</returns>
        /// <exception cref="ArgumentException"><paramref name="command"/> is not a <see cref="ProcessCommand"/>.</exception>
        public IBrokeredCommandRunResult Run(IBrokeredCommand command, string[] arguments)
        {
            Args.ThrowIfNull(command, nameof(command));

            ProcessCommand? processCommand = command as ProcessCommand;
            if (processCommand == null)
            {
                throw new ArgumentException($"Unsupported command type, should be of type {nameof(ProcessCommand)} but was {command.GetType().Name}");
            }

            string[] toolArguments = ToolArguments(arguments);
            ProcessStartInfo startInfo = CreateStartInfo(processCommand.ExePath, toolArguments, capture: !PassThrough);
            try
            {
                if (!PassThrough)
                {
                    ProcessOutput processOutput = startInfo.Run(TimeoutMilliseconds);
                    return new ProcessCommandExecutionResult(processOutput, processCommand.ExePath, toolArguments);
                }

                return RunPassedThrough(startInfo, processCommand.ExePath, toolArguments);
            }
            catch (Win32Exception ex)
            {
                // Not a valid executable for this platform, no execute permission, or gone since it was listed: the tool
                // was found but can't run, which is a different failure from a context that didn't resolve.
                return ProcessCommandExecutionResult.CouldNotStart(processCommand.ExePath, toolArguments, ex);
            }
        }

        /// <summary>Builds the start information: no shell, one entry per argument, output captured or shared.</summary>
        /// <param name="exePath">The executable.</param>
        /// <param name="toolArguments">The arguments for the tool.</param>
        /// <param name="capture">True to capture output and error output; false to share the console.</param>
        /// <returns>The start information.</returns>
        public static ProcessStartInfo CreateStartInfo(string exePath, IEnumerable<string> toolArguments, bool capture = false)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo(exePath)
            {
                UseShellExecute = false,
                RedirectStandardOutput = capture,
                RedirectStandardError = capture,
                CreateNoWindow = capture,
            };
            foreach (string argument in toolArguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            return startInfo;
        }

        /// <summary>Returns the arguments after the context name; none when there are none.</summary>
        /// <param name="arguments">The full command line, context name first.</param>
        public static string[] ToolArguments(string[]? arguments)
        {
            if (arguments == null || arguments.Length <= 1)
            {
                return Array.Empty<string>();
            }

            return arguments.Skip(1).ToArray();
        }

        private ProcessCommandExecutionResult RunPassedThrough(ProcessStartInfo startInfo, string exePath, string[] toolArguments)
        {
            using (Process process = new Process { StartInfo = startInfo })
            {
                process.Start();
                if (!process.WaitForExit(TimeoutMilliseconds))
                {
                    // The tool and anything it started are stopped, so a hung tool doesn't outlive bam.
                    try
                    {
                        process.Kill(entireProcessTree: true);
                    }
                    catch (InvalidOperationException)
                    {
                        // It exited between the timeout and the kill.
                    }

                    process.WaitForExit();
                    return new ProcessCommandExecutionResult(-1, true, string.Empty, $"{exePath} was stopped after {TimeoutMilliseconds} ms.", exePath, toolArguments);
                }

                return new ProcessCommandExecutionResult(process.ExitCode, false, string.Empty, string.Empty, exePath, toolArguments);
            }
        }
    }
}
