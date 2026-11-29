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
/// A case-sensitive term also matches its camel-case form, where only the first letter's case differs:
/// <c>MetaData</c> matches <c>metaData</c>, but not <c>Metadata</c>. A blocked term that starts
/// the preferred term at the same position is not reported (e.g., "Customer" containing "Cust").
/// </remarks>
public sealed class TerminologyValidator
{
    private enum Matching
    {
        IgnoreCase,

        /// <summary>Case-sensitive, except for the first letter.</summary>
        CamelCase,

        /// <summary>Case-sensitive, for a rule whose terms differ only in the first letter's case, such as <c>IOS</c> → <c>iOS</c>.</summary>
        Exact,
    }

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
        => FindViolation(identifierName)?.Rule;

    /// <summary>
    /// Finds the first blocked term in an identifier.
    /// </summary>
    /// <param name="identifierName">The identifier name to validate.</param>
    /// <returns>The blocked term as written in the identifier, and the term to use instead; otherwise, <c>null</c>.</returns>
    public TerminologyViolation FindViolation(string identifierName)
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

            var matching = GetMatching(rule);

            // Fast-path: if the identifier is exactly the preferred term, do not report
            if (!string.IsNullOrEmpty(rule.Preferred)
                && identifierName.Length == rule.Preferred.Length
                && IsAt(identifierName, 0, rule.Preferred, matching))
            {
                continue;
            }

            foreach (var word in words)
            {
                var start = word.Start;

                if (!IsWholeWordsAt(identifierName, words, start, rule.Blocked, matching))
                {
                    continue;
                }

                // If this blocked occurrence starts the preferred term at the same position,
                // treat it as allowed (e.g., blocking "Meta" allows the "Meta" in "MetaDataStore" when "MetaData" is preferred)
                if (!string.IsNullOrEmpty(rule.Preferred)
                    && (IsWholeWordsAt(identifierName, words, start, rule.Preferred, matching)
                        || IsCamelCaseAcronymAt(identifierName, words, start, rule.Preferred)))
                {
                    continue;
                }

                return new TerminologyViolation(
                    rule,
                    identifierName.Substring(start, rule.Blocked.Length),
                    GetSuggestion(identifierName[start], rule));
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
        Matching matching)
        => IsAt(identifier, start, term, matching) && EndsAtWordEnd(words, start + term.Length);

    /// <summary>
    /// Whether the identifier has the camel-case form of an acronym at <paramref name="start"/>,
    /// such as <c>http</c> for <c>HTTP</c> in <c>httpClient</c>. .NET writes the whole acronym in lower case there.
    /// </summary>
    private static bool IsCamelCaseAcronymAt(
        string identifier,
        List<(int Start, int Length)> words,
        int start,
        string preferred)
    {
        return IsAcronym(preferred)
            && EndsAtWordEnd(words, start + preferred.Length)
            && string.CompareOrdinal(identifier, start, preferred.ToLowerInvariant(), 0, preferred.Length) == 0;
    }

    /// <summary>
    /// Whether <paramref name="term"/> is an acronym: two or more characters, with capitals and no lower-case letters,
    /// such as <c>HTTP</c> or <c>UTF8</c>.
    /// </summary>
    private static bool IsAcronym(string term)
    {
        if (term.Length < 2)
        {
            return false;
        }

        var hasCapital = false;
        foreach (var c in term)
        {
            if (char.IsLower(c))
            {
                return false;
            }

            hasCapital |= char.IsUpper(c);
        }

        return hasCapital;
    }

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

    /// <summary>
    /// Whether <paramref name="term"/> appears at <paramref name="start"/>. A case-sensitive term
    /// also matches its camel-case form, where the case of its first letter differs, unless the
    /// rule needs <see cref="Matching.Exact"/>.
    /// </summary>
    private static bool IsAt(string identifier, int start, string term, Matching matching)
    {
        if (start + term.Length > identifier.Length)
        {
            return false;
        }

        if (matching == Matching.IgnoreCase)
        {
            return string.Compare(identifier, start, term, 0, term.Length, StringComparison.OrdinalIgnoreCase) == 0;
        }

        if (matching == Matching.Exact)
        {
            return string.CompareOrdinal(identifier, start, term, 0, term.Length) == 0;
        }

        return char.ToUpperInvariant(identifier[start]) == char.ToUpperInvariant(term[0])
               && string.CompareOrdinal(identifier, start + 1, term, 1, term.Length - 1) == 0;
    }

    /// <summary>
    /// A case-sensitive rule matches the camel-case form of its blocked term, unless that form is the
    /// preferred term: blocking <c>IOS</c> for <c>iOS</c> must still report <c>IOSVersion</c>.
    /// </summary>
    private static Matching GetMatching(TerminologyRule rule)
    {
        if (!rule.CaseSensitive)
        {
            return Matching.IgnoreCase;
        }

        var preferred = rule.Preferred;
        var isCamelCaseOfPreferred = !string.IsNullOrEmpty(preferred)
            && preferred.Length == rule.Blocked.Length
            && IsAt(preferred, 0, rule.Blocked, Matching.CamelCase);

        return isCamelCaseOfPreferred ? Matching.Exact : Matching.CamelCase;
    }

    /// <summary>
    /// Returns the preferred term, with its first letter in the identifier's case when a case-sensitive
    /// term matched in its camel-case form: <c>metaData</c> → <c>metadata</c>. A preferred acronym
    /// is written all in lower case there, as .NET writes it in camel case: <c>XML</c> → <c>xml</c>.
    /// </summary>
    private static string GetSuggestion(char firstLetter, TerminologyRule rule)
    {
        var preferred = rule.Preferred;

        if (!rule.CaseSensitive || string.IsNullOrEmpty(preferred) || firstLetter == rule.Blocked[0])
        {
            return preferred;
        }

        if (char.IsLower(firstLetter) && IsAcronym(preferred))
        {
            return preferred.ToLowerInvariant();
        }

        var first = char.IsLower(firstLetter)
            ? char.ToLowerInvariant(preferred[0])
            : char.ToUpperInvariant(preferred[0]);

        return first + preferred.Substring(1);
    }
}
