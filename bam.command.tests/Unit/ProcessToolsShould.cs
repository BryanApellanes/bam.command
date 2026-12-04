using Bam.Command;
using Bam.Test;

namespace Bam.Command.Tests;

/// <summary>Covers running tool executables through <c>bam</c> (bam.command#5).</summary>
[UnitTestMenu("Process tools should", Selector = "pts")]
public class ProcessToolsShould
{
    [UnitTest]
    public void PassEveryArgumentAfterTheContextNameIntact()
    {
        When.A<ProcessCommandRunner>("runs a tool with arguments holding spaces, quotes, a trailing backslash and an empty string",
            () => new ProcessCommandRunner(),
            runner =>
            {
                string[] commandLine = new[] { "lumberjack", EchoTool.EchoFlag, "enroll", "two words", "say \"hi\"", "trailing\\", "", "--code", "ABCD-EFGH" };
                ProcessCommandExecutionResult result = (ProcessCommandExecutionResult)runner.Run(ToolCommand(), commandLine);
                string printed = ((string)result.Result).Replace("\r\n", "\n").TrimEnd('\n');
                return new PassThroughOutcome(result.Success, result.ExitCode, printed, string.Join("|", result.Arguments), result.CommandName);
            })
            .TheTest
            .ShouldPass<PassThroughOutcome>((because, outcome) =>
            {
                because.ItsTrue("the tool runs and succeeds", outcome.Success && outcome.ExitCode == 0);
                because.ItsTrue($"each argument arrives as one argument, unchanged, without the context name ({outcome.Printed})",
                    outcome.Printed == "[enroll]\n[two words]\n[say \"hi\"]\n[trailing\\]\n[]\n[--code]\n[ABCD-EFGH]");
                because.ItsTrue("the result reports the arguments as passed", outcome.Arguments == EchoTool.EchoFlag + "|enroll|two words|say \"hi\"|trailing\\||--code|ABCD-EFGH");
                because.ItsTrue("and the executable that ran", outcome.CommandName == ToolPath);
            })
            .SoBeHappy()
            .UnlessItFailed();
    }

    [UnitTest]
    public void ReportTheToolsExitCode()
    {
        When.A<ProcessCommandRunner>("runs a tool that exits with 3, and one given only its context name",
            () => new ProcessCommandRunner(),
            runner =>
            {
                ProcessCommandExecutionResult failed = (ProcessCommandExecutionResult)runner.Run(ToolCommand(), new[] { "lumberjack", EchoTool.ExitFlag, "3" });
                ProcessCommandExecutionResult bare = (ProcessCommandExecutionResult)runner.Run(ToolCommand(), new[] { "lumberjack", EchoTool.EchoFlag });
                return new ExitOutcome(failed.Success, failed.ExitCode, bare.Success, bare.Arguments.Length, ProcessCommandRunner.ToolArguments(new[] { "lumberjack" }).Length,
                    ProcessCommandRunner.ToolArguments(null).Length);
            })
            .TheTest
            .ShouldPass<ExitOutcome>((because, outcome) =>
            {
                because.ItsTrue("a non-zero exit is a failure with its code", !outcome.FailedSuccess && outcome.FailedExitCode == 3);
                because.ItsTrue("a tool run with no arguments of its own still runs", outcome.BareSuccess && outcome.BareArguments == 1);
                because.ItsTrue("only the context name, or nothing, gives the tool no arguments", outcome.ContextOnly == 0 && outcome.Null == 0);
            })
            .SoBeHappy()
            .UnlessItFailed();
    }

