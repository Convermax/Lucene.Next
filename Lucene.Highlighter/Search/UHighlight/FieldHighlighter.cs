using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Internal highlighter abstraction that operates on a per field basis.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class FieldHighlighter
{
    protected readonly string field;
    protected readonly FieldOffsetStrategy fieldOffsetStrategy;
    protected readonly BreakIterator breakIterator; // note: stateful!
    protected readonly PassageScorer passageScorer;
    protected readonly int maxPassages;
    protected readonly int maxNoHighlightPassages;
    protected readonly PassageFormatter passageFormatter;
    protected readonly IComparer<Passage> passageSortComparator;

    public FieldHighlighter(string field, FieldOffsetStrategy fieldOffsetStrategy, BreakIterator breakIterator, PassageScorer passageScorer, int maxPassages, int maxNoHighlightPassages, PassageFormatter passageFormatter, IComparer<Passage> passageSortComparator)
    {
        this.field = field;
        this.fieldOffsetStrategy = fieldOffsetStrategy;
        this.breakIterator = breakIterator;
        this.passageScorer = passageScorer;
        this.maxPassages = maxPassages;
        this.maxNoHighlightPassages = maxNoHighlightPassages;
        this.passageFormatter = passageFormatter;
        this.passageSortComparator = passageSortComparator;
    }

    public virtual string Field => this.field;

    public virtual UnifiedHighlighter.OffsetSource OffsetSource => fieldOffsetStrategy.OffsetSource;

    /// <summary>
    /// The primary method -- highlight this doc, assuming a specific field and given this content.
    /// </summary>
    public virtual object HighlightFieldForDoc(LeafReader reader, int docId, string content)
    {
        // note: it'd be nice to accept a CharSequence for content, but we need a CharacterIterator impl
        // for it.
        if (content.Length == 0)
        {
            return null; // nothing to do
        }

        breakIterator.SetText(content);

        using (OffsetsEnum offsetsEnums = fieldOffsetStrategy.GetOffsetsEnum(reader, docId, content))
        {
            // Highlight the offsetsEnum list against the content to produce Passages.
            Passage[] passages = HighlightOffsetsEnums(offsetsEnums); // and breakIterator & scorer

            // Format the resulting Passages.
            if (passages.Length == 0)
            {
                // no passages were returned, so ask for a default summary
                passages = GetSummaryPassagesNoHighlight(maxNoHighlightPassages == -1 ? maxPassages : maxNoHighlightPassages);
            }

            if (passages.Length > 0)
            {
                return passageFormatter.Format(passages, content);
            }
            else
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Called to summarize a document when no highlights were found. By default this just returns the
    /// first <see cref="maxPassages"/> sentences; subclasses can override to customize. The state of <see cref="BreakIterator"/> should be at the beginning.
    /// </summary>
    protected virtual Passage[] GetSummaryPassagesNoHighlight(int maxPassages)
    {
        if (Asserts.Enabled && !(breakIterator.Current == breakIterator.First()))
            throw new InvalidOperationException("breakIterator.Current==breakIterator.First()");

        IList<Passage> passages = new List<Passage>(Math.Min(maxPassages, 10));
        int pos = breakIterator.Current;
        if (Asserts.Enabled && !(pos == 0))
            throw new InvalidOperationException("pos==0");
        while (passages.Count < maxPassages)
        {
            int next = breakIterator.Next();
            if (next == BreakIterator.Done)
            {
                break;
            }

            Passage passage = new Passage();
            passage.StartOffset = pos;
            passage.EndOffset = next;
            passages.Add(passage);
            pos = next;
        }

        return passages.ToArray();
    }

    // algorithm: treat sentence snippets as miniature documents
    // we can intersect these with the postings lists via BreakIterator.preceding(offset),s
    // score each sentence as norm(sentenceStartOffset) * sum(weight * tf(freq))
    protected virtual Passage[] HighlightOffsetsEnums(OffsetsEnum off)
    {
        int contentLength = this.breakIterator.GetText().EndIndex;

        if (off.NextPosition() == false)
        {
            return new Passage[0];
        }

        JavaPriorityQueue<Passage> passageQueue = new JavaPriorityQueue<Passage>(Comparer<Passage>.Create((left, right) =>
        {
            if (left.Score < right.Score)
            {
                return -1;
            }
            else if (left.Score > right.Score)
            {
                return 1;
            }
            else
            {
                return left.StartOffset - right.StartOffset;
            }
        }));
        Passage passage = new Passage(); // the current passage in-progress.  Will either get reset or added to queue.
        int lastPassageEnd = 0;

        do
        {
            int start = off.StartOffset();
            if (start == -1)
            {
                throw new ArgumentException("field '" + field + "' was indexed without offsets, cannot highlight");
            }

            int end = off.EndOffset();
            if (start < contentLength && end > contentLength)
            {
                continue;
            }
            // See if this term should be part of a new passage.
            if (start >= passage.EndOffset)
            {
                passage = MaybeAddPassage(passageQueue, passageScorer, passage, contentLength);
                // if we exceed limit, we are done
                if (start >= contentLength)
                {
                    break;
                }
                // find fragment from the middle of the match, so the result's length may be closer to
                // fragsize
                int center = start + (end - start) / 2;
                // advance breakIterator
                passage.StartOffset = Math.Min(start, Math.Max(this.breakIterator.Preceding(Math.Max(start + 1, center)), lastPassageEnd));
                lastPassageEnd = Math.Max(end, Math.Min(this.breakIterator.Following(Math.Min(end - 1, center)), contentLength));
                passage.EndOffset = lastPassageEnd;
            }
            // Add this term to the passage.
            BytesRef term = off.Term; // a reference; safe to refer to
            if (Asserts.Enabled && !(term != null))
                throw new InvalidOperationException("term!=null");
            passage.AddMatch(start, end, term, off.Freq());
        }
        while (off.NextPosition());
        MaybeAddPassage(passageQueue, passageScorer, passage, contentLength);

        Passage[] passages = passageQueue.ToArray();
        Arrays.Sort(passages, passageSortComparator);
        return passages;
    }

    private Passage MaybeAddPassage(JavaPriorityQueue<Passage> passageQueue, PassageScorer scorer, Passage passage, int contentLength)
    {
        if (passage.StartOffset == -1)
        {
            // empty passage, we can ignore it
            return passage;
        }

        passage.Score = scorer.Score(passage, contentLength);
        // new sentence: first add 'passage' to queue
        if (passageQueue.Count == maxPassages && passage.Score < passageQueue.Peek().Score)
        {
            passage.Reset(); // can't compete, just reset it
        }
        else
        {
            passageQueue.Offer(passage);
            if (passageQueue.Count > maxPassages)
            {
                passage = passageQueue.Poll();
                passage.Reset();
            }
            else
            {
                passage = new Passage();
            }
        }

        return passage;
    }
}
