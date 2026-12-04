using Bam.CommandLine;

namespace Bam.Command
{
    /// <summary>The result of running a tool executable.</summary>
    public class ProcessCommandExecutionResult : IBrokeredCommandRunResult
    {
        private readonly string[] _arguments;

        /// <summary>Creates the result.</summary>
        /// <param name="processOutput">The tool's output, error output and exit code.</param>
        /// <param name="exePath">The executable that ran.</param>
        /// <param name="arguments">The arguments it was given, one entry each, as passed.</param>
        public ProcessCommandExecutionResult(ProcessOutput processOutput, string exePath, string[] arguments)
        {
            this.ProcessOutput = processOutput;
            this.CommandName = exePath;
            _arguments = arguments ?? Array.Empty<string>();
        }

        /// <summary>Gets or sets the tool's output, error output and exit code.</summary>
        public ProcessOutput ProcessOutput { get; set; }

        /// <summary>Gets the tool's error output.</summary>
        public string Message
        {
            get
            {
                return ProcessOutput.StandardError;
            }
        }

        /// <summary>Gets whether the tool exited with 0 and didn't time out.</summary>
        public bool Success
        {
            get
            {
                return this.ProcessOutput.ExitCode == 0 && !this.ProcessOutput.TimedOut;
            }
        }

        /// <summary>Gets the tool's exit code.</summary>
        public int ExitCode
        {
            get
            {
                return this.ProcessOutput.ExitCode;
            }
        }

        /// <summary>Gets the tool's standard output.</summary>
        public object Result
        {
            get
            {
                return this.ProcessOutput.StandardOutput;
            }
        }

        /// <summary>Gets the executable that ran.</summary>
        public string CommandName { get; }

        /// <summary>Gets the arguments the tool was given, one entry each, exactly as passed.</summary>
        public string[] Arguments
        {
            get
            {
                return (string[])_arguments.Clone();
            }
        }
    }
}
