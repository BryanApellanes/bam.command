namespace Bam.Command
{
    /// <summary>
    /// Parses raw command-line arguments into a structured format. The first argument is the context name,
    /// the second is the command name, and remaining arguments are parsed as --key value or -key value pairs.
    /// </summary>
    public class ParsedCommandArguments : IParsedCommandArguments
    {
        const string ArgumentPrefix = "--";
        const string ShortArgumentPrefix = "-";

        /// <summary>
        /// Initializes a new instance by parsing the specified raw arguments into key-value pairs.
        /// </summary>
        /// <param name="arguments">The raw command-line arguments to parse.</param>
        public ParsedCommandArguments(string[] arguments)
        {
            this.OriginalStrings = arguments;
            this._arguments = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            this.ReadArguments();
        }

        /// <summary>
        /// Gets the context name extracted from the first raw argument.
        /// </summary>
        public string ContextName
        {
            get
            {
                return this.OriginalStrings.Length > 0 ? this.OriginalStrings[0].Trim() : string.Empty;
            }
        }

        /// <summary>
        /// Gets the command name extracted from the second raw argument.
        /// </summary>
        public string CommandName
        {
            get
            {
                return this.OriginalStrings.Length > 1 ? this.OriginalStrings[1].Trim() : string.Empty;
            }
        }


        Dictionary<string, string> _arguments;
        /// <summary>
        /// Gets or sets the value of the argument with the specified name.
        /// </summary>
        /// <param name="name">The argument name (key).</param>
        /// <returns>The argument value.</returns>
        public string this[string name]

        {
            get
            {
                return _arguments[name];
            }
            internal set
            {
                _arguments[name] = value;
            }
        }

        /// <summary>
        /// Gets the names (keys) of all parsed arguments.
        /// </summary>
        public string[] Keys
        {
            get
            {
                return _arguments.Keys.ToArray();
            }
        }

        /// <summary>
        /// Gets the number of parsed key-value argument pairs.
        /// </summary>
        public int Length
        {
            get
            {
                return _arguments.Count;
            }
        }

        /// <summary>
        /// Gets the original raw argument strings that were parsed.
        /// </summary>
        public string[] OriginalStrings
        {
            get;
            private set;
        }

        /// <summary>
        /// Determines whether the specified argument name is present in the parsed arguments.
        /// </summary>
        /// <param name="argumentToLookFor">The argument name to search for.</param>
        /// <returns>True if the argument is present; otherwise false.</returns>
        private readonly List<string> _strays = new List<string>();
        private readonly List<string> _flags = new List<string>();
        private readonly List<string> _repeated = new List<string>();

        /// <inheritdoc />
        public string[] Strays => _strays.ToArray();

        /// <inheritdoc />
        public string[] Flags => _flags.ToArray();

        /// <inheritdoc />
        public string[] Repeated => _repeated.ToArray();

        private void Set(string key, string value, bool flag)
        {
            if (this._arguments.ContainsKey(key) && !_repeated.Contains(key, StringComparer.OrdinalIgnoreCase))
            {
                _repeated.Add(key);
            }

            _flags.RemoveAll(name => string.Equals(name, key, StringComparison.OrdinalIgnoreCase));
            if (flag)
            {
                _flags.Add(key);
            }

            this._arguments[key] = value;
        }

        public bool Contains(string argumentToLookFor)
        {
            return _arguments.ContainsKey(argumentToLookFor);
        }

        private void ReadArguments()
        {
            if (this.OriginalStrings == null || this.OriginalStrings.Length < 2)
            {
                return;
            }

            // Reads --name value, --name=value, -name value and -name=value.  A name with no value after it (the last
            // argument, or one followed by another name) is a flag and reads "True" (bam.command#12).
            for(int i = 2; i  < this.OriginalStrings.Length; i++)
            {
                string arg = this.OriginalStrings[i];
                string key = string.Empty;
                if (arg.StartsWith(ArgumentPrefix))
                {
                    key = arg.Substring(ArgumentPrefix.Length);
                }

                if(string.IsNullOrEmpty(key) && arg.StartsWith(ShortArgumentPrefix))
                {
                    key = arg.Substring(ShortArgumentPrefix.Length);
                }

                if (string.IsNullOrEmpty(key) || !IsName(arg))
                {
                    // Not an option and not an option's value: a word whose --name was forgotten.
                    _strays.Add(arg);
                    continue;
                }

                int equals = key.IndexOf('=');
                if (equals > 0)
                {
                    Set(key.Substring(0, equals), key.Substring(equals + 1), false);
                    continue;
                }

                int valIndex = i + 1;
                if (valIndex < this.OriginalStrings.Length && !IsName(this.OriginalStrings[valIndex]))
                {
                    Set(key, this.OriginalStrings[valIndex], false);
                    i++;
                }
                else
                {
                    Set(key, "True", true);
                }
            }
        }

        // A name starts with - or --; a negative number such as -5 is a value.
        private static bool IsName(string argument)
        {
            return argument.StartsWith(ShortArgumentPrefix) && argument.Length > 1 && !char.IsDigit(argument[1]) && argument[1] != '.';
        }
    }
}
