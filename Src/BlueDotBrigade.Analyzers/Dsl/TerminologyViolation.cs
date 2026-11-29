namespace BlueDotBrigade.Analyzers.Dsl;

/// <summary>
/// A blocked term found in an identifier, and the term to use instead.
/// </summary>
public sealed class TerminologyViolation
{
    /// <summary>
    /// Gets the rule the identifier breaks.
    /// </summary>
    public TerminologyRule Rule { get; }

    /// <summary>
    /// Gets the blocked term as it is written in the identifier, for example <c>metaData</c> for the blocked term <c>MetaData</c>.
    /// </summary>
    public string Blocked { get; }

    /// <summary>
    /// Gets the term to use instead, with the first letter in the identifier's case: <c>metadata</c> for <c>metaData</c>.
    /// <c>null</c> when the rule has no preferred term.
    /// </summary>
    public string Preferred { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="TerminologyViolation"/> class.
    /// </summary>
    public TerminologyViolation(TerminologyRule rule, string blocked, string preferred)
    {
        Rule = rule;
        Blocked = blocked;
        Preferred = preferred;
    }
}
