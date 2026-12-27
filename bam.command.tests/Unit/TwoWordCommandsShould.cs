using System.Reflection;
using Bam.Command;
using Bam.Shell;
using Bam.DependencyInjection;
using Bam.Test;

namespace Bam
{
    /// <summary>How <c>menu key create</c> selects the hyphenated command <c>key-create</c> (bam.command#19).</summary>
    [UnitTestMenu("Two-word commands should", "twc")]
    public class TwoWordCommandsShould : UnitTestMenuContainer
    {
        public TwoWordCommandsShould(ServiceRegistry serviceRegistry) : base(serviceRegistry)
        {
        }

        [UnitTest]
        public void RunTheHyphenatedCommandForTwoWords()
        {
            When.A<TwoWordScenario>("runs key-create for key create, with its options, and still runs it by its hyphenated name", (scenario) =>
                {
                    string spaced = Run(new Commands(), "desk", "key", "create", "--lane=client");
                    string hyphenated = Run(new Commands(), "desk", "key-create", "--lane=web");
                    string selector = Context(new Commands()).ResolveCommandSelector(new[] { "desk", "key", "create" });
                    return new RunOutcome(spaced, hyphenated, selector);
                })
                .TheTest
                .ShouldPass<RunOutcome>((because, outcome) =>
                {
                    because.ItsTrue($"key create runs key-create with its option ({outcome.Spaced})", outcome.Spaced == "key-create lane=client");
                    because.ItsTrue($"key-create still runs ({outcome.Hyphenated})", outcome.Hyphenated == "key-create lane=web");
                    because.ItsTrue($"the selector is the hyphenated name ({outcome.Selector})", outcome.Selector == "key-create");
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        [UnitTest]
        public void PreferTheTwoWordCommandAndLeaveOneWordCommandsAlone()
        {
            When.A<TwoWordScenario>("prefers key-create over key for key create, runs key for key, and refuses an unknown second word as before", (scenario) =>
                {
                    string twoWords = Run(new Commands(), "desk", "key", "create");
                    string oneWord = Run(new Commands(), "desk", "key", "--lane=client");
                    string unknown = Run(new Commands(), "desk", "key", "nothing");
                    string option = Context(new Commands()).ResolveCommandSelector(new[] { "desk", "key", "--create" });
                    string short1 = Context(new Commands()).ResolveCommandSelector(new[] { "desk", "key" });
                    string missing = Run(new Commands(), "desk", "lock", "create");
                    return new PrecedenceOutcome(twoWords, oneWord, unknown, option, short1, missing);
                })
                .TheTest
                .ShouldPass<PrecedenceOutcome>((because, outcome) =>
                {
                    because.ItsTrue($"key create runs key-create, not key ({outcome.TwoWords})", outcome.TwoWords == "key-create lane=");
                    because.ItsTrue($"key alone runs key ({outcome.OneWord})", outcome.OneWord == "key lane=client");
                    because.ItsTrue($"an unknown second word is still refused as a stray, by name ({outcome.Unknown})", outcome.Unknown.Contains("\"nothing\"", StringComparison.Ordinal) && outcome.Unknown.Contains("isn't an option", StringComparison.Ordinal));
                    because.ItsTrue($"an option is never read as the second word ({outcome.Option})", outcome.Option == "key");
                    because.ItsTrue($"two arguments select the second ({outcome.Short})", outcome.Short == "key");
                    because.ItsTrue($"two words naming no command select nothing ({outcome.Missing})", outcome.Missing == "no command lock");
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        private static string Run(Commands commands, params string[] arguments)
        {
            TestContext context = Context(commands);
            IBrokeredCommandResult result = context.Execute(null!, arguments);
            if (result.Command == null)
            {
                return "no command " + context.ResolveCommandSelector(arguments);
            }

            IBrokeredCommandRunResult? run = result.RunResult;
            if (run == null || !run.Success)
            {
                return (run as MenuCommandRunResult)?.MenuItemRunResult?.Exception?.Message ?? "failed";
            }

            return commands.Ran;
        }

        private static TestContext Context(Commands commands)
        {
            JsonFileBrokeredCommandArgumentProvider provider = new JsonFileBrokeredCommandArgumentProvider(new CommandArgumentParser(), Path.GetTempPath());
            return new TestContext(new TestInitializer(commands), new MenuCommandRunner(new ServiceRegistry(), provider));
        }

        public sealed class TwoWordScenario
        {
        }

        public sealed class Commands
        {
            public string Ran { get; private set; } = string.Empty;

            public void Key(string? lane)
            {
                Ran = "key lane=" + lane;
            }

            public void KeyCreate(string? lane)
            {
                Ran = "key-create lane=" + lane;
            }
        }

        private sealed class TestInitializer : IBrokeredCommandInitializer
        {
            private readonly Commands _commands;

            public TestInitializer(Commands commands)
            {
                _commands = commands;
            }

            public IDictionary<string, IBrokeredCommand> InitializeCommands()
            {
                return new Dictionary<string, IBrokeredCommand>
                {
                    ["key"] = Command(nameof(Commands.Key)),
                    ["key-create"] = Command(nameof(Commands.KeyCreate)),
                };
            }

            private MenuCommand Command(string methodName)
            {
                MethodInfo method = typeof(Commands).GetMethod(methodName)!;
                return new MenuCommand(new MenuItem(_commands, method, typeof(Attribute)));
            }
        }

        private sealed class TestContext : BrokeredCommandContext
        {
            public TestContext(IBrokeredCommandInitializer initializer, IBrokeredCommandRunner runner) : base("desk", initializer, runner)
            {
            }
        }

        private sealed record RunOutcome(string Spaced, string Hyphenated, string Selector);

        private sealed record PrecedenceOutcome(string TwoWords, string OneWord, string Unknown, string Option, string Short, string Missing);
    }
}
