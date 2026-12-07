using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using UnityEngine;

namespace BitboxUI
{
    // The command registry: static, so commands can be registered before (or without) any console.
    public partial class PixelConsole
    {
        sealed class Command
        {
            public string Name, Help, Usage;
            public Func<string[], string> Run;
        }

        static readonly Dictionary<string, Command> s_commands = new Dictionary<string, Command>(StringComparer.OrdinalIgnoreCase);
        static readonly List<string> s_names = new List<string>();
        static bool s_namesDirty = true;
        static bool s_commandsReady;

        /// <summary>
        /// Add a command (or replace the one with the same name). <paramref name="handler"/> gets the arguments
        /// after the name (quotes removed) and returns text to print, or null for none.
        /// </summary>
        /// <param name="name">What the player types: no spaces or quotes; matched ignoring case.</param>
        /// <param name="help">One line for <c>help</c>, e.g. "Add slimes: spawn [count]".</param>
        public static void Register(string name, string help, Func<string[], string> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            Add(new Command { Name = CheckName(name), Help = help ?? "", Run = handler });
        }

        /// <summary>Add a command that prints nothing itself (it can call <see cref="Current"/>'s Print methods).</summary>
        public static void Register(string name, string help, Action<string[]> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            Add(new Command { Name = CheckName(name), Help = help ?? "", Run = args => { handler(args); return null; } });
        }

        /// <summary>Remove a command. Returns false if there was none by that name.</summary>
        public static bool Unregister(string name)
        {
            EnsureCommands();
            if (string.IsNullOrEmpty(name) || !s_commands.Remove(name)) return false;
            s_namesDirty = true;
            return true;
        }

        /// <summary>True if a command called <paramref name="name"/> exists (ignoring case).</summary>
        public static bool HasCommand(string name)
        {
            EnsureCommands();
            return !string.IsNullOrEmpty(name) && s_commands.ContainsKey(name);
        }

        /// <summary>All command names, sorted.</summary>
        public static IReadOnlyList<string> CommandNames
        {
            get
            {
                EnsureCommands();
                if (s_namesDirty)
                {
                    s_names.Clear();
                    foreach (var c in s_commands.Values) s_names.Add(c.Name);
                    s_names.Sort(StringComparer.OrdinalIgnoreCase);
                    s_namesDirty = false;
                }
                return s_names;
            }
        }

        /// <summary>A command's help line, or null if there's no such command.</summary>
        public static string GetHelp(string name)
        {
            EnsureCommands();
            return !string.IsNullOrEmpty(name) && s_commands.TryGetValue(name, out var c) ? c.Help : null;
        }

