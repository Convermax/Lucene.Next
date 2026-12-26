namespace Lucene.Search.VectorHighlight;

/// <summary>
/// A simple implementation of <see cref="IFragListBuilder"/>.
/// </summary>
public class SimpleFragListBuilder : BaseFragListBuilder
{
    public SimpleFragListBuilder()
    {
    }

    public SimpleFragListBuilder(int margin) : base(margin)
    {
    }

    /* (non-Javadoc)
    * @see org.apache.lucene.search.vectorhighlight.FragListBuilder#createFieldFragList(FieldPhraseList fieldPhraseList, int fragCharSize)
    */
    public override FieldFragList CreateFieldFragList(FieldPhraseList fieldPhraseList, int fragCharSize)
    {
        return CreateFieldFragList(fieldPhraseList, new SimpleFieldFragList(fragCharSize), fragCharSize);
    }
}
