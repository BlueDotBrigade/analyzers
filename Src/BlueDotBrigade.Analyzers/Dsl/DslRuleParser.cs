namespace BlueDotBrigade.Analyzers.Dsl;

using System;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;

/// <summary>
/// Parses DSL XML configuration files to extract terminology rules.
/// </summary>
/// <remarks>
/// The DSL XML format supports defining preferred terms with blocked alternatives:
/// <code>
/// &lt;dsl&gt;
///   &lt;term prefer="Customer" block="Client" case="sensitive"/&gt;
///   &lt;term prefer="Customer" case="sensitive"&gt;
///     &lt;alias block="Client"/&gt;
///     &lt;alias block="Cust"/&gt;
///   &lt;/term&gt;
/// &lt;/dsl&gt;
/// </code>
/// </remarks>
public static class DslRuleParser
{
    /// <summary>
    /// Parses DSL XML content and returns a list of terminology rules.
    /// </summary>
    /// <param name="xmlContent">The XML content to parse.</param>
    /// <returns>A list of <see cref="TerminologyRule"/> objects parsed from the XML.</returns>
    /// <exception cref="System.Xml.XmlException">Thrown when the XML content is invalid.</exception>
    public static List<TerminologyRule> Parse(string xmlContent)
    {
        var doc = XDocument.Parse(xmlContent, LoadOptions.SetLineInfo);
        return ParseDocument(doc);
    }

    /// <summary>
    /// Parses an XDocument and returns a list of terminology rules.
    /// </summary>
    /// <param name="doc">The XDocument to parse.</param>
    /// <returns>A list of <see cref="TerminologyRule"/> objects parsed from the document.</returns>
    /// <exception cref="DslParseException">
    /// Thrown when the root element is neither <c>dsl</c> nor <c>Dictionary</c>, or a <c>term</c> lacks
    /// a <c>prefer</c> attribute or a blocked term, so that a typo can't silently disable the checks.
    /// </exception>
    public static List<TerminologyRule> ParseDocument(XDocument doc)
    {
        var list = new List<TerminologyRule>();
        var root = doc.Root;

        if (root is not null && string.Equals(root.Name.LocalName, "Dictionary", StringComparison.OrdinalIgnoreCase))
        {
            return ParseDictionary(root);
        }

        if (root is null)
        {
            return list;
        }

        if (!string.Equals(root.Name.LocalName, "dsl", StringComparison.OrdinalIgnoreCase))
        {
            throw CreateException(
                root,
                $"Root element '{root.Name.LocalName}' is not supported: expected 'dsl' or 'Dictionary'");
        }

        foreach (var t in root.Elements("term"))
        {
            var prefer = (string)t.Attribute("prefer");
            if (string.IsNullOrWhiteSpace(prefer))
            {
                throw CreateException(t, "Element 'term' is invalid: expected a non-empty 'prefer' attribute");
            }

            var caseAttr = (string)t.Attribute("case");
            var caseSensitive = !string.Equals(caseAttr, "insensitive", StringComparison.OrdinalIgnoreCase);

            var blockedAttr = (string)t.Attribute("block");
            if (!string.IsNullOrWhiteSpace(blockedAttr))
            {
                list.Add(new TerminologyRule(blockedAttr, prefer, caseSensitive));
            }

            var hasAliasWithBlock = false;
            foreach (var alias in t.Elements("alias"))
            {
                var blocked = (string)alias.Attribute("block");
                if (!string.IsNullOrWhiteSpace(blocked))
                {
                    hasAliasWithBlock = true;
                    list.Add(new TerminologyRule(blocked, prefer, caseSensitive));
                }
            }

            if (string.IsNullOrWhiteSpace(blockedAttr) && !hasAliasWithBlock)
            {
                throw CreateException(
                    t,
                    "Element 'term' is invalid: expected a non-empty 'block' attribute or at least one 'alias' element with a non-empty 'block' attribute");
            }
        }

        return list;
    }

    /// <summary>
    /// Creates a <see cref="DslParseException"/> that names where <paramref name="element"/> is, when the document has line information.
    /// </summary>
    private static DslParseException CreateException(XElement element, string message)
    {
        var lineInfo = (IXmlLineInfo)element;
        if (!lineInfo.HasLineInfo())
        {
            return new DslParseException($"{message}.");
        }

        return new DslParseException(
            $"{message} (line {lineInfo.LineNumber}, position {lineInfo.LinePosition}).",
            lineInfo.LineNumber,
            lineInfo.LinePosition);
    }

    /// <summary>
    /// Reads the blocked terms from a Code Analysis dictionary, the file Text.Analyzers reads for CA1704,
    /// so one file is the single source of truth for both spelling and vocabulary.
    /// </summary>
    /// <remarks>
    /// Two sources of blocked terms:
    /// <list type="bullet">
    ///   <item>A recognized word's <c>InsteadOf</c> attribute: the terms it replaces, separated by spaces.</item>
    ///   <item>Microsoft's own <c>Deprecated</c> terms, with their <c>PreferredAlternate</c>.</item>
    /// </list>
    /// Terms are case-sensitive unless <c>Case="Insensitive"</c>. Text.Analyzers reads only each word's text,
    /// so it ignores both attributes and the <c>Deprecated</c> section.
    /// <code>
    /// &lt;Dictionary&gt;
    ///   &lt;Words&gt;
    ///     &lt;Recognized&gt;
    ///       &lt;Word InsteadOf="TSV"&gt;Tsv&lt;/Word&gt;
    ///       &lt;Word InsteadOf="Deselect" Case="Insensitive"&gt;Unselect&lt;/Word&gt;
    ///     &lt;/Recognized&gt;
    ///     &lt;Deprecated&gt;
    ///       &lt;Term PreferredAlternate="Timestamp"&gt;TimeStamp&lt;/Term&gt;
    ///     &lt;/Deprecated&gt;
    ///   &lt;/Words&gt;
    /// &lt;/Dictionary&gt;
    /// </code>
    /// </remarks>
    private static List<TerminologyRule> ParseDictionary(XElement root)
    {
        var list = new List<TerminologyRule>();
        var words = root.Elements("Words");

        foreach (var word in words.Elements("Recognized").Elements("Word"))
        {
            var insteadOf = (string)word.Attribute("InsteadOf");
            if (!string.IsNullOrWhiteSpace(insteadOf))
            {
                foreach (var blocked in insteadOf.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    AddOnce(list, blocked, word.Value.Trim(), IsCaseSensitive(word));
                }
            }
        }

        foreach (var term in words.Elements("Deprecated").Elements("Term"))
        {
            AddOnce(list, term.Value.Trim(), ((string)term.Attribute("PreferredAlternate"))?.Trim(), IsCaseSensitive(term));
        }

        return list;
    }

    private static bool IsCaseSensitive(XElement element)
        => !string.Equals((string)element.Attribute("Case"), "Insensitive", StringComparison.OrdinalIgnoreCase);

    private static void AddOnce(List<TerminologyRule> list, string blocked, string preferred, bool caseSensitive)
    {
        if (string.IsNullOrWhiteSpace(blocked) || string.IsNullOrWhiteSpace(preferred))
        {
            return;
        }

        foreach (var rule in list)
        {
            if (string.Equals(rule.Blocked, blocked, StringComparison.Ordinal))
            {
                return;
            }
        }

        list.Add(new TerminologyRule(blocked, preferred, caseSensitive));
    }
}
