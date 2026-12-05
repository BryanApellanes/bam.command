namespace Bam.Command
{
    /// <summary>A run result that carries a process exit code, which <see cref="BamCommandContext"/> exits with.</summary>
    public interface IExitCodeRunResult : IBrokeredCommandRunResult
    {
        /// <summary>Gets the exit code the run ended with.</summary>
        int ExitCode { get; }
    }
}
