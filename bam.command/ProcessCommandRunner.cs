using System.Diagnostics;
using Bam.CommandLine;

namespace Bam.Command
{
    /// <summary>
    /// Runs a tool executable (bam.command#5). The context name, the first argument, is dropped, and every argument after it
    /// is passed through <see cref="ProcessStartInfo.ArgumentList"/> unchanged, so spaces and quotes inside an argument
    /// reach the tool as they were typed.
    /// </summary>
    public class ProcessCommandRunner : IBrokeredCommandRunner
    {
        /// <summary>How long a tool may run before it is reported as timed out, in milliseconds. Default ten minutes.</summary>
        public int TimeoutMilliseconds { get; set; } = 600000;

        /// <summary>Runs the command's executable with the arguments after the context name.</summary>
        /// <param name="command">A <see cref="ProcessCommand"/>.</param>
        /// <param name="arguments">The full command line, context name first.</param>
        /// <returns>The tool's output, error output and exit code.</returns>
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
            ProcessStartInfo startInfo = CreateStartInfo(processCommand.ExePath, toolArguments);
            ProcessOutput processOutput = startInfo.Run(TimeoutMilliseconds);

            return new ProcessCommandExecutionResult(processOutput, processCommand.ExePath, toolArguments);
        }

        /// <summary>Builds the start information: no shell, output and error captured, one entry per argument.</summary>
        /// <param name="exePath">The executable.</param>
        /// <param name="toolArguments">The arguments for the tool.</param>
        /// <returns>The start information.</returns>
        public static ProcessStartInfo CreateStartInfo(string exePath, IEnumerable<string> toolArguments)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo(exePath)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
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
    }
}
