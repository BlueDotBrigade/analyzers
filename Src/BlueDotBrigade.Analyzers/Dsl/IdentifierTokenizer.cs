namespace BlueDotBrigade.Analyzers.Dsl;

using System.Collections.Generic;

/// <summary>
/// Splits an identifier into the words a reader sees in it.
/// </summary>
/// <remarks>
/// A word ends:
/// <list type="bullet">
///   <item>where a capital follows any other letter that isn't a capital: <c>recordList</c> is <c>record</c>, <c>List</c>.</item>
///   <item>at the end of a run of capitals that is followed by a capital and a lower-case letter: <c>TSVReader</c> is <c>TSV</c>, <c>Reader</c>.</item>
///   <item>where letters change to digits, or digits to letters: <c>Utf8Text</c> is <c>Utf</c>, <c>8</c>, <c>Text</c>.</item>
///   <item>at any character that is neither a letter nor a digit, such as an underscore, which belongs to no word: <c>BUILD_NUMBER</c> is <c>BUILD</c>, <c>NUMBER</c>.</item>
/// </list>
/// </remarks>
internal static class IdentifierTokenizer
{
    /// <summary>
    /// Returns where each word in the identifier starts, and its length.
    /// </summary>
    internal static List<(int Start, int Length)> Split(string identifier)
    {
        var words = new List<(int Start, int Length)>();
        var start = -1;

        for (var i = 0; i < identifier.Length; i++)
        {
            if (!char.IsLetterOrDigit(identifier[i]))
            {
                if (start >= 0)
                {
                    words.Add((start, i - start));
                    start = -1;
                }
            }
            else if (start < 0)
            {
                start = i;
            }
            else if (IsWordStart(identifier, i))
            {
                words.Add((start, i - start));
                start = i;
            }
        }

        if (start >= 0)
        {
            words.Add((start, identifier.Length - start));
        }

        return words;
    }

    /// <summary>
    /// Whether a new word starts at <paramref name="index"/>, given that it and the character before it are letters or digits.
    /// </summary>
    private static bool IsWordStart(string identifier, int index)
    {
        var previous = identifier[index - 1];
        var current = identifier[index];

        if (char.IsDigit(previous) != char.IsDigit(current))
        {
            return true;
        }

        if (!char.IsUpper(previous) && char.IsUpper(current))
        {
            return true;
        }

        return char.IsUpper(previous)
            && char.IsUpper(current)
            && index + 1 < identifier.Length
            && char.IsLower(identifier[index + 1]);
    }
}