        /// <summary>
        /// Split a command line into words. Spaces separate words; double quotes group words with spaces
        /// (<c>say "hello there"</c> gives "say", "hello there"), and inside quotes <c>\"</c> is a quote and
        /// <c>\\</c> a backslash.
        /// </summary>
        public static string[] ParseArguments(string line)
        {
            if (string.IsNullOrEmpty(line)) return Array.Empty<string>();
            var list = new List<string>();
            var sb = new StringBuilder();
            bool inWord = false, inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c == '\\' && i + 1 < line.Length && (line[i + 1] == '"' || line[i + 1] == '\\')) sb.Append(line[++i]);
                    else if (c == '"') inQuotes = false;
                    else sb.Append(c);
                }
                else if (c == '"') { inQuotes = true; inWord = true; }
                else if (char.IsWhiteSpace(c))
                {
                    if (!inWord) continue;
                    list.Add(sb.ToString());
                    sb.Clear();
                    inWord = false;
                }
                else { sb.Append(c); inWord = true; }
            }
            if (inWord) list.Add(sb.ToString());
            return list.ToArray();
        }

        // ------------------------------------------------------------------ registry internals

        static string CheckName(string name)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A command needs a name.", nameof(name));
            foreach (char c in name)
                if (char.IsWhiteSpace(c) || c == '"')
                    throw new ArgumentException($"Command name '{name}' can't contain spaces or quotes.", nameof(name));
            return name;
        }

        static void Add(Command command)
        {
            EnsureCommands();
            s_commands[command.Name] = command;
            s_namesDirty = true;
        }

        /// <summary>Built-in commands first, then [PixelCommand] methods; later registrations replace them.</summary>
        static void EnsureCommands()
        {
            if (s_commandsReady) return;
            s_commandsReady = true;
            AddBuiltIns();
            ScanAttributes();
        }

        static void AddBuiltIns()
        {
            s_commands["help"] = new Command
            {
                Name = "help", Help = "List the commands, or explain one: help [command]", Usage = "help [command]",
                Run = HelpCommand,
            };
            s_commands["clear"] = new Command
            {
                Name = "clear", Help = "Clear the console (also Ctrl+L)", Usage = "clear",
                Run = args => { Current?.Clear(); return null; },
            };
            s_commands["echo"] = new Command
            {
                Name = "echo", Help = "Print the text: echo <text>", Usage = "echo [text...]",
                Run = args => string.Join(" ", args),
            };
            s_namesDirty = true;
        }

        static string HelpCommand(string[] args)
        {
            var console = Current;
            if (args.Length > 0)
            {
                if (!s_commands.TryGetValue(args[0], out var c))
                    throw new PixelCommandException($"There's no command '{args[0]}'. Type help for a list.");
                if (!console) return c.Help;
                console.PrintRich(Colored(Escape(c.Usage ?? c.Name), console.echoColor));
                if (!string.IsNullOrEmpty(c.Help)) console.Print("  " + c.Help);
                return null;
            }

            if (!console) return string.Join(", ", CommandNames);
            console.Print("Commands:", console.hintColor);
            foreach (string name in CommandNames)
            {
                var c = s_commands[name];
                string line = "  " + Colored(Escape(c.Name), console.echoColor);
                if (!string.IsNullOrEmpty(c.Help)) line += "  " + Escape(c.Help);
                console.PrintRich(line);
            }
            return null;
        }

        /// <summary>Find [PixelCommand] methods in Bitbox UI and every assembly that references it.</summary>
        static void ScanAttributes()
        {
#if UNITY_EDITOR
            // The Editor indexes attributes already; this also avoids AppDomain.GetAssemblies(), which can
            // return assemblies from before a domain reload.
            foreach (MethodInfo m in UnityEditor.TypeCache.GetMethodsWithAttribute<PixelCommandAttribute>())
                AddFromMethod(m);
#else
            Assembly own = typeof(PixelConsole).Assembly;
            string ownName = own.GetName().Name;
#pragma warning disable UAC0005 // no domain reloads in a player, so every loaded assembly is current
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
#pragma warning restore UAC0005
            foreach (Assembly asm in assemblies)
            {
                if (asm.IsDynamic || (asm != own && !References(asm, ownName))) continue;
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                foreach (Type type in types)
                {
                    if (type == null) continue;
                    const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static |
                                               BindingFlags.Instance | BindingFlags.DeclaredOnly;
                    MethodInfo[] methods;
                    try { methods = type.GetMethods(flags); }
                    catch (Exception) { continue; }
                    foreach (MethodInfo m in methods) AddFromMethod(m);
                }
            }
#endif
            s_namesDirty = true;
        }

        static void AddFromMethod(MethodInfo m)
        {
            var attr = m.GetCustomAttribute<PixelCommandAttribute>(false);
            if (attr == null) return;
            var command = FromMethod(m, attr);
            if (command != null) s_commands[command.Name] = command;
        }

        static bool References(Assembly asm, string name)
        {
            try
            {
                foreach (var r in asm.GetReferencedAssemblies())
                    if (r.Name == name) return true;
            }
            catch (Exception) { }
            return false;
        }

        static Command FromMethod(MethodInfo m, PixelCommandAttribute attr)
        {
            string where = $"{m.DeclaringType?.FullName}.{m.Name}";
            if (string.IsNullOrEmpty(attr.Name) || attr.Name.IndexOf(' ') >= 0 || attr.Name.IndexOf('"') >= 0)
            {
                Debug.LogWarning($"[Bitbox UI] [PixelCommand] on {where} needs a name without spaces or quotes.");
                return null;
            }
            if (!m.IsStatic)
            {
                Debug.LogWarning($"[Bitbox UI] [PixelCommand(\"{attr.Name}\")] on {where} is ignored: it must be static. " +
                                 "For an instance method, call PixelConsole.Register in OnEnable instead.");
                return null;
            }
            if (m.ContainsGenericParameters)
            {
                Debug.LogWarning($"[Bitbox UI] [PixelCommand(\"{attr.Name}\")] on {where} is ignored: generic methods aren't supported.");
                return null;
            }

            ParameterInfo[] ps = m.GetParameters();
            var usage = new StringBuilder(attr.Name);
            for (int i = 0; i < ps.Length; i++)
            {
                Type t = ps[i].ParameterType;
                bool rest = i == ps.Length - 1 && t == typeof(string[]);
                if (!rest && !Supported(t))
                {
                    Debug.LogWarning($"[Bitbox UI] [PixelCommand(\"{attr.Name}\")] on {where} is ignored: parameter " +
                                     $"'{ps[i].Name}' is a {t.Name}. Use string, int, long, float, double, bool, an enum, " +
                                     "or a last string[] for the remaining words.");
                    return null;
                }
                usage.Append(rest ? $" [{ps[i].Name}...]" : ps[i].IsOptional ? $" [{ps[i].Name}]" : $" <{ps[i].Name}>");
            }

            string usageText = usage.ToString();
            return new Command
            {
                Name = attr.Name, Help = attr.Help, Usage = usageText,
                Run = args => Invoke(m, ps, args, usageText),
            };
        }

        static bool Supported(Type t) =>
            t == typeof(string) || t == typeof(int) || t == typeof(long) || t == typeof(float) ||
            t == typeof(double) || t == typeof(bool) || t.IsEnum;

        static string Invoke(MethodInfo m, ParameterInfo[] ps, string[] args, string usage)
        {
            var values = new object[ps.Length];
            int a = 0;
            for (int i = 0; i < ps.Length; i++)
            {
                ParameterInfo p = ps[i];
                Type t = p.ParameterType;
                if (i == ps.Length - 1 && t == typeof(string[]))
                {
                    var rest = new string[Math.Max(0, args.Length - a)];
                    Array.Copy(args, a, rest, 0, rest.Length);
                    values[i] = rest;
                    a = args.Length;
                }
                else if (a < args.Length) values[i] = ParseValue(args[a++], t, p.Name, usage);
                else if (p.IsOptional) values[i] = DefaultOf(p);
                else throw new PixelCommandException("Usage: " + usage);
            }
            if (a < args.Length) throw new PixelCommandException("Too many arguments. Usage: " + usage);

            object result;
            try { result = m.Invoke(null, values); }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
            if (m.ReturnType == typeof(void) || result == null) return null;
            if (result is bool b) return b ? "true" : "false";
            return Convert.ToString(result, CultureInfo.InvariantCulture);
        }

        static object DefaultOf(ParameterInfo p)
        {
            Type t = p.ParameterType;
            if (!p.HasDefaultValue || p.DefaultValue == null || p.DefaultValue == DBNull.Value)
                return t.IsValueType ? Activator.CreateInstance(t) : null;
            // Some runtimes report an enum default as its underlying integer.
            return t.IsEnum && !t.IsInstanceOfType(p.DefaultValue) ? Enum.ToObject(t, p.DefaultValue) : p.DefaultValue;
        }

        static object ParseValue(string s, Type t, string name, string usage)
        {
            var inv = CultureInfo.InvariantCulture;
            try
            {
                if (t == typeof(string)) return s;
                if (t == typeof(int)) return int.Parse(s, NumberStyles.Integer, inv);
                if (t == typeof(long)) return long.Parse(s, NumberStyles.Integer, inv);
                if (t == typeof(float)) return float.Parse(s, NumberStyles.Float, inv);
                if (t == typeof(double)) return double.Parse(s, NumberStyles.Float, inv);
                if (t == typeof(bool))
                {
                    switch (s.ToLowerInvariant())
                    {
                        case "true": case "on": case "yes": case "1": return true;
                        case "false": case "off": case "no": case "0": return false;
                    }
                    throw new FormatException();
                }
                if (t.IsEnum)
                {
                    string[] names = Enum.GetNames(t);
                    foreach (string n in names)
                        if (string.Equals(n, s, StringComparison.OrdinalIgnoreCase)) return Enum.Parse(t, n);
                    throw new PixelCommandException(
                        $"{name}: '{s}' isn't one of: {string.Join(", ", names).ToLowerInvariant()}.\nUsage: {usage}");
                }
            }
            catch (FormatException)
            {
                throw new PixelCommandException($"{name}: '{s}' isn't {Describe(t)}.\nUsage: {usage}");
            }
            catch (OverflowException)
            {
                throw new PixelCommandException($"{name}: '{s}' is out of range.\nUsage: {usage}");
            }
            throw new PixelCommandException($"{name}: unsupported type {t.Name}.");
        }

        static string Describe(Type t) =>
            t == typeof(int) || t == typeof(long) ? "a whole number" :
            t == typeof(float) || t == typeof(double) ? "a number" :
            t == typeof(bool) ? "true or false" : "valid";

        /// <summary>The command name closest to <paramref name="typed"/> (at most 2 edits away), or null.</summary>
        static string ClosestName(string typed)
        {
            string best = null;
            int bestDistance = 3;
            string a = typed.ToLowerInvariant();
            foreach (string name in CommandNames)
            {
                int d = EditDistance(a, name.ToLowerInvariant(), bestDistance);
                if (d < bestDistance) { bestDistance = d; best = name; }
            }
            return best;
        }

        /// <summary>Levenshtein distance, giving up (returning <paramref name="limit"/>) once it reaches it.</summary>
        static int EditDistance(string a, string b, int limit)
        {
            if (Math.Abs(a.Length - b.Length) >= limit) return limit;
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                int rowMin = cur[0];
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                    rowMin = Math.Min(rowMin, cur[j]);
                }
                if (rowMin >= limit) return limit;
                (prev, cur) = (cur, prev);
            }
            return Math.Min(prev[b.Length], limit);
        }

        static void ResetCommands()
        {
            s_commands.Clear();
            s_names.Clear();
            s_namesDirty = true;
            s_commandsReady = false;
        }
    }
}
