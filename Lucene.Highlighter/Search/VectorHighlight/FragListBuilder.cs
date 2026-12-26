namespace Lucene.Search.VectorHighlight;

/// <summary>
/// FragListBuilder is an interface for FieldFragList builder classes. A FragListBuilder class can be
/// plugged in to Highlighter.
/// </summary>
public interface IFragListBuilder
{
    /// <summary>
    /// create a FieldFragList.
    /// </summary>
    /// <param name="fieldPhraseList">FieldPhraseList object</param>
    /// <param name="fragCharSize">the length (number of chars) of a fragment</param>
    /// <returns>the created FieldFragList object</returns>
    FieldFragList CreateFieldFragList(FieldPhraseList fieldPhraseList, int fragCharSize);
}
