using Bam.Logging;
using System.Reflection;

namespace Bam.Command
{
    /// <summary>
    /// Abstract base class for argument providers that resolve command method arguments from files
    /// on disk, deserializing file content into the appropriate parameter types.
    /// </summary>
    public abstract class FileBrokeredCommandArgumentProvider : Loggable, IBrokeredCommandArgumentProvider
    {
        /// <summary>
        /// Initializes a new instance of <see cref="FileBrokeredCommandArgumentProvider"/> with the specified argument parser and file directory.
        /// </summary>
        /// <param name="commandArgumentParser">The parser used to parse raw command-line arguments.</param>
        /// <param name="fileDirectoryPath">The directory path where argument files are located.</param>
        public FileBrokeredCommandArgumentProvider(ICommandArgumentParser commandArgumentParser, string fileDirectoryPath)
        {
            this.CommandArgumentParser = commandArgumentParser;
            this.FileDirectoryPath = fileDirectoryPath;
        }

        /// <summary>
        /// Gets the command argument parser used to parse raw arguments.
        /// </summary>
        public ICommandArgumentParser CommandArgumentParser { get; private set; }

        /// <summary>
        /// Gets or sets the directory path where argument files are located.
        /// </summary>
        public string FileDirectoryPath { get; set; }

        /// <summary>
        /// Gets the file extension (e.g., ".json", ".yaml") used to locate argument files.
        /// </summary>
        public abstract string FileExtension { get; }

        /// <summary>
        /// Resolves command arguments for the specified method: each parameter takes the option of the same name
        /// (case-insensitive), whatever order the options were typed in.  A parameter whose option wasn't given gets its
        /// declared default, null when it's declared nullable (<c>T?</c>, <c>string?</c>), or false for a bool; any other
        /// left-out parameter is required.  Numbers and strings are
        /// converted directly; other types are read from the file the option names.
        /// </summary>
        /// <param name="methodInfo">The method whose parameters define the expected argument types.</param>
        /// <param name="arguments">The raw command-line arguments to resolve.</param>
        /// <returns>An array with one value for each of the method's parameters.</returns>
        /// <exception cref="InvalidOperationException">An option names no parameter of the method, or a required one
        /// (no declared default, not nullable, not a bool flag) was left out.</exception>
        public object?[] GetCommandArguments(MethodInfo methodInfo, string[] arguments)
        {
            Args.ThrowIfNull(methodInfo, nameof(methodInfo));
            Args.ThrowIfNull(arguments, nameof(arguments));

            IParsedCommandArguments parsedCommandArguments = CommandArgumentParser.ParseCommandArguments(arguments);
            ParameterInfo[] parameters = methodInfo.GetParameters();
            string[] givenKeys = parsedCommandArguments?.Keys ?? Array.Empty<string>();
            string[] strays = parsedCommandArguments?.Strays ?? Array.Empty<string>();
            if (strays.Length > 0)
            {
                throw new InvalidOperationException($"{methodInfo.Name} was given {string.Join(" ", strays.Select(word => "\"" + Printable(word) + "\""))}, which isn't an option. Name each value, such as --name=value.");
            }

            string[] unknown = givenKeys
                .Where(key => !parameters.Any(parameter => string.Equals(parameter.Name, key, StringComparison.OrdinalIgnoreCase)))
                .ToArray();
            if (unknown.Length > 0)
            {
                string expected = parameters.Length == 0 ? "it takes no options" : "it takes " + string.Join(", ", parameters.Select(parameter => "--" + parameter.Name));
                throw new InvalidOperationException($"{methodInfo.Name} has no option {string.Join(", ", unknown.Select(key => "--" + key))}; {expected}.");
            }

            string[] repeated = parsedCommandArguments?.Repeated ?? Array.Empty<string>();
            if (repeated.Length > 0)
            {
                throw new InvalidOperationException($"{methodInfo.Name} was given {string.Join(", ", repeated.Select(key => "--" + key))} more than once.");
            }

            string[] flags = parsedCommandArguments?.Flags ?? Array.Empty<string>();
            string[] needValues = parameters
                .Where(parameter => parameter.ParameterType != typeof(bool) && parameter.ParameterType != typeof(bool?)
                    && flags.Any(flag => string.Equals(flag, parameter.Name, StringComparison.OrdinalIgnoreCase)))
                .Select(parameter => "--" + parameter.Name)
                .ToArray();
            if (needValues.Length > 0)
            {
                throw new InvalidOperationException($"{methodInfo.Name}: {string.Join(", ", needValues)} {(needValues.Length == 1 ? "needs a value" : "need values")}, such as {needValues[0]}=value.");
            }

            object?[] results = new object?[parameters.Length];
            List<string> required = new List<string>();
            for (int index = 0; index < parameters.Length; index++)
            {
                ParameterInfo parameter = parameters[index];
                string? key = givenKeys.FirstOrDefault(candidate => string.Equals(candidate, parameter.Name, StringComparison.OrdinalIgnoreCase));
                if (key == null || parsedCommandArguments == null)
                {
                    if (TryGetLeftOutValue(parameter, out object? value))
                    {
                        results[index] = value;
                    }
                    else
                    {
                        required.Add("--" + parameter.Name);
                    }
                }
                else
                {
                    results[index] = Convert(methodInfo, parameter, parsedCommandArguments, key);
                }
            }

            if (required.Count > 0)
            {
                throw new InvalidOperationException($"{methodInfo.Name} needs {string.Join(", ", required)}.");
            }

