using Lucene.Index;
using Lucene.Search.Suggest;

namespace Lucene.Search.Spell;

/// <summary>
/// Lucene IDictionary: terms taken from the given field of a Lucene index.
/// </summary>
public class LuceneDictionary : IDictionary
{
    private IndexReader reader;
    private string field;

    /// <summary>
    /// Creates a new IDictionary, pulling source terms from the specified <c>field</c> in the
    /// provided <c>reader</c>
    /// </summary>
    public LuceneDictionary(IndexReader reader, string field)
    {
        this.reader = reader;
        this.field = field;
    }

    public IInputIterator GetEntryIterator()
    {
        Terms terms = MultiTerms.GetTerms(reader, this.field);
        if (terms != null)
        {
            return new IInputIterator.InputIteratorWrapper(terms.GetIterator());
        }
        else
        {
            return IInputIterator.Empty;
        }
    }
}
