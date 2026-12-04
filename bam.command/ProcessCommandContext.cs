namespace Bam.Command
{
    /// <summary>
    /// The command context for one tool executable found by <see cref="ProcessCommandContextResolver"/>: <c>bam &lt;tool&gt;
    /// ...</c> runs the executable with everything after the context name (bam.command#5).
    /// </summary>
    public class ProcessCommandContext : BrokeredCommandContext
    {
        /// <summary>Creates the context for an executable.</summary>
        /// <param name="executableFile">The tool executable.</param>
        /// <param name="commandRunner">The runner used to execute process commands.</param>
        public ProcessCommandContext(FileInfo executableFile, ProcessCommandRunner commandRunner) : base(Path.GetFileNameWithoutExtension(executableFile.Name), new ProcessCommandInitializer(executableFile), commandRunner)
        {
            this.ExecutableFile = executableFile;
        }

        /// <summary>Gets or sets the tool executable.</summary>
        public FileInfo ExecutableFile { get; set; }

        /// <summary>
        /// Always selects the executable's one command: the words after the context name are the tool's own subcommand
        /// and options, not a command for <c>bam</c> to look up.
        /// </summary>
        /// <param name="arguments">The full command line, context name first.</param>
        /// <returns><see cref="BrokeredCommandContext.DefaultContextName"/>.</returns>
        public override string ResolveCommandSelector(string[] arguments)
        {
            return DefaultContextName;
        }
    }
}
