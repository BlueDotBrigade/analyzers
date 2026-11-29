namespace BlueDotBrigade.Analyzers.Dsl;

using System;

/// <summary>
/// Represents a DSL parsing error with optional line and position information.
/// </summary>
public sealed class DslParseException : Exception
{
    public DslParseException(string message, int? lineNumber = null, int? linePosition = null)
        : base(message)
    {
        LineNumber = lineNumber;
        LinePosition = linePosition;
    }

    public int? LineNumber { get; }

    public int? LinePosition { get; }
}
