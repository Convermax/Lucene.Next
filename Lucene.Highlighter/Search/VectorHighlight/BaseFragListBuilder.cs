using WeightedPhraseInfo = Lucene.Search.VectorHighlight.FieldPhraseList.WeightedPhraseInfo;

namespace Lucene.Search.VectorHighlight;

/// <summary>
/// A abstract implementation of <see cref="IFragListBuilder"/>.
/// </summary>
public abstract class BaseFragListBuilder : IFragListBuilder
{
    public static readonly int MarginDefault = 6;
    public static readonly int MinFragCharSizeFactor = 3;

    internal readonly int margin;
    internal readonly int minFragCharSize;

    public BaseFragListBuilder(int margin)
    {
        if (margin < 0)
            throw new ArgumentException("margin(" + margin + ") is too small. It must be 0 or higher.");

        this.margin = margin;
        this.minFragCharSize = Math.Max(1, margin * MinFragCharSizeFactor);
    }

    public BaseFragListBuilder() : this(MarginDefault)
    {
    }

    public abstract FieldFragList CreateFieldFragList(FieldPhraseList fieldPhraseList, int fragCharSize);

    protected virtual FieldFragList CreateFieldFragList(FieldPhraseList fieldPhraseList, FieldFragList fieldFragList, int fragCharSize)
    {
        if (fragCharSize < minFragCharSize)
            throw new ArgumentException("fragCharSize(" + fragCharSize + ") is too small. It must be " + minFragCharSize + " or higher.");

        IList<WeightedPhraseInfo> wpil = new List<WeightedPhraseInfo>();
        IteratorQueue<WeightedPhraseInfo> queue = new IteratorQueue<WeightedPhraseInfo>(fieldPhraseList.PhraseList.GetEnumerator());
        WeightedPhraseInfo phraseInfo = null;
        int startOffset = 0;
        while ((phraseInfo = queue.Top()) != null)
        {
            // if the phrase violates the border of previous fragment, discard it and try next phrase
            if (phraseInfo.StartOffset < startOffset)
            {
                queue.RemoveTop();
                continue;
            }

            wpil.Clear();
            int currentPhraseStartOffset = phraseInfo.StartOffset;
            int currentPhraseEndOffset = phraseInfo.EndOffset;
            int spanStart = Math.Max(currentPhraseStartOffset - margin, startOffset);
            int spanEnd = Math.Max(currentPhraseEndOffset, spanStart + fragCharSize);
            if (AcceptPhrase(queue.RemoveTop(), currentPhraseEndOffset - currentPhraseStartOffset, fragCharSize))
            {
                wpil.Add(phraseInfo);
            }
            while ((phraseInfo = queue.Top()) != null)
            { // pull until we crossed the current spanEnd
                if (phraseInfo.EndOffset <= spanEnd)
                {
                    currentPhraseEndOffset = phraseInfo.EndOffset;
                    if (AcceptPhrase(queue.RemoveTop(), currentPhraseEndOffset - currentPhraseStartOffset, fragCharSize))
                    {
                        wpil.Add(phraseInfo);
                    }
                }
                else
                {
                    break;
                }
            }

            if (wpil.IsEmpty())
            {
                continue;
            }

            int matchLen = currentPhraseEndOffset - currentPhraseStartOffset;
            // now recalculate the start and end position to "center" the result
            // matchLen can be > fragCharSize prevent IAOOB here
            int newMargin = Math.Max(0, (fragCharSize - matchLen) / 2);
            spanStart = currentPhraseStartOffset - newMargin;
            if (spanStart < startOffset)
            {
                spanStart = startOffset;
            }
            // whatever is bigger here we grow this out
            spanEnd = spanStart + Math.Max(matchLen, fragCharSize);
            startOffset = spanEnd;
            fieldFragList.Add(spanStart, spanEnd, wpil);
        }

        return fieldFragList;
    }

    /// <summary>
    /// <para>
    /// A predicate to decide if the given <see cref="WeightedPhraseInfo"/> should be accepted as a
    /// highlighted phrase or if it should be discarded.
    /// </para>
    /// <para>
    /// The default implementation discards phrases that are composed of more than one term and
    /// where the matchLength exceeds the fragment character size.
    /// </para>
    /// </summary>
    /// <param name="info">the phrase info to accept</param>
    /// <param name="matchLength">the match length of the current phrase</param>
    /// <param name="fragCharSize">the configured fragment character size</param>
    /// <returns><c>true</c> if this phrase info should be accepted as a highlight phrase</returns>
    protected virtual bool AcceptPhrase(WeightedPhraseInfo info, int matchLength, int fragCharSize)
    {
        return info.TermsOffsets.Count <= 1 || matchLength <= fragCharSize;
    }

    private sealed class IteratorQueue<T>
    {
        private readonly IEnumerator<T> iter;
        private T top;

        public IteratorQueue(IEnumerator<T> iter)
        {
            this.iter = iter;
            T removeTop = RemoveTop();
            if (Asserts.Enabled && !(removeTop == null))
                throw new InvalidOperationException("removeTop==null");
        }

        public T Top()
        {
            return top;
        }

        public T RemoveTop()
        {
            T currentTop = top;
            if (iter.MoveNext())
            {
                top = iter.Current;
            }
            else
            {
                top = default(T);
            }

            return currentTop;
        }
    }
}
