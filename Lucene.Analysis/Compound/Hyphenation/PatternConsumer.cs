namespace Lucene.Analysis.Compound.Hyphenation;

/// <summary>
/// <para>
/// This interface is used to connect the XML pattern file parser to the hyphenation tree.
/// </para>
/// <para>
/// This class has been taken from the Apache FOP project (http://xmlgraphics.apache.org/fop/).
/// They have been slightly modified.
/// </para>
/// </summary>
public interface IPatternConsumer
{
    /// <summary>
    /// Add a character class. A character class defines characters that are considered equivalent for
    /// the purpose of hyphenation (e.g. "aA"). It usually means to ignore case.
    /// </summary>
    /// <param name = "chargroup">character group</param>
    void AddClass(string chargroup);
    /// <summary>
    /// Add a hyphenation exception. An exception replaces the result obtained by the algorithm for
    /// cases for which this fails or the user wants to provide his own hyphenation. A hyphenatedword
    /// is a vector of alternating String's and <see cref="Hyphen">Hyphen</see> instances
    /// </summary>
    void AddException(string word, List<object> hyphenatedword);
    /// <summary>
    /// Add hyphenation patterns.
    /// </summary>
    /// <param name = "pattern">the pattern</param>
    /// <param name = "values">interletter values expressed as a string of digit characters.</param>
    void AddPattern(string pattern, string values);
}
