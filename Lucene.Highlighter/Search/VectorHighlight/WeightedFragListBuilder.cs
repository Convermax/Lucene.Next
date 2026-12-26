namespace Lucene.Search.VectorHighlight;

/// <summary>
/// A weighted implementation of <see cref="IFragListBuilder"/>.
/// </summary>
public class WeightedFragListBuilder : BaseFragListBuilder
{
    public WeightedFragListBuilder()
    {
    }

    public WeightedFragListBuilder(int margin) : base(margin)
    {
    }

    /* (non-Javadoc)
    * @see org.apache.lucene.search.vectorhighlight.FragListBuilder#createFieldFragList(FieldPhraseList fieldPhraseList, int fragCharSize)
    */
    public override FieldFragList CreateFieldFragList(FieldPhraseList fieldPhraseList, int fragCharSize)
    {
        return CreateFieldFragList(fieldPhraseList, new WeightedFieldFragList(fragCharSize), fragCharSize);
    }
}
