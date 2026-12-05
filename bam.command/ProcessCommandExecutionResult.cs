using Bam.CommandLine;

namespace Bam.Command
{
    /// <summary>The result of running a tool executable.</summary>
    public class ProcessCommandExecutionResult : IExitCodeRunResult
    {
        /// <summary>The exit code reported for a tool that couldn't be started, as shells report "found but not executable".</summary>
        public const int CouldNotStartExitCode = 126;

        private readonly string[] _arguments;

        /// <summary>Creates the result of a run whose output was captured.</summary>
        /// <param name="processOutput">The tool's output, error output and exit code.</param>
        /// <param name="exePath">The executable that ran.</param>
        /// <param name="arguments">The arguments it was given, one entry each, as passed.</param>
        public ProcessCommandExecutionResult(ProcessOutput processOutput, string exePath, string[] arguments)
            : this(processOutput.ExitCode, processOutput.TimedOut, processOutput.StandardOutput, processOutput.StandardError, exePath, arguments)
        {
        }

        /// <summary>Creates the result of a run.</summary>
        /// <param name="exitCode">The tool's exit code.</param>
        /// <param name="timedOut">Whether the tool was stopped for running past its timeout.</param>
        /// <param name="standardOutput">What the tool wrote to standard output, when it was captured; else empty.</param>
        /// <param name="message">What went wrong, or the tool's error output when it was captured; else empty.</param>
        /// <param name="exePath">The executable that ran.</param>
        /// <param name="arguments">The arguments it was given, one entry each, as passed.</param>
        public ProcessCommandExecutionResult(int exitCode, bool timedOut, string? standardOutput, string? message, string exePath, string[] arguments)
        {
            ExitCode = exitCode;
            TimedOut = timedOut;
            StandardOutput = standardOutput ?? string.Empty;
            Message = message ?? string.Empty;
            CommandName = exePath;
            _arguments = arguments ?? Array.Empty<string>();
        }

        /// <summary>Creates the result for a tool that couldn't be started.</summary>
        /// <param name="exePath">The executable.</param>
        /// <param name="arguments">The arguments it would have been given.</param>
        /// <param name="error">Why it couldn't start, as the operating system said.</param>
        /// <returns>A failed result naming the executable and the error.</returns>
        public static ProcessCommandExecutionResult CouldNotStart(string exePath, string[] arguments, Exception error)
        {
            return new ProcessCommandExecutionResult(CouldNotStartExitCode, false, string.Empty, $"Could not start {exePath}: {error.Message}", exePath, arguments);
        }

        /// <summary>Gets what went wrong, or the tool's error output when it was captured.</summary>
        public string Message { get; }

        /// <summary>Gets whether the tool exited with 0 and didn't time out.</summary>
        public bool Success => ExitCode == 0 && !TimedOut;

        /// <summary>Gets the tool's exit code; <see cref="ProcessCommandRunner.TimedOutExitCode"/> when it was stopped at its timeout.</summary>
        public int ExitCode { get; }

        /// <summary>Gets whether the tool was stopped for running past its timeout.</summary>
        public bool TimedOut { get; }

        /// <summary>Gets what the tool wrote to standard output when it was captured; empty when it went to the console.</summary>
        public string StandardOutput { get; }

        /// <summary>Gets the tool's standard output (see <see cref="StandardOutput"/>).</summary>
        public object Result => StandardOutput;

        /// <summary>Gets the executable that ran.</summary>
        public string CommandName { get; }

        /// <summary>Gets the arguments the tool was given, one entry each, exactly as passed.</summary>
        public string[] Arguments => (string[])_arguments.Clone();
    }
}
