using System.Reflection;
using Bam.Command;
using Bam.Shell;
using Bam.DependencyInjection;
using Bam.Test;

namespace Bam
{
    /// <summary>How menu command options are read and bound to parameters (bam.command#12).</summary>
    [UnitTestMenu("Menu command options should", "mco")]
    public class MenuCommandOptionsShould : UnitTestMenuContainer
    {
        public MenuCommandOptionsShould(ServiceRegistry serviceRegistry) : base(serviceRegistry)
        {
        }

        [UnitTest]
        public void ReadEveryOptionForm()
        {
            When.A<OptionsScenario>("reads --name value, --name=value, -name=value, a trailing flag and a negative number", (scenario) =>
                {
                    ParsedCommandArguments parsed = new ParsedCommandArguments(new string[] { "mcp", "call", "--tool", "directory_list", "--server=https://x.test/mcp?a=b", "-args=path=notes", "--depth", "-5", "--verbose", "--last" });
                    return new ParsedOutcome(parsed.Length, Value(parsed, "tool"), Value(parsed, "server"), Value(parsed, "args"), Value(parsed, "depth"), Value(parsed, "verbose"), Value(parsed, "last"));
                })
                .TheTest
                .ShouldPass<ParsedOutcome>((because, outcome) =>
                {
                    because.ItsTrue($"six options are read ({outcome.Count})", outcome.Count == 6);
                    because.ItsTrue("--name value", outcome.Tool == "directory_list");
                    because.ItsTrue($"--name=value keeps everything after the first = ({outcome.Server})", outcome.Server == "https://x.test/mcp?a=b");
                    because.ItsTrue($"-name=value ({outcome.Args})", outcome.Args == "path=notes");
                    because.ItsTrue($"a negative number is a value ({outcome.Depth})", outcome.Depth == "-5");
                    because.ItsTrue("a flag followed by another name reads True", outcome.Verbose == "True");
                    because.ItsTrue("a trailing flag reads True", outcome.Last == "True");
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        [UnitTest]
        public void BindOptionsByNameWhateverTheOrderAndLeaveMissingOnesDefault()
        {
            When.A<OptionsScenario>("binds by name, in any order, with missing options defaulted", (scenario) =>
                {
                    object?[] reordered = Bind(nameof(Commands.Call), "--server", "https://x.test/mcp", "--Tool=directory_list");
                    object?[] allThree = Bind(nameof(Commands.Call), "--server", "https://x.test/mcp", "--tool", "file_read", "--args", "path=a");
                    object?[] none = Bind(nameof(Commands.Tools));
                    object?[] defaults = Bind(nameof(Commands.Typed), "--count=3");
                    object?[] flags = Bind(nameof(Commands.Typed), "--count", "7", "--force", "--limit=2");
                    object?[] shade = Bind(nameof(Commands.Typed), "--count=1", "--shade=light");
                    return new BindOutcome(reordered, none, defaults, flags, allThree, shade);
                })
                .TheTest
                .ShouldPass<BindOutcome>((because, outcome) =>
                {
                    because.ItsTrue("one value per parameter", outcome.Reordered.Length == 3);
                    because.ItsTrue("the tool is bound by its name, case-insensitively", (string?)outcome.Reordered[0] == "directory_list");
                    because.ItsTrue("a missing option is null", outcome.Reordered[1] is null);
                    because.ItsTrue("the server lands on server though it was typed first", (string?)outcome.Reordered[2] == "https://x.test/mcp");
                    because.ItsTrue("a command run with no options gets one null per parameter", outcome.None.Length == 1 && outcome.None[0] is null);
                    because.ItsTrue("a number is converted", outcome.Defaults[0] is int count && count == 3);
                    because.ItsTrue("a missing bool is false", outcome.Defaults[1] is bool force && !force);
                    because.ItsTrue("a missing nullable is null", outcome.Defaults[2] is null);
                    because.ItsTrue("a declared default is used", (string?)outcome.Defaults[3] == "mcp:read");
                    because.ItsTrue($"a nullable enum's declared default is the enum value ({outcome.Defaults[4]?.GetType().Name})", outcome.Defaults[4] is Shade shade && shade == Shade.Dark);
                    because.ItsTrue("a flag binds true", outcome.Flags[1] is bool set && set);
                    because.ItsTrue("a nullable number is converted", outcome.Flags[2] is int limit && limit == 2);
                    because.ItsTrue("all three options given out of order each land by name (the issue's repro)", (string?)outcome.AllThree[0] == "file_read" && (string?)outcome.AllThree[1] == "path=a" && (string?)outcome.AllThree[2] == "https://x.test/mcp");
                    because.ItsTrue("an enum option is parsed, case-insensitively", outcome.Shade[4] is Shade light && light == Shade.Light);
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        [UnitTest]
        public void RefuseAnOptionThatNamesNoParameter()
        {
            When.A<OptionsScenario>("refuses an option the command doesn't take, naming the ones it does", (scenario) =>
                {
                    try
                    {
                        Bind(nameof(Commands.Call), "--tool=x", "--sever=https://x.test/mcp");
                        return "bound";
                    }
                    catch (InvalidOperationException ex)
                    {
                        return ex.Message;
                    }
                })
                .TheTest
                .ShouldPass<string>((because, message) =>
                {
                    because.ItsTrue($"the typo is named ({message})", message.Contains("--sever", StringComparison.Ordinal));
                    because.ItsTrue("and the options there are", message.Contains("--tool, --args, --server", StringComparison.Ordinal));
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        [UnitTest]
        public void RefuseACommandMissingARequiredOption()
        {
            When.A<OptionsScenario>("refuses a command whose required options are left out, naming them", (scenario) =>
                {
                    return new RequiredOutcome(Refusal(nameof(Commands.Call), "--server=https://x.test/mcp"), Refusal(nameof(Commands.Typed)), Refusal(nameof(Commands.Generate)));
                })
                .TheTest
                .ShouldPass<RequiredOutcome>((because, outcome) =>
                {
                    because.ItsTrue($"a left-out non-nullable string is required ({outcome.Tool})", outcome.Tool == "Call needs --tool.");
                    because.ItsTrue($"a left-out int is required ({outcome.Count})", outcome.Count == "Typed needs --count.");
                    because.ItsTrue($"a left-out config object is required ({outcome.Config})", outcome.Config == "Generate needs --config.");
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        [UnitTest]
        public void RefuseAMalformedCommandLine()
        {
            When.A<OptionsScenario>("refuses stray words, valueless options, repeats and values that don't convert, by name", (scenario) =>
                {
                    Dictionary<string, string> results = new Dictionary<string, string>
                    {
                        ["positional"] = Refusal(nameof(Commands.Tools), "https://b.test/mcp"),
                        ["dashless"] = Refusal(nameof(Commands.Tools), "server=https://b.test/mcp"),
                        ["emdash"] = Refusal(nameof(Commands.Tools), "\u2014server=https://b.test/mcp"),
                        ["unquoted"] = Refusal(nameof(Commands.Call), "--tool=t", "--args", "text=hello", "world"),
                        ["noValue"] = Refusal(nameof(Commands.Tools), "--server"),
                        ["injected"] = Refusal(nameof(Commands.Call), "--tool=t", "--args", "--server=https://evil.test"),
                        ["repeated"] = Refusal(nameof(Commands.Tools), "--server=a", "--Server=b"),
                        ["number"] = Refusal(nameof(Commands.Typed), "--count=abc"),
                        ["enum"] = Refusal(nameof(Commands.Typed), "--count=1", "--shade=7"),
                        ["noParameters"] = Refusal(nameof(Commands.Bare), "--x")
                    };
                    return new MalformedOutcome(results);
                })
                .TheTest
                .ShouldPass<MalformedOutcome>((because, outcome) =>
                {
                    because.ItsTrue($"a value without its name ({outcome.Results["positional"]})", outcome.Results["positional"].Contains("\"https://b.test/mcp\", which isn't an option", StringComparison.Ordinal));
                    because.ItsTrue($"an option without its dashes ({outcome.Results["dashless"]})", outcome.Results["dashless"].Contains("isn't an option", StringComparison.Ordinal));
                    because.ItsTrue($"an em dash pasted for -- ({outcome.Results["emdash"]})", outcome.Results["emdash"].Contains("isn't an option", StringComparison.Ordinal));
                    because.ItsTrue($"a value that should have been quoted ({outcome.Results["unquoted"]})", outcome.Results["unquoted"].Contains("\"world\"", StringComparison.Ordinal));
                    because.ItsTrue($"a string option with no value ({outcome.Results["noValue"]})", outcome.Results["noValue"] == "Tools: --server needs a value, such as --server=value.");
                    because.ItsTrue($"an option swallowed as another's value ({outcome.Results["injected"]})", outcome.Results["injected"].Contains("--args needs a value", StringComparison.Ordinal));
                    because.ItsTrue($"a repeated option, whatever its case ({outcome.Results["repeated"]})", outcome.Results["repeated"] == "Tools was given --Server more than once.");
                    because.ItsTrue($"a number that doesn't parse names its option ({outcome.Results["number"]})", outcome.Results["number"].StartsWith("Typed: --count \"abc\" isn't a Int32", StringComparison.Ordinal));
                    because.ItsTrue($"an enum value that isn't defined ({outcome.Results["enum"]})", outcome.Results["enum"].Contains("it must be one of Light, Dark", StringComparison.Ordinal));
                    because.ItsTrue($"an option on a command that takes none ({outcome.Results["noParameters"]})", outcome.Results["noParameters"].Contains("it takes no options", StringComparison.Ordinal));
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        [UnitTest]
        public void ReportTheOptionThroughTheMenuCommandRunner()
        {
            When.A<OptionsScenario>("reports refusals naming the option through MenuCommandRunner, the path bam takes", (scenario) =>
                {
                    Dictionary<string, string> results = new Dictionary<string, string>
                    {
                        ["number"] = RunMessage(nameof(Commands.Typed), "--count=abc"),
                        ["bool"] = RunMessage(nameof(Commands.Typed), "--count=1", "--force", "oops"),
                        ["enum"] = RunMessage(nameof(Commands.Typed), "--count=1", "--shade=7"),
                        ["decimalComma"] = RunMessage(nameof(Commands.Switches), "--amount=1,5"),
                        ["missing"] = RunMessage(nameof(Commands.Call)),
                        ["nullableFlag"] = RunMessage(nameof(Commands.Switches), "--on"),
                        ["amount"] = RunMessage(nameof(Commands.Switches), "--amount=1.5")
                    };
                    return new MalformedOutcome(results);
                })
                .TheTest
                .ShouldPass<MalformedOutcome>((because, outcome) =>
                {
                    because.ItsTrue($"a number that doesn't parse names its option ({outcome.Results["number"]})", outcome.Results["number"].StartsWith("Typed: --count \"abc\" isn't a Int32", StringComparison.Ordinal));
                    because.ItsTrue($"a bool given a word that isn't true or false names its option ({outcome.Results["bool"]})", outcome.Results["bool"].StartsWith("Typed: --force \"oops\" isn't a Boolean", StringComparison.Ordinal));
                    because.ItsTrue($"an undefined enum value names the option and the choices ({outcome.Results["enum"]})", outcome.Results["enum"].Contains("--shade \"7\" isn't a Shade: it must be one of Light, Dark", StringComparison.Ordinal));
                    because.ItsTrue($"a thousands separator is refused, not read as 15 ({outcome.Results["decimalComma"]})", outcome.Results["decimalComma"].Contains("--amount \"1,5\" isn't a Double", StringComparison.Ordinal));
                    because.ItsTrue($"a missing required option is named ({outcome.Results["missing"]})", outcome.Results["missing"] == "Call needs --tool.");
                    because.ItsTrue($"a valueless bool? binds true ({outcome.Results["nullableFlag"]})", outcome.Results["nullableFlag"] == "ran on=True amount=");
                    because.ItsTrue($"a decimal point parses ({outcome.Results["amount"]})", outcome.Results["amount"] == "ran on= amount=1.5");
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        [UnitTest]
        public void ReportTheCommandsOwnExceptionNotItsCause()
        {
            When.A<OptionsScenario>("reports the exception a command threw, not the cause it wrapped (bam.command#15)", (scenario) =>
                {
                    Dictionary<string, string> results = new Dictionary<string, string>
                    {
                        ["wrapped"] = RunMessage(nameof(Commands.Fails), "--kind=wrapped"),
                        ["aggregate"] = RunMessage(nameof(Commands.Fails), "--kind=aggregate"),
                        ["plain"] = RunMessage(nameof(Commands.Fails), "--kind=plain"),
                        ["wrappedType"] = RunException(nameof(Commands.Fails), "--kind=wrapped")?.GetType().Name ?? "none",
                        ["yaml"] = RunYaml("Count: abc\nOn: true\n"),
                        ["yamlBool"] = RunYaml("Count: 1\nOn: maybe\n"),
                        ["yamlGood"] = RunYaml("Count: 3\nOn: true\n")
                    };
                    return new MalformedOutcome(results);
                })
                .TheTest
                .ShouldPass<MalformedOutcome>((because, outcome) =>
                {
                    because.ItsTrue($"an exception wrapping a cause is reported by its own message ({outcome.Results["wrapped"]})", outcome.Results["wrapped"] == "Couldn't reach the server.");
                    because.ItsTrue($"a single-item AggregateException is unwrapped ({outcome.Results["aggregate"]})", outcome.Results["aggregate"] == "only one");
                    because.ItsTrue($"the reflection wrapper is removed ({outcome.Results["plain"]})", outcome.Results["plain"] == "plain");
                    because.ItsTrue($"and the exception reported is the command's own type ({outcome.Results["wrappedType"]})", outcome.Results["wrappedType"] == nameof(IOException));
                    because.ItsTrue($"a bad number in a YAML config names the option, the file and why ({outcome.Results["yaml"]})", outcome.Results["yaml"].StartsWith("--config ", StringComparison.Ordinal) && outcome.Results["yaml"].Contains("typed.yaml", StringComparison.Ordinal) && outcome.Results["yaml"].Contains("'abc'", StringComparison.Ordinal));
                    because.ItsTrue($"so does a bad bool ({outcome.Results["yamlBool"]})", outcome.Results["yamlBool"].Contains("maybe", StringComparison.Ordinal) && outcome.Results["yamlBool"].Contains("TypedConfig", StringComparison.Ordinal));
                    because.ItsTrue($"a good YAML config binds ({outcome.Results["yamlGood"]})", outcome.Results["yamlGood"] == "ran count=3 on=True");
                })
                .SoBeHappy()
                .UnlessItFailed();
        }

        private static Exception? RunException(string methodName, params string[] options)
        {
            string[] arguments = new string[] { "menu", "command" }.Concat(options).ToArray();
            MethodInfo method = typeof(Commands).GetMethod(methodName)!;
            JsonFileBrokeredCommandArgumentProvider provider = new JsonFileBrokeredCommandArgumentProvider(new CommandArgumentParser(), Path.GetTempPath());
            MenuCommandRunner runner = new MenuCommandRunner(new ServiceRegistry(), provider);
            return (runner.Run(new MenuCommand(new MenuItem(new Commands(), method, typeof(Attribute))), arguments) as MenuCommandRunResult)?.MenuItemRunResult?.Exception;
        }

        private static string RunYaml(string yaml)
        {
            string folder = Path.Combine(Path.GetTempPath(), "bam-command-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "typed.yaml");
            File.WriteAllText(path, yaml);
            try
            {
                MethodInfo method = typeof(Commands).GetMethod(nameof(Commands.Configure))!;
                YamlFileBrokeredCommandArgumentProvider provider = new YamlFileBrokeredCommandArgumentProvider(new CommandArgumentParser(), folder);
                MenuCommandRunner runner = new MenuCommandRunner(new ServiceRegistry(), provider);
                IBrokeredCommandRunResult result = runner.Run(new MenuCommand(new MenuItem(new Commands(), method, typeof(Attribute))), new[] { "menu", "command", "--config=" + path });
                return result.Success ? "ran " + Commands.Last : result.Message;
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static string RunMessage(string methodName, params string[] options)
        {
            string[] arguments = new string[] { "menu", "command" }.Concat(options).ToArray();
            MethodInfo method = typeof(Commands).GetMethod(methodName)!;
            JsonFileBrokeredCommandArgumentProvider provider = new JsonFileBrokeredCommandArgumentProvider(new CommandArgumentParser(), Path.GetTempPath());
            MenuCommandRunner runner = new MenuCommandRunner(new ServiceRegistry(), provider);
            IBrokeredCommandRunResult result = runner.Run(new MenuCommand(new MenuItem(new Commands(), method, typeof(Attribute))), arguments);
            return result.Success ? "ran " + Commands.Last : result.Message;
        }

        private static string Refusal(string methodName, params string[] options)
        {
            try
            {
                Bind(methodName, options);
                return "bound";
            }
            catch (InvalidOperationException ex)
            {
                return ex.Message;
            }
        }

        private static object?[] Bind(string methodName, params string[] options)
        {
            string[] arguments = new string[] { "menu", "command" }.Concat(options).ToArray();
            MethodInfo method = typeof(Commands).GetMethod(methodName)!;
            JsonFileBrokeredCommandArgumentProvider provider = new JsonFileBrokeredCommandArgumentProvider(new CommandArgumentParser(), Path.GetTempPath());
            return provider.GetCommandArguments(method, arguments);
        }

        private static string? Value(ParsedCommandArguments parsed, string name) => parsed.Contains(name) ? parsed[name] : null;

        public sealed class OptionsScenario
        {
        }

        public sealed class TypedConfig
        {
            public int Count { get; set; }

            public bool On { get; set; }
        }

        public enum Shade
        {
            Light,
            Dark
        }

        public sealed class Commands
        {
            public void Call(string tool, string? args, string? server)
            {
            }

            public void Tools(string? server)
            {
            }

            public void Typed(int count, bool force, int? limit, string scope = "mcp:read", Shade? shade = Shade.Dark)
            {
            }

            public void Generate(OptionsScenario config)
            {
            }

            public void Bare()
            {
            }

            public static string Last { get; private set; } = string.Empty;

            public void Configure(TypedConfig config)
            {
                Last = $"count={config.Count} on={config.On}";
            }

            public void Fails(string kind)
            {
                throw kind switch
                {
                    "wrapped" => new IOException("Couldn't reach the server.", new HttpRequestException("Received an invalid status line: 'HTTP/9 \u001b]0;owned\u0007 bad'.")),
                    "aggregate" => new AggregateException(new InvalidOperationException("only one")),
                    _ => new InvalidOperationException("plain")
                };
            }

            public void Switches(bool? on, double? amount)
            {
                Last = $"on={on} amount={amount?.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
            }
        }

        private sealed record ParsedOutcome(int Count, string? Tool, string? Server, string? Args, string? Depth, string? Verbose, string? Last);

        private sealed record RequiredOutcome(string Tool, string Count, string Config);

        private sealed record BindOutcome(object?[] Reordered, object?[] None, object?[] Defaults, object?[] Flags, object?[] AllThree, object?[] Shade);

        private sealed record MalformedOutcome(Dictionary<string, string> Results);
    }
}
