using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// A TokenFilter which filters out Tokens at the same position and Term text as the previous token
/// in the stream.
/// </summary>
public sealed class RemoveDuplicatesTokenFilter : TokenFilter
{
    private readonly ICharTermAttribute termAttribute;
    private readonly IPositionIncrementAttribute posIncAttribute;
    private readonly CharArraySet previous = new CharArraySet(8, false);
    /// <summary>
    /// Creates a new RemoveDuplicatesTokenFilter
    /// </summary>
    /// <param name = "in">TokenStream that will be filtered</param>
    public RemoveDuplicatesTokenFilter(TokenStream @in) : base(@in)
    {
        termAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        posIncAttribute = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
    }

    public override bool IncrementToken()
    {
        while (input.IncrementToken())
        {
            char[] term = termAttribute.Buffer;
            int length = termAttribute.Length;
            int posIncrement = posIncAttribute.GetPositionIncrement();
            if (posIncrement > 0)
            {
                previous.Clear();
            }

            bool duplicate = (posIncrement == 0 && previous.Contains(term, 0, length));
            // clone the term, and add to the set of seen terms.
            char[] saved = new char[length];
            Array.Copy(term, 0, saved, 0, length);
            previous.Add(saved);
            if (!duplicate)
            {
                return true;
            }
        }

        return false;
    }

    public override void Reset()
    {
        base.Reset();
        previous.Clear();
    }
}
