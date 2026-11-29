namespace BlueDotBrigade.Analyzers.Dsl;

using System;
using System.Collections.Generic;

/// <summary>
/// Validates identifiers against terminology rules to ensure blocked terms are not used.
/// </summary>
/// <remarks>
/// A blocked term matches only a whole word of the identifier, or a run of whole words,
/// as <see cref="IdentifierTokenizer"/> splits it: <c>TSV</c> matches <c>TSVReader</c> but not <c>OBTSVS</c>,
/// and <c>MetaData</c> matches <c>Meta</c> + <c>Data</c> in <c>RecordMetaDataStore</c>.
/// Matching is case-sensitive or case-insensitive, as the rule says. A blocked term that starts
/// the preferred term at the same position is not reported (e.g., "Customer" containing "Cust").
/// </remarks>
public sealed class TerminologyValidator
{
    private readonly List<TerminologyRule> _rules;

    /// <summary>
    /// Initializes a new instance of the <see cref="TerminologyValidator"/> class.
    /// </summary>
    /// <param name="rules">The list of terminology rules to validate against.</param>
    public TerminologyValidator(List<TerminologyRule> rules)
    {
        _rules = rules ?? new List<TerminologyRule>();
    }

    /// <summary>
    /// Validates an identifier against all configured terminology rules.
    /// </summary>
    /// <param name="identifierName">The identifier name to validate.</param>
    /// <returns>The violated <see cref="TerminologyRule"/> if a blocked term is found; otherwise, <c>null</c>.</returns>
    public TerminologyRule GetViolation(string identifierName)
    {
        if (string.IsNullOrEmpty(identifierName) || _rules.Count == 0)
        {
            return null;
        }

        var words = IdentifierTokenizer.Split(identifierName);

        foreach (var rule in _rules)
        {
            if (string.IsNullOrEmpty(rule.Blocked))
            {
                continue;
            }

            var comparison = rule.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

            // Fast-path: if the identifier is exactly the preferred term, do not report
            if (!string.IsNullOrEmpty(rule.Preferred) && string.Equals(identifierName, rule.Preferred, comparison))
            {
                continue;
            }

            foreach (var word in words)
            {
                var start = word.Start;

                if (!IsWholeWordsAt(identifierName, words, start, rule.Blocked, comparison))
                {
                    continue;
                }

                // If this blocked occurrence starts the preferred term at the same position,
                // treat it as allowed (e.g., blocking "Meta" allows the "Meta" in "MetaDataStore" when "MetaData" is preferred)
                if (!string.IsNullOrEmpty(rule.Preferred)
                    && IsWholeWordsAt(identifierName, words, start, rule.Preferred, comparison))
                {
                    continue;
                }

                return rule;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether <paramref name="term"/> appears at <paramref name="start"/>, which starts a word, and ends where a word ends.
    /// </summary>
    private static bool IsWholeWordsAt(
        string identifier,
        List<(int Start, int Length)> words,
        int start,
        string term,
        StringComparison comparison)
        => EndsAtWordEnd(words, start + term.Length) && IsAt(identifier, start, term, comparison);

    private static bool EndsAtWordEnd(List<(int Start, int Length)> words, int end)
    {
        foreach (var word in words)
        {
            if (word.Start + word.Length == end)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAt(string identifier, int start, string term, StringComparison comparison)
        => start + term.Length <= identifier.Length
           && string.Compare(identifier, start, term, 0, term.Length, comparison) == 0;
}
