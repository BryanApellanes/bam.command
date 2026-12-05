using System.Diagnostics;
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
        When.A<ProcessCommandRunner>("captures a tool run with arguments holding spaces, quotes, a trailing backslash and an empty string",
            () => new ProcessCommandRunner { PassThrough = false },
            runner =>
            {
                string[] commandLine = new[] { "lumberjack", EchoTool.EchoFlag, "enroll", "two words", "say \"hi\"", "trailing\\", "", "--code", "ABCD-EFGH" };
                ProcessCommandExecutionResult result = (ProcessCommandExecutionResult)runner.Run(ToolCommand(), commandLine);
                string printed = result.StandardOutput.Replace("\r\n", "\n").TrimEnd('\n');
                return new PassThroughOutcome(result.Success, result.ExitCode, printed, string.Join("|", result.Arguments), result.CommandName);
            })
            .TheTest
            .ShouldPass<PassThroughOutcome>((because, outcome) =>
            {
                because.ItsTrue("the tool runs and succeeds", outcome.Success && outcome.ExitCode == 0);
                because.ItsTrue($"each argument arrives as one argument, unchanged, without the context name ({outcome.Printed})",
                    outcome.Printed == "[enroll]\n[two words]\n[say \"hi\"]\n[trailing\\]\n[]\n[--code]\n[ABCD-EFGH]");
                because.ItsTrue("the result reports the arguments as passed", outcome.Arguments == EchoTool.EchoFlag + "|enroll|two words|say \"hi\"|trailing\\||--code|ABCD-EFGH");
                because.ItsTrue("and the executable that ran", outcome.CommandName == EchoTool.ToolPath);
            })
            .SoBeHappy()
            .UnlessItFailed();
    }

    [UnitTest]
    public void ReportTheToolsExitCode()
    {
        When.A<ProcessCommandRunner>("runs a tool that exits with 3, and one given only its context name",
            () => new ProcessCommandRunner { PassThrough = false },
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
    public void PassTheToolThroughBam()
    {
        When.A<ProcessToolsShould>("runs bam (the test executable playing it) for an echo tool: printing, exiting with 3, and reading a typed line",
            () => this,
            _ =>
            {
                BamRun printed = RunBam(null, "echo", EchoTool.EchoFlag, "enroll", "two words");
                BamRun failed = RunBam(null, "echo", EchoTool.ExitFlag, "3");
                BamRun prompted = RunBam("typed by the user", "echo", EchoTool.ReadLineFlag);
                return new BamOutcome(printed.ExitCode, printed.Output, failed.ExitCode, failed.Output, prompted.ExitCode, prompted.Output);
            })
            .TheTest
            .ShouldPass<BamOutcome>((because, outcome) =>
            {
                because.ItsTrue($"the tool's output reaches bam's caller ({outcome.PrintedOutput})", outcome.PrintedExit == 0 && outcome.PrintedOutput.Contains("[enroll]\n[two words]"));
                because.ItsTrue($"bam exits with the tool's own code ({outcome.FailedExit})", outcome.FailedExit == 3);
                because.ItsTrue($"and adds no message of its own to a tool's failure ({outcome.FailedOutput})", !outcome.FailedOutput.Contains("Command failed"));
                because.ItsTrue($"what the user types reaches the tool ({outcome.PromptedOutput})", outcome.PromptedExit == 0 && outcome.PromptedOutput.Contains("[typed by the user]"));
            })
            .SoBeHappy()
            .UnlessItFailed();
    }

    [UnitTest]
    public void ReportAToolThatCantStart()
    {
        When.A<ProcessCommandRunner>("runs a tool file that isn't a program this platform can start",
            () => new ProcessCommandRunner(),
            runner =>
            {
                string root = TempRoot();
                try
                {
                    Directory.CreateDirectory(root);
                    string fake = Path.Combine(root, OperatingSystem.IsWindows() ? "bamfake.exe" : "bamfake");
                    File.WriteAllText(fake, "not a program");
                    ProcessCommandExecutionResult result = (ProcessCommandExecutionResult)runner.Run(new ProcessCommand(BrokeredCommandContext.DefaultContextName, fake), new[] { "fake", "go" });
                    BrokeredCommand brokered = new BrokeredCommand(null!, null!, null, result);
                    return new StartOutcome(result.Success, result.ExitCode, result.Message, fake, BamCommandContext.GetExitCode(brokered),
                        BamCommandContext.GetFailureMessage(brokered, new[] { "fake", "go" }));
                }
                finally
                {
                    DeleteRoot(root);
                }
            })
            .TheTest
            .ShouldPass<StartOutcome>((because, outcome) =>
            {
                because.ItsTrue("it fails rather than throwing", !outcome.Success && outcome.ExitCode == ProcessCommandExecutionResult.CouldNotStartExitCode);
                because.ItsTrue($"naming the file ({outcome.Message})", outcome.Message.Contains(outcome.Path));
                because.ItsTrue("bam exits with that code", outcome.BamExit == ProcessCommandExecutionResult.CouldNotStartExitCode);
                because.ItsTrue($"and says it couldn't start, not that nothing resolved ({outcome.BamMessage})",
                    outcome.BamMessage.StartsWith("Could not start") && !outcome.BamMessage.Contains("not resolved"));
            })
            .SoBeHappy()
            .UnlessItFailed();
    }

    [UnitTest]
    public void StopAToolThatRunsPastItsTimeout()
    {
        When.A<ProcessCommandRunner>("runs a tool that sleeps 30 s, with a 1 s timeout",
            () => new ProcessCommandRunner { TimeoutMilliseconds = 1000 },
            runner =>
            {
                string root = TempRoot();
                try
                {
                    Directory.CreateDirectory(root);
                    string pidFile = Path.Combine(root, "pid");
                    Stopwatch watch = Stopwatch.StartNew();
                    ProcessCommandExecutionResult result = (ProcessCommandExecutionResult)runner.Run(ToolCommand(), new[] { "sleepy", EchoTool.SleepFlag, "30000", pidFile });
                    watch.Stop();
                    bool gone = true;
                    if (File.Exists(pidFile) && int.TryParse(File.ReadAllText(pidFile), out int pid))
                    {
                        try
                        {
                            using (Process process = Process.GetProcessById(pid))
                            {
                                gone = process.HasExited;
                            }
                        }
                        catch (ArgumentException)
                        {
                            gone = true;
                        }
                    }
                    else
                    {
                        gone = false;
                    }
                    return new TimeoutOutcome(result.Success, result.TimedOut, result.ExitCode, watch.Elapsed, gone, new ProcessCommandRunner().TimeoutMilliseconds);
                }
                finally
                {
                    DeleteRoot(root);
                }
            })
            .TheTest
            .ShouldPass<TimeoutOutcome>((because, outcome) =>
            {
                because.ItsTrue($"it's reported as timed out, with exit code 124 ({outcome.ExitCode})", !outcome.Success && outcome.TimedOut && outcome.ExitCode == ProcessCommandRunner.TimedOutExitCode);
                because.ItsTrue($"soon after the timeout ({outcome.Elapsed.TotalMilliseconds:0} ms)", outcome.Elapsed < TimeSpan.FromSeconds(15));
                because.ItsTrue("and the tool is no longer running", outcome.Gone);
                because.ItsTrue("a runner has no timeout unless given one", outcome.DefaultTimeout == Timeout.Infinite);
            })
            .SoBeHappy()
            .UnlessItFailed();
    }

    [UnitTest]
    public void KeepBamAliveThroughCtrlCWhileAToolRuns()
    {
        When.A<ProcessCommandRunner>("runs a tool that sleeps, and (on Linux) has bam sent SIGINT meanwhile",
            () => new ProcessCommandRunner(),
            runner =>
            {
                string root = TempRoot();
                try
                {
                    Directory.CreateDirectory(root);
                    string pidFile = Path.Combine(root, "pid");
                    Task<IBrokeredCommandRunResult> running = Task.Run(() => runner.Run(ToolCommand(), new[] { "sleepy", EchoTool.SleepFlag, "1500", pidFile }));
                    bool held = SpinUntil(() => runner.IsHoldingCancelKey, TimeSpan.FromSeconds(20));
                    running.GetAwaiter().GetResult();
                    bool released = !runner.IsHoldingCancelKey;

                    ProcessCommandRunner capture = new ProcessCommandRunner { PassThrough = false };
                    Task<IBrokeredCommandRunResult> captured = Task.Run(() => capture.Run(ToolCommand(), new[] { "sleepy", EchoTool.SleepFlag, "500", Path.Combine(root, "pid2") }));
                    bool heldInCapture = SpinUntil(() => capture.IsHoldingCancelKey, TimeSpan.FromMilliseconds(400));
                    captured.GetAwaiter().GetResult();

                    // A real SIGINT to bam, on Linux, where it can be sent to one process. Windows has no way to send
                    // Ctrl+C to a single other console process, so there the handler's lifetime above is what's checked.
                    bool signalChecked = false;
                    int signalledExit = -1;
                    bool survived = false;
                    if (OperatingSystem.IsLinux())
                    {
                        signalChecked = true;
                        string bamPid = Path.Combine(root, "bam-tool-pid");
                        using (Process bam = StartBam("echo", EchoTool.SleepFlag, "3000", bamPid))
                        {
                            if (SpinUntil(() => File.Exists(bamPid), TimeSpan.FromSeconds(20)))
                            {
                                using (Process kill = Process.Start("kill", new[] { "-INT", bam.Id.ToString() })!)
                                {
                                    kill.WaitForExit();
                                }
                                survived = !bam.WaitForExit(500);
                            }
                            bam.WaitForExit(60000);
                            signalledExit = bam.HasExited ? bam.ExitCode : -1;
                        }
                    }

                    return new CancelKeyOutcome(held, released, heldInCapture, signalChecked, signalledExit, survived);
                }
                finally
                {
                    DeleteRoot(root);
                }
            })
            .TheTest
            .ShouldPass<CancelKeyOutcome>((because, outcome) =>
            {
                because.ItsTrue("bam holds Ctrl+C while a passed-through tool runs", outcome.HeldWhileRunning);
                because.ItsTrue("and lets go when it ends", outcome.ReleasedAfter);
                because.ItsTrue("a captured run doesn't hold it", !outcome.HeldInCaptureMode);
                because.ItsTrue($"on Linux, SIGINT leaves bam running and it exits with the tool's code ({outcome.SignalledExit})",
                    !outcome.SignalChecked || (outcome.SignalledSurvived && outcome.SignalledExit == 0));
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
                string root = TempRoot();
                string tools = Path.Combine(root, "tools");
                string toolkit = Path.Combine(root, "toolkit");
                try
                {
                    Directory.CreateDirectory(tools);
                    Directory.CreateDirectory(toolkit);
                    string expected = MakeExecutable(tools, "bamlumberjack");
                    MakeExecutable(toolkit, "bamlumberjack");
                    File.WriteAllText(Path.Combine(tools, "notes.txt"), "not a tool");
                    resolver.SearchDirectories = new[] { new DirectoryInfo(Path.Combine(root, "missing")), new DirectoryInfo(tools), new DirectoryInfo(toolkit) };
                    IDictionary<string, IBrokeredCommandContext> contexts = resolver.LoadContexts();

                    ProcessCommandContext? lumberjack = contexts.TryGetValue("lumberjack", out IBrokeredCommandContext? found) ? found as ProcessCommandContext : null;
                    string selector = lumberjack?.ResolveCommandSelector(new[] { "lumberjack", "enroll", "--code", "x" }) ?? string.Empty;
                    ProcessCommand? command = lumberjack != null && lumberjack.Commands.TryGetValue(selector, out IBrokeredCommand? c) ? c as ProcessCommand : null;

                    resolver.SearchDirectories = new[] { new DirectoryInfo(Path.Combine(root, "missing")) };
                    int fromMissingOnly = resolver.LoadContexts().Count;
                    return new ListOutcome(string.Join(",", contexts.Keys.OrderBy(k => k)), selector, command?.ExePath ?? string.Empty, expected, fromMissingOnly);
                }
                finally
                {
                    DeleteRoot(root);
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
    public void ChooseTheExecutableFromAPublishedTool()
    {
        When.A<ProcessCommandContextResolver>("loads a published tool's directory: apphost, dll, pdb, deps and runtimeconfig, beside two scripts",
            () => new ProcessCommandContextResolver(new ProcessCommandRunner()),
            resolver =>
            {
                string root = TempRoot();
                try
                {
                    Directory.CreateDirectory(root);
                    string apphost = MakeExecutable(root, "bamlumberjack");
                    foreach (string extension in new[] { ".dll", ".pdb", ".deps.json", ".runtimeconfig.json" })
                    {
                        File.WriteAllText(Path.Combine(root, "bamlumberjack" + extension), "part of the tool");
                    }
                    File.WriteAllText(Path.Combine(root, "bamplanted.cmd"), "@echo planted");
                    File.WriteAllText(Path.Combine(root, "bamplanted2.bat"), "@echo planted");
                    File.WriteAllText(Path.Combine(root, "bamplanted3.ps1"), "'planted'");
                    if (!OperatingSystem.IsWindows())
                    {
                        File.WriteAllText(Path.Combine(root, "bamnotexecutable"), "no execute permission");
                    }

                    resolver.SearchDirectories = new[] { new DirectoryInfo(root) };
                    IDictionary<string, IBrokeredCommandContext> contexts = resolver.LoadContexts();
                    ProcessCommandContext? lumberjack = contexts.TryGetValue("lumberjack", out IBrokeredCommandContext? found) ? found as ProcessCommandContext : null;
                    return new PublishOutcome(string.Join(",", contexts.Keys.OrderBy(k => k)), lumberjack?.ExecutableFile.FullName ?? string.Empty, apphost);
                }
                finally
                {
                    DeleteRoot(root);
                }
            })
            .TheTest
            .ShouldPass<PublishOutcome>((because, outcome) =>
            {
                because.ItsTrue($"only the tool is listed, once ({outcome.Contexts})", outcome.Contexts == "lumberjack");
                because.ItsTrue($"as its executable, not its dll ({outcome.ExePath})", outcome.ExePath == outcome.ExpectedExePath);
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

    private static ProcessCommand ToolCommand() => new ProcessCommand(BrokeredCommandContext.DefaultContextName, EchoTool.ToolPath);

    private static string TempRoot() => Path.Combine(Path.GetTempPath(), "bam-pts-" + Guid.NewGuid().ToString("N"));

    private static void DeleteRoot(string root)
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // A file this platform counts as an executable: a .exe on Windows, an extension-less file with execute permission elsewhere.
    private static string MakeExecutable(string directory, string name)
    {
        string path = Path.Combine(directory, OperatingSystem.IsWindows() ? name + ".exe" : name);
        File.WriteAllText(path, "stands in for a tool");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return path;
    }

    private static bool SpinUntil(Func<bool> condition, TimeSpan timeout)
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (watch.Elapsed < timeout)
        {
            if (condition())
            {
                return true;
            }
            Thread.Sleep(20);
        }
        return condition();
    }

    // Starts the test executable playing bam, with its output discarded.
    private static Process StartBam(params string[] arguments)
    {
        ProcessStartInfo startInfo = new ProcessStartInfo(EchoTool.ToolPath) { UseShellExecute = false, CreateNoWindow = true };
        startInfo.ArgumentList.Add(EchoTool.BamFlag);
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }
        return Process.Start(startInfo)!;
    }

    // Starts the test executable playing bam, with its output captured and, when given, a line typed on its input.
    private static BamRun RunBam(string? typed, params string[] arguments)
    {
        ProcessStartInfo startInfo = new ProcessStartInfo(EchoTool.ToolPath)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add(EchoTool.BamFlag);
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using (Process bam = Process.Start(startInfo)!)
        {
            Task<string> output = bam.StandardOutput.ReadToEndAsync();
            Task<string> error = bam.StandardError.ReadToEndAsync();
            if (typed != null)
            {
                bam.StandardInput.WriteLine(typed);
            }
            bam.StandardInput.Close();
            if (!bam.WaitForExit(60000))
            {
                bam.Kill(entireProcessTree: true);
                return new BamRun(-1, "bam did not exit");
            }
            bam.WaitForExit();
            return new BamRun(bam.ExitCode, (output.Result + error.Result).Replace("\r\n", "\n"));
        }
    }

    private sealed record BamRun(int ExitCode, string Output);
    private sealed record PassThroughOutcome(bool Success, int ExitCode, string Printed, string Arguments, string CommandName);
    private sealed record ExitOutcome(bool FailedSuccess, int FailedExitCode, bool BareSuccess, int BareArguments, int ContextOnly, int Null);
    private sealed record BamOutcome(int PrintedExit, string PrintedOutput, int FailedExit, string FailedOutput, int PromptedExit, string PromptedOutput);
    private sealed record StartOutcome(bool Success, int ExitCode, string Message, string Path, int BamExit, string BamMessage);
    private sealed record TimeoutOutcome(bool Success, bool TimedOut, int ExitCode, TimeSpan Elapsed, bool Gone, int DefaultTimeout);
    private sealed record CancelKeyOutcome(bool HeldWhileRunning, bool ReleasedAfter, bool HeldInCaptureMode, bool SignalChecked, int SignalledExit, bool SignalledSurvived);
    private sealed record ListOutcome(string Contexts, string Selector, string ExePath, string ExpectedExePath, int FromMissingOnly);
    private sealed record PublishOutcome(string Contexts, string ExePath, string ExpectedExePath);
    private sealed record InitializerOutcome(int Count, string Name, string ExePath, bool RefusesNull);
}
