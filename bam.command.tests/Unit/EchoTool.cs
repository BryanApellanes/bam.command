namespace Bam.Command.Tests;

/// <summary>
/// A stand-in tool: when the test executable is started with <see cref="EchoFlag"/> it prints each later argument on its
/// own line between <c>[</c> and <c>]</c> and exits; with <see cref="ExitFlag"/> it exits with the given code.
/// </summary>
internal static class EchoTool
{
    public const string EchoFlag = "--bam-command-test-echo-args";
    public const string ExitFlag = "--bam-command-test-exit-with";

    public static bool TryRun(string[] args, out int exitCode)
    {
        exitCode = 0;
        if (args.Length == 0)
        {
            return false;
        }

        if (args[0] == EchoFlag)
        {
            foreach (string argument in args.Skip(1))
            {
                System.Console.Out.WriteLine("[" + argument + "]");
            }
            System.Console.Out.Flush();
            return true;
        }

        if (args[0] == ExitFlag && args.Length > 1 && int.TryParse(args[1], out int code))
        {
            exitCode = code;
            return true;
        }

        return false;
    }
}