    [UnitTest]
    public void ListToolsAndSkipWhatIsntThere()
    {
        When.A<ProcessCommandContextResolver>("loads tools from a directory with bamlumberjack, a duplicate and a text file, behind one that doesn't exist",
            () => new ProcessCommandContextResolver(new ProcessCommandRunner()),
            resolver =>
            {
                string root = Path.Combine(Path.GetTempPath(), "bam-pts-" + Guid.NewGuid().ToString("N"));
                string tools = Path.Combine(root, "tools");
                string toolkit = Path.Combine(root, "toolkit");
                try
                {
                    Directory.CreateDirectory(tools);
                    Directory.CreateDirectory(toolkit);
                    File.WriteAllText(Path.Combine(tools, "bamlumberjack.exe"), "not run");
                    File.WriteAllText(Path.Combine(toolkit, "bamlumberjack.exe"), "shadowed");
                    File.WriteAllText(Path.Combine(tools, "notes.txt"), "not a tool");
                    resolver.SearchDirectories = new[] { new DirectoryInfo(Path.Combine(root, "missing")), new DirectoryInfo(tools), new DirectoryInfo(toolkit) };
                    IDictionary<string, IBrokeredCommandContext> contexts = resolver.LoadContexts();

                    ProcessCommandContext? lumberjack = contexts.TryGetValue("lumberjack", out IBrokeredCommandContext? found) ? found as ProcessCommandContext : null;
                    string selector = lumberjack?.ResolveCommandSelector(new[] { "lumberjack", "enroll", "--code", "x" }) ?? string.Empty;
                    ProcessCommand? command = lumberjack != null && lumberjack.Commands.TryGetValue(selector, out IBrokeredCommand? c) ? c as ProcessCommand : null;

                    resolver.SearchDirectories = new[] { new DirectoryInfo(Path.Combine(root, "missing")) };
                    int fromMissingOnly = resolver.LoadContexts().Count;
                    return new ListOutcome(string.Join(",", contexts.Keys.OrderBy(k => k)), selector, command?.ExePath ?? string.Empty,
                        Path.Combine(tools, "bamlumberjack.exe"), fromMissingOnly);
                }
                finally
                {
                    if (Directory.Exists(root))
                    {
                        Directory.Delete(root, recursive: true);
                    }
                }
            })
            .TheTest
            .ShouldPass<ListOutcome>((because, outcome) =>
            {
                because.ItsTrue($"bamlumberjack is listed as lumberjack and the text file isn't ({outcome.Contexts})", outcome.Contexts == "lumberjack");
                because.ItsTrue("every subcommand selects the tool's one command", outcome.Selector == BrokeredCommandContext.DefaultContextName);
                because.ItsTrue("the first directory's copy wins over the toolkit's", outcome.ExePath == outcome.ExpectedExePath);
                because.ItsTrue("a directory that doesn't exist gives no tools and no error", outcome.FromMissingOnly == 0);
            })
            .SoBeHappy()
            .UnlessItFailed();
    }

    [UnitTest]
    public void GiveEachToolOneDefaultCommand()
    {
        When.A<ProcessCommandInitializer>("initializes the commands for a tool file",
            () => new ProcessCommandInitializer(new FileInfo(Path.Combine(Path.GetTempPath(), "bamtool.exe"))),
            initializer =>
            {
                IDictionary<string, IBrokeredCommand> commands = initializer.InitializeCommands();
                ProcessCommand only = (ProcessCommand)commands.Values.Single();
                bool refusesNull = false;
                try
                {
                    new ProcessCommandInitializer(null!);
                }
                catch (ArgumentNullException)
                {
                    refusesNull = true;
                }
                return new InitializerOutcome(commands.Count, commands.Keys.Single(), only.ExePath, refusesNull);
            })
            .TheTest
            .ShouldPass<InitializerOutcome>((because, outcome) =>
            {
                because.ItsTrue("a tool has one command", outcome.Count == 1);
                because.ItsTrue("named DEFAULT", outcome.Name == BrokeredCommandContext.DefaultContextName);
                because.ItsTrue("that runs the tool file", outcome.ExePath == Path.Combine(Path.GetTempPath(), "bamtool.exe"));
                because.ItsTrue("an initializer needs its file", outcome.RefusesNull);
            })
            .SoBeHappy()
            .UnlessItFailed();
    }

    // The test assembly's own apphost stands in for a tool, so the test doesn't depend on how the runner was started.
    private static string ToolPath
    {
        get
        {
            string dll = typeof(EchoTool).Assembly.Location;
            string apphost = Path.Combine(Path.GetDirectoryName(dll)!, Path.GetFileNameWithoutExtension(dll));
            return OperatingSystem.IsWindows() ? apphost + ".exe" : apphost;
        }
    }

    private static ProcessCommand ToolCommand() => new ProcessCommand(BrokeredCommandContext.DefaultContextName, ToolPath);

    private sealed record PassThroughOutcome(bool Success, int ExitCode, string Printed, string Arguments, string CommandName);
    private sealed record ExitOutcome(bool FailedSuccess, int FailedExitCode, bool BareSuccess, int BareArguments, int ContextOnly, int Null);
    private sealed record ListOutcome(string Contexts, string Selector, string ExePath, string ExpectedExePath, int FromMissingOnly);
    private sealed record InitializerOutcome(int Count, string Name, string ExePath, bool RefusesNull);
}
