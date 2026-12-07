using System;

namespace BitboxUI
{
    /// <summary>
    /// Makes a static method a <see cref="PixelConsole"/> command. Methods with this attribute are found by
    /// reflection the first time the console needs its command list, in every assembly that references
    /// Bitbox UI. Public and private methods both work; instance methods are ignored with a warning.
    ///
    /// Parameters are filled from the typed arguments: <c>string</c>, <c>int</c>, <c>long</c>,
    /// <c>float</c>, <c>double</c>, <c>bool</c> (true/false, on/off, yes/no, 1/0) and enums (by name, any
    /// case). Parameters with default values are optional. A last <c>string[]</c> parameter receives the
    /// remaining arguments. A wrong or missing argument prints the command's usage instead of running it.
    /// A return value is printed.
    /// <code>
    /// [PixelCommand("give", "Add an item to the inventory")]
    /// static string Give(string item, int count = 1) => $"Gave {count} {item}";
    /// </code>
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class PixelCommandAttribute : Attribute
    {
        /// <summary>What the player types (no spaces; matched ignoring case).</summary>
        public string Name { get; }

        /// <summary>One line for <c>help</c>.</summary>
        public string Help { get; }

        public PixelCommandAttribute(string name, string help = "")
        {
            Name = name;
            Help = help ?? "";
        }
    }

    /// <summary>
    /// Throw from a <see cref="PixelConsole"/> command handler to report a problem, such as a bad argument:
    /// the message is printed in the error colour, without the exception type or a stack trace.
    /// </summary>
    public class PixelCommandException : Exception
    {
        public PixelCommandException(string message) : base(message) { }
    }
}
