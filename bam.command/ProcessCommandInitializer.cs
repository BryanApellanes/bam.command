namespace Bam.Command
{
    /// <summary>
    /// Gives a tool executable its one command (bam.command#5). A tool has no commands that <c>bam</c> can list: everything
    /// after the context name goes to the executable, which handles its own subcommands. So the context has a single
    /// <see cref="ProcessCommand"/>, named <see cref="BrokeredCommandContext.DefaultContextName"/>, that runs it.
    /// </summary>
    public class ProcessCommandInitializer : IBrokeredCommandInitializer
    {
        /// <summary>Creates the initializer for one executable.</summary>
        /// <param name="executableFile">The tool executable.</param>
        public ProcessCommandInitializer(FileInfo executableFile)
        {
            ExecutableFile = executableFile ?? throw new ArgumentNullException(nameof(executableFile));
        }

        /// <summary>Gets the tool executable.</summary>
        public FileInfo ExecutableFile { get; }

        /// <summary>Returns the executable's single command.</summary>
        /// <returns>A dictionary holding one <see cref="ProcessCommand"/> under <see cref="BrokeredCommandContext.DefaultContextName"/>.</returns>
        public IDictionary<string, Bam.IBrokeredCommand> InitializeCommands()
        {
            return new Dictionary<string, Bam.IBrokeredCommand>
            {
                [BrokeredCommandContext.DefaultContextName] = new ProcessCommand(BrokeredCommandContext.DefaultContextName, ExecutableFile.FullName)
            };
        }
    }
}
