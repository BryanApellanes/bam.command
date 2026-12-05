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
    /// While a passed-through tool runs, Ctrl+C is left to the tool: <c>bam</c> stays alive, so the tool can clean up and
    /// <c>bam</c> still exits with the code the tool ends with.
    /// </remarks>
    public class ProcessCommandRunner : IBrokeredCommandRunner
    {
        /// <summary>The exit code reported for a tool stopped at its timeout, as <c>timeout(1)</c> reports it.</summary>
        public const int TimedOutExitCode = 124;

        private int _holdingCancelKey;

        /// <summary>
        /// Gets or sets how long a tool may run before it is stopped and reported as timed out, in milliseconds.
        /// Default <see cref="Timeout.Infinite"/>: a tool such as a log tail runs until it ends or is interrupted.
        /// </summary>
        public int TimeoutMilliseconds { get; set; } = Timeout.Infinite;

        /// <summary>Gets or sets whether the tool shares the console (the default) rather than having its output captured.</summary>
        public bool PassThrough { get; set; } = true;

        /// <summary>Gets whether this runner is waiting on a passed-through tool and keeping Ctrl+C from ending <c>bam</c>.</summary>
        public bool IsHoldingCancelKey => Volatile.Read(ref _holdingCancelKey) == 1;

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
            if (PassThrough)
            {
                return RunPassedThrough(startInfo, processCommand.ExePath, toolArguments);
            }

            try
            {
                ProcessOutput processOutput = startInfo.Run(TimeoutMilliseconds);
                return new ProcessCommandExecutionResult(processOutput, processCommand.ExePath, toolArguments);
            }
            catch (Win32Exception ex)
            {
                // Run throws this only from starting the process.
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
                try
                {
                    process.Start();
                }
                catch (Win32Exception ex)
                {
                    // Not a valid executable for this platform, no execute permission, or gone since it was listed: the
                    // tool was found but can't run, which is a different failure from a context that didn't resolve.
                    return ProcessCommandExecutionResult.CouldNotStart(exePath, toolArguments, ex);
                }

                // The tool shares the console, so Ctrl+C reaches it as well; bam ignores it until the tool has ended, so
                // it can report the tool's own exit code instead of dying first and leaving the tool behind.
                System.Console.CancelKeyPress += KeepRunning;
                Volatile.Write(ref _holdingCancelKey, 1);
                try
                {
                    if (!process.WaitForExit(TimeoutMilliseconds))
                    {
                        Stop(process);
                        return new ProcessCommandExecutionResult(TimedOutExitCode, true, string.Empty, $"{exePath} was stopped after {TimeoutMilliseconds} ms.", exePath, toolArguments);
                    }

                    return new ProcessCommandExecutionResult(process.ExitCode, false, string.Empty, string.Empty, exePath, toolArguments);
                }
                finally
                {
                    Volatile.Write(ref _holdingCancelKey, 0);
                    System.Console.CancelKeyPress -= KeepRunning;
                }
            }
        }

        private static void KeepRunning(object? sender, ConsoleCancelEventArgs e)
        {
            e.Cancel = true;
        }

        // Stops the tool and anything it started, so a hung tool doesn't outlive bam.
        private static void Stop(Process process)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // It exited between the timeout and the kill.
            }
            catch (Win32Exception ex)
            {
                // It couldn't be killed (it was exiting, or isn't ours to kill); report it and don't wait on it.
                System.Diagnostics.Trace.WriteLine($"Could not stop {process.StartInfo.FileName}: {ex.Message}");
                return;
            }

            process.WaitForExit();
        }
    }
}
