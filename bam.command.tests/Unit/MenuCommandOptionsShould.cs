using System.Reflection;
using Bam.Command;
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
                    object?[] none = Bind(nameof(Commands.Tools));
                    object?[] defaults = Bind(nameof(Commands.Typed), "--count=3");
                    object?[] flags = Bind(nameof(Commands.Typed), "--count", "7", "--force", "--limit=2");
                    return new BindOutcome(reordered, none, defaults, flags);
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
        }

        private sealed record ParsedOutcome(int Count, string? Tool, string? Server, string? Args, string? Depth, string? Verbose, string? Last);

        private sealed record RequiredOutcome(string Tool, string Count, string Config);

        private sealed record BindOutcome(object?[] Reordered, object?[] None, object?[] Defaults, object?[] Flags);
    }
}
