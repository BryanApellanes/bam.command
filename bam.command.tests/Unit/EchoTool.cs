namespace Bam.Command.Tests;

/// <summary>
/// A stand-in tool, run by starting the test executable with one of its flags as the first argument:
/// <list type="bullet">
/// <item><see cref="EchoFlag"/> prints each later argument on its own line between <c>[</c> and <c>]</c>;</item>
/// <item><see cref="ExitFlag"/> exits with the given code;</item>
/// <item><see cref="ReadLineFlag"/> reads a line from standard input and prints it the same way;</item>
/// <item><see cref="SleepFlag"/> writes its process id to the given file, then sleeps for the given milliseconds;</item>
/// <item><see cref="BamFlag"/> plays <c>bam</c>: brokers the later arguments through <see cref="BamCommandContext.Run"/>
/// with this executable as the only tool, <c>echo</c>, and exits with the code it returns.</item>
/// </list>
/// </summary>
internal static class EchoTool
{
    public const string EchoFlag = "--bam-command-test-echo-args";
    public const string ExitFlag = "--bam-command-test-exit-with";
    public const string ReadLineFlag = "--bam-command-test-read-line";
    public const string SleepFlag = "--bam-command-test-sleep";
    public const string BamFlag = "--bam-command-test-bam";

    /// <summary>Gets the test executable's own apphost, which stands in for a tool.</summary>
    public static string ToolPath
    {
        get
        {
            string dll = typeof(EchoTool).Assembly.Location;
            string apphost = Path.Combine(Path.GetDirectoryName(dll)!, Path.GetFileNameWithoutExtension(dll));
            return OperatingSystem.IsWindows() ? apphost + ".exe" : apphost;
        }
    }

    public static bool TryRun(string[] args, out int exitCode)
    {
        exitCode = 0;
        if (args.Length == 0)
        {
            return false;
        }

        switch (args[0])
        {
            case EchoFlag:
                foreach (string argument in args.Skip(1))
                {
                    System.Console.Out.WriteLine("[" + argument + "]");
                }
                System.Console.Out.Flush();
                return true;
            case ExitFlag when args.Length > 1 && int.TryParse(args[1], out int code):
                exitCode = code;
                return true;
            case ReadLineFlag:
                System.Console.Out.WriteLine("[" + (System.Console.In.ReadLine() ?? string.Empty) + "]");
                System.Console.Out.Flush();
                return true;
            case SleepFlag when args.Length > 2 && int.TryParse(args[1], out int milliseconds):
                File.WriteAllText(args[2], Environment.ProcessId.ToString());
                Thread.Sleep(milliseconds);
                return true;
            case BamFlag:
                exitCode = BamCommandContext.Run(new EchoBroker(), args.Skip(1).ToArray());
                return true;
            default:
                return false;
        }
    }

    /// <summary>A broker whose only context, <c>echo</c>, runs this executable as a passed-through tool.</summary>
    private sealed class EchoBroker : CommandBroker
    {
        public EchoBroker() : base(new EchoResolver())
        {
        }
    }

    private sealed class EchoResolver : CommandContextResolver
    {
        public override IDictionary<string, IBrokeredCommandContext> LoadContexts()
        {
            return new Dictionary<string, IBrokeredCommandContext>
            {
                ["echo"] = new ProcessCommandContext(new FileInfo(ToolPath), new ProcessCommandRunner()),
            };
        }
    }
}
