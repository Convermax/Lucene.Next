using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Search.Highlight;

/// <summary>
/// <see cref="IFragmenter"/> implementation which breaks text up into same-size fragments with no concerns
/// over spotting sentence boundaries.
/// </summary>
public class SimpleFragmenter : IFragmenter
{
    private static readonly int DefaultFragmentSize = 100;
    private int currentNumFrags;
    private int fragmentSize;
    private IOffsetAttribute offsetAtt;

    public SimpleFragmenter() : this(DefaultFragmentSize)
    {
    }

    /// <param name="fragmentSize">size in number of characters of each fragment</param>
    public SimpleFragmenter(int fragmentSize)
    {
        this.fragmentSize = fragmentSize;
    }

    /* (non-Javadoc)
    * @see org.apache.lucene.search.highlight.Fragmenter#start(java.lang.String, org.apache.lucene.analysis.TokenStream)
    */
    public virtual void Start(string originalText, TokenStream stream)
    {
        offsetAtt = stream.AddAttribute<IOffsetAttribute>();
        currentNumFrags = 1;
    }

    /* (non-Javadoc)
    * @see org.apache.lucene.search.highlight.Fragmenter#isNewFragment()
    */
    public virtual bool IsNewFragment
    {
        get
        {
            bool isNewFrag = offsetAtt.EndOffset >= (fragmentSize * currentNumFrags);
            if (isNewFrag)
            {
                currentNumFrags++;
            }

            return isNewFrag;
        }
    }

    /// <returns>size in number of characters of each fragment</returns>
    public virtual int FragmentSize
    {
        get => fragmentSize;
        set => fragmentSize = value;
    }
}
