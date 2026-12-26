using WeightedFragInfo = Lucene.Search.VectorHighlight.FieldFragList.WeightedFragInfo;
using WeightedPhraseInfo = Lucene.Search.VectorHighlight.FieldPhraseList.WeightedPhraseInfo;

namespace Lucene.Search.VectorHighlight;

/// <summary>
/// An implementation class of <see cref="IFragListBuilder"/> that generates one <see cref="WeightedFragInfo"/>
/// object. Typical use case of this class is that you can get an entire field contents by using both
/// of this class and <see cref="SimpleFragmentsBuilder"/>.
///
/// <code>
/// FastVectorHighlighter h = new FastVectorHighlighter( true, true,
///   new SingleFragListBuilder(), new SimpleFragmentsBuilder() );
/// </code>
/// </summary>
public class SingleFragListBuilder : IFragListBuilder
{
    public virtual FieldFragList CreateFieldFragList(FieldPhraseList fieldPhraseList, int fragCharSize)
    {
        FieldFragList ffl = new SimpleFieldFragList(fragCharSize);

        IList<WeightedPhraseInfo> wpil = new List<WeightedPhraseInfo>();
        IEnumerator<WeightedPhraseInfo> ite = fieldPhraseList.phraseList.GetEnumerator();
        WeightedPhraseInfo phraseInfo = null;
        while (true)
        {
            if (!ite.MoveNext())
                break;
            phraseInfo = ite.Current;
            if (phraseInfo == null)
                break;

            wpil.Add(phraseInfo);
        }

        if (wpil.Count > 0)
            ffl.Add(0, int.MaxValue, wpil);
        return ffl;
    }
}