            return results;
        }

        private object? Convert(MethodInfo methodInfo, ParameterInfo parameter, IParsedCommandArguments parsed, string key)
        {
            Type type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
            string value = parsed[key];
            try
            {
                if (type == typeof(float) || type == typeof(double) || type == typeof(decimal))
                {
                    // No thousands separators: --amount=1,5 is refused, not read as 15.
                    System.Globalization.NumberStyles styles = System.Globalization.NumberStyles.Float;
                    System.Globalization.CultureInfo invariant = System.Globalization.CultureInfo.InvariantCulture;
                    if (type == typeof(decimal))
                    {
                        return decimal.Parse(value, styles, invariant);
                    }

                    double number = double.Parse(value, styles, invariant);
                    return type == typeof(float) ? (object)(float)number : number;
                }

                if (type.IsNumberType())
                {
                    return System.Convert.ChangeType(value, type, System.Globalization.CultureInfo.InvariantCulture);
                }

                if (type == typeof(string))
                {
                    return value;
                }

                if (type == typeof(bool))
                {
                    return bool.Parse(value);
                }

                if (type.IsEnum)
                {
                    object parsedEnum = Enum.Parse(type, value, true);
                    if (!Enum.IsDefined(type, parsedEnum))
                    {
                        throw new FormatException($"it must be one of {string.Join(", ", Enum.GetNames(type))}");
                    }

                    return parsedEnum;
                }
            }
            catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is ArgumentException)
            {
                throw new InvalidOperationException($"{methodInfo.Name}: --{parameter.Name} \"{Printable(value)}\" isn't a {type.Name}: {ex.Message}", ex);
            }

            return GetMethodArgument(parsed, key, parameter);
        }

        private static string Printable(string text)
        {
            return new string(text.Where(c => !char.IsControl(c)).Take(200).ToArray());
        }

        // A left-out option is optional only when the signature says so: a declared default, a nullable type
        // (T? or string?), or a bool flag (false).  Anything else is required.  The twin of this rule is
        // bam.console's CommandLineArgumentsConsoleMethodParameterProvider; keep the two alike.
        private static bool TryGetLeftOutValue(ParameterInfo parameter, out object? value)
        {
            Type type = parameter.ParameterType;
            Type? underlying = Nullable.GetUnderlyingType(type);
            if (parameter.HasDefaultValue)
            {
                value = parameter.DefaultValue;
                Type target = underlying ?? type;
                if (value != null && target.IsEnum && !target.IsInstanceOfType(value))
                {
                    // A nullable enum's declared default comes back as its underlying number.
                    value = Enum.ToObject(target, value);
                }

                return true;
            }

            value = null;
            if (underlying != null)
            {
                return true;
            }

            if (type == typeof(bool))
            {
                value = false;
                return true;
            }

            return !type.IsValueType && new NullabilityInfoContext().Create(parameter).WriteState == NullabilityState.Nullable;
        }

        /// <summary>
        /// Resolves method arguments by looking up files named after each parameter and deserializing their content.
        /// </summary>
        /// <param name="methodInfo">The method whose parameters define the expected argument types.</param>
        /// <returns>An array of deserialized argument values.</returns>
        public object?[] GetMethodArguments(MethodInfo methodInfo)
        {
            ParameterInfo[] parameters = methodInfo.GetParameters();
            object?[] results = new object?[parameters.Length];
            int index = 0;
            foreach(ParameterInfo parameter in parameters)
            {
                FileInfo file = this.GetFile(parameter, parameter.Name!);
                results[index] = this.DeserializeFileContent(file, parameter.ParameterType);

                index++;
            }

            return results;            
        }

        /// <summary>
        /// Determines whether a file exists for the specified parameter and argument combination.
        /// </summary>
        /// <param name="parameter">The parameter whose type determines the expected file.</param>
        /// <param name="argument">The argument value used to locate the file.</param>
        /// <returns>True if a matching file exists; otherwise false.</returns>
        public bool FileExistsFor(ParameterInfo parameter, string argument)
        {
            try
            {
                FileInfo fileInfo = this.GetFile(parameter, argument);
                return fileInfo.Exists;
            }
            catch (FileNotFoundException fnfe)
            {
                Error(fnfe.Message);

                return false;
            }
        }

        protected FileInfo GetFile(ParameterInfo parameter, string argument)
        {
            FileInfo file = new FileInfo(Path.Combine(FileDirectoryPath, argument));
            if (!file.Exists)
            {
                file = new FileInfo(Path.Combine(FileDirectoryPath, $"{argument}.{this.FileExtension}"));
                if (!file.Exists)
                {
                    throw new FileNotFoundException($"File doesn't exist for the specified parameter and argument (parameter={parameter.Name}) (argument={argument}): {file.FullName}");
                }
            }
            return file;
        }

        /// <summary>
        /// When overridden in a derived class, deserializes the content of the specified file into an object of the given type.
        /// </summary>
        /// <param name="file">The file to deserialize.</param>
        /// <param name="type">The target type to deserialize into.</param>
        /// <returns>The deserialized object, or null if deserialization fails.</returns>
        public abstract object? DeserializeFileContent(FileInfo file, Type type);

        private object? GetMethodArgument(IParsedCommandArguments parsedCommandArguments, string key, ParameterInfo parameter)
        {
            FileInfo file = this.GetFile(parameter, parsedCommandArguments[key]);
            try
            {
                return this.DeserializeFileContent(file, parameter.ParameterType);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A deserializer's own message can be as bare as "Exception during deserialization", with the reason inside;
                // name the option and the file, and carry the reason along.
                string reason = ex.InnerException is null ? ex.Message : $"{ex.Message}: {ex.GetBaseException().Message}";
                throw new InvalidOperationException($"--{parameter.Name} {Printable(file.FullName)} couldn't be read as a {parameter.ParameterType.Name}: {Printable(reason)}", ex);
            }
        }
    }
}
