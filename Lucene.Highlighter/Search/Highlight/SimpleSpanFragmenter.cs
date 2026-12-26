using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Queries.Spans;

namespace Lucene.Search.Highlight;

/// <summary>
/// <see cref="IFragmenter"/> implementation which breaks text up into same-size fragments but does not
/// split up <see cref="Spans"/>. This is a simple sample class.
/// </summary>
public class SimpleSpanFragmenter : IFragmenter
{
    private static readonly int DefaultFragmentSize = 100;
    private int fragmentSize;
    private int currentNumFrags;
    private int position = -1;
    private QueryScorer queryScorer;
    private int waitForPos = -1;
    private int textSize;
    private ICharTermAttribute termAtt;
    private IPositionIncrementAttribute posIncAtt;
    private IOffsetAttribute offsetAtt;

    /// <param name="queryScorer">QueryScorer that was used to score hits</param>
    public SimpleSpanFragmenter(QueryScorer queryScorer) : this(queryScorer, DefaultFragmentSize)
    {
    }

    /// <param name="queryScorer">QueryScorer that was used to score hits</param>
    /// <param name="fragmentSize">size in chars of each fragment</param>
    public SimpleSpanFragmenter(QueryScorer queryScorer, int fragmentSize)
    {
        this.fragmentSize = fragmentSize;
        this.queryScorer = queryScorer;
    }

    /* (non-Javadoc)
    * @see org.apache.lucene.search.highlight.Fragmenter#isNewFragment()
    */
    public virtual bool IsNewFragment
    {
        get
        {
            position += posIncAtt.PositionIncrement;
            if (waitForPos <= position)
            {
                waitForPos = -1;
            }
            else if (waitForPos != -1)
            {
                return false;
            }

            WeightedSpanTerm wSpanTerm = queryScorer.GetWeightedSpanTerm(termAtt.ToString());
            if (wSpanTerm != null)
            {
                IList<PositionSpan> positionSpans = wSpanTerm.PositionSpans;
                foreach (PositionSpan positionSpan in positionSpans)
                {
                    if (positionSpan.start == position)
                    {
                        waitForPos = positionSpan.end + 1;
                        break;
                    }
                }
            }

            bool isNewFrag = offsetAtt.EndOffset >= (fragmentSize * currentNumFrags) && (textSize - offsetAtt.EndOffset) >= (fragmentSize >>> 1);
            if (isNewFrag)
            {
                currentNumFrags++;
            }

            return isNewFrag;
        }
    }

    /* (non-Javadoc)
    * @see org.apache.lucene.search.highlight.Fragmenter#start(java.lang.String, org.apache.lucene.analysis.TokenStream)
    */
    public virtual void Start(string originalText, TokenStream tokenStream)
    {
        position = -1;
        currentNumFrags = 1;
        textSize = originalText.Length;
        termAtt = tokenStream.AddAttribute<ICharTermAttribute>();
        posIncAtt = tokenStream.AddAttribute<IPositionIncrementAttribute>();
        offsetAtt = tokenStream.AddAttribute<IOffsetAttribute>();
    }
}
