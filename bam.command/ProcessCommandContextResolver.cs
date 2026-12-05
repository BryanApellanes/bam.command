namespace Bam.Command
{
    /// <summary>
    /// Resolves command contexts by scanning directories for executables, creating a <see cref="ProcessCommandContext"/>
    /// for each one; a "bam" prefix is dropped from the context name (<c>bamlumberjack</c> is <c>lumberjack</c>).
    /// </summary>
    /// <remarks>
    /// An executable is a <c>.exe</c> on Windows, and a file with no extension and an execute permission elsewhere
    /// (bam.command#5). So a published .NET tool's <c>.dll</c>, <c>.pdb</c> and <c>.json</c> files beside it aren't tools,
    /// and neither are scripts (<c>.cmd</c>, <c>.bat</c>, <c>.ps1</c>, <c>.sh</c>), which would run through a shell.
    /// </remarks>
    public class ProcessCommandContextResolver : CommandContextResolver
    {
        const string bamPrefix = "bam";

        /// <summary>
        /// Initializes a new instance with the specified command runner, setting up default search
        /// directories and file filters.
        /// </summary>
        /// <param name="commandRunner">The runner used to execute process commands.</param>
        public ProcessCommandContextResolver(ProcessCommandRunner commandRunner) : base()
        {
            this.FileFilter = this.IsValidCommand;
            this.SetDirectories();
            this.CommandRunner = commandRunner;
        }

        protected ProcessCommandRunner CommandRunner { get; set; }

        /// <summary>
        /// Gets or sets the directories to search for executables in.
        /// </summary>
        public DirectoryInfo[] SearchDirectories
        {
            get;
            set;
        } = null!;

        /// <summary>
        /// Gets or sets the filter function used to determine whether a file path represents a valid command.
        /// </summary>
        public Func<string, bool> FileFilter { get; set; }

        /// <summary>
        /// Scans the search directories for executable files, stripping the "bam" prefix from context names,
        /// and returns a dictionary of process command contexts.
        /// </summary>
        /// <returns>A dictionary mapping context names to their <see cref="ProcessCommandContext"/> instances.</returns>
        public override IDictionary<string, IBrokeredCommandContext> LoadContexts()
        {
            Dictionary<string, IBrokeredCommandContext> commandContexts = new Dictionary<string, IBrokeredCommandContext>();

            foreach(DirectoryInfo directoryInfo in SearchDirectories)
            {
                // A search directory that doesn't exist (a project with no .bam/tools, say) has no tools; it isn't an error.
                if (!directoryInfo.Exists)
                {
                    continue;
                }

                foreach(FileInfo file in directoryInfo.GetFiles())
                {
                    if (IsValidCommand(file.FullName))
                    {
                        string contextName = Path.GetFileNameWithoutExtension(file.Name);
                        if(contextName.Length > bamPrefix.Length && contextName.ToLowerInvariant().StartsWith(bamPrefix))
                        {
                            contextName = contextName.TruncateFront(bamPrefix.Length);
                        }
                        // Directories are searched in order, so the first tool with a name wins (./.bam/tools before
                        // the toolkit); a second file with the same name is skipped rather than failing the whole load.
                        if (!commandContexts.ContainsKey(contextName))
                        {
                            commandContexts.Add(contextName, new ProcessCommandContext(file, this.CommandRunner));
                        }
                    }
                }
            }

            return commandContexts;
        }

        protected virtual void SetDirectories()
        {
            this.SearchDirectories = new DirectoryInfo[] { new DirectoryInfo(BamProfile.ToolkitPath) };
        }

        /// <summary>Gets whether the file is an executable this resolver lists as a tool.</summary>
        /// <param name="path">The file.</param>
        /// <returns>True for a <c>.exe</c> on Windows, or an extension-less file with an execute permission elsewhere.</returns>
        protected virtual bool IsValidCommand(string path)
        {
            return IsExecutable(path);
        }

        /// <summary>Gets whether the file is an executable on this platform (see the remarks on this class).</summary>
        /// <param name="path">The file.</param>
        /// <returns>True when the file is an executable.</returns>
        public static bool IsExecutable(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return false;
            }

            if (OperatingSystem.IsWindows())
            {
                return string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase);
            }

            if (Path.HasExtension(path))
            {
                return false;
            }

            const UnixFileMode anyExecute = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
            return (File.GetUnixFileMode(path) & anyExecute) != 0;
        }
    }
}
