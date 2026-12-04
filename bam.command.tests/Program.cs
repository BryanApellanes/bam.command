using Bam.Console;

namespace Bam.Application
{
    [Serializable]
    class Program
    {
        static void Main(string[] args)
        {
            // ProcessToolsShould runs this test executable as a stand-in tool (bam.command#5).
            if (Bam.Command.Tests.EchoTool.TryRun(args, out int exitCode))
            {
                Environment.Exit(exitCode);
            }

            BamConsoleContext.StaticMain(args);
        }
    }
}
