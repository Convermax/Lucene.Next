using System.Text;
using Lucene.Util;

namespace Lucene.Search.UHighlight;

/// <summary>
/// <para>
/// Represents a passage (typically a sentence of the document).
/// </para>
/// <para>
/// A passage contains <see cref="NumMatches"/> highlights from the query, and the offsets and query
/// terms that correspond with each match.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Passage
{
    private int startOffset = -1;
    private int endOffset = -1;
    private float score = 0.0F;

    private int[] matchStarts = new int[8];
    private int[] matchEnds = new int[8];
    private BytesRef[] matchTerms = new BytesRef[8];
    private int[] matchTermFreqInDoc = new int[8];
    private int numMatches = 0;

    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual void AddMatch(int startOffset, int endOffset, BytesRef term, int termFreqInDoc)
    {
        if (Asserts.Enabled && !(startOffset >= this.startOffset && startOffset <= this.endOffset))
            throw new InvalidOperationException("startOffset>=this.startOffset&&startOffset<=this.endOffset");
        if (numMatches == matchStarts.Length)
        {
            int newLength = ArrayUtil.Oversize(numMatches + 1, RamUsageEstimator.NumBytesObjectRef);
            int[] newMatchStarts = new int[newLength];
            int[] newMatchEnds = new int[newLength];
            int[] newMatchTermFreqInDoc = new int[newLength];
            BytesRef[] newMatchTerms = new BytesRef[newLength];
            Array.Copy(matchStarts, 0, newMatchStarts, 0, numMatches);
            Array.Copy(matchEnds, 0, newMatchEnds, 0, numMatches);
            Array.Copy(matchTerms, 0, newMatchTerms, 0, numMatches);
            Array.Copy(matchTermFreqInDoc, 0, newMatchTermFreqInDoc, 0, numMatches);
            matchStarts = newMatchStarts;
            matchEnds = newMatchEnds;
            matchTerms = newMatchTerms;
            matchTermFreqInDoc = newMatchTermFreqInDoc;
        }

        if (Asserts.Enabled && !(matchStarts.Length == matchEnds.Length && matchEnds.Length == matchTerms.Length))
            throw new InvalidOperationException("matchStarts.Length==matchEnds.Length&&matchEnds.Length==matchTerms.Length");
        matchStarts[numMatches] = startOffset;
        matchEnds[numMatches] = endOffset;
        matchTerms[numMatches] = term;
        matchTermFreqInDoc[numMatches] = termFreqInDoc;
        numMatches++;
    }

    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual void Reset()
    {
        startOffset = endOffset = -1;
        score = 0.0F;
        numMatches = 0;
    }

    /// <summary>
    /// For debugging. ex: Passage[0-22]{yin[0-3],yang[4-8],yin[10-13]}score=2.4964213
    /// </summary>
    public override string ToString()
    {
        StringBuilder buf = new StringBuilder();
        buf.Append("Passage[").Append(startOffset).Append('-').Append(endOffset).Append(']');
        buf.Append('{');
        for (int i = 0; i < numMatches; i++)
        {
            if (i != 0)
            {
                buf.Append(',');
            }

            buf.Append(matchTerms[i].Utf8ToString());
            buf.Append('[').Append(matchStarts[i] - startOffset).Append('-').Append(matchEnds[i] - startOffset).Append(']');
        }

        buf.Append('}');
        buf.Append("score=").Append(JavaText.Format(score));
        return buf.ToString();
    }

    /// <summary>
    /// Start offset of this passage.
    /// </summary>
    /// <returns>start index (inclusive) of the passage in the original content: always &gt;= 0.</returns>
    public virtual int StartOffset
    {
        get => startOffset;
        set => this.startOffset = value;
    }

    /// <summary>
    /// End offset of this passage.
    /// </summary>
    /// <returns>end index (exclusive) of the passage in the original content: always &gt;= <see cref="StartOffset"/></returns>
    public virtual int EndOffset
    {
        get => endOffset;
        set
        {
            if (Asserts.Enabled && !(startOffset <= value))
                throw new InvalidOperationException("startOffset<=endOffset");
            this.endOffset = value;
        }
    }

    public virtual int Length => endOffset - startOffset;

    /// <summary>
    /// Passage's score.
    /// </summary>
    public virtual float Score
    {
        get => score;
        set => this.score = value;
    }

    /// <summary>
    /// Number of term matches available in <see cref="MatchStarts"/>, <see cref="MatchEnds"/>, <see cref="MatchTerms"/>
    /// </summary>
    public virtual int NumMatches => numMatches;

    /// <summary>
    /// <para>
    /// Start offsets of the term matches, in increasing order.
    /// </para>
    /// <para>
    /// Only <see cref="NumMatches"/> are valid. Note that these offsets are absolute (not relative to
    /// <see cref="StartOffset"/>).
    /// </para>
    /// </summary>
    public virtual int[] MatchStarts => matchStarts;

    /// <summary>
    /// <para>
    /// End offsets of the term matches, corresponding with <see cref="MatchStarts"/>.
    /// </para>
    /// <para>
    /// Only <see cref="NumMatches"/> are valid. Note that its possible that an end offset could
    /// exceed beyond the bounds of the passage (<see cref="EndOffset"/>), if the Analyzer produced a
    /// term which spans a passage boundary.
    /// </para>
    /// </summary>
    public virtual int[] MatchEnds => matchEnds;

    /// <summary>
    /// <para>
    /// BytesRef (term text) of the matches, corresponding with <see cref="MatchStarts"/>. The primary
    /// purpose of this method is to expose the number of unique terms per passage for use in passage
    /// scoring. The actual term byte content is not well defined by this highlighter, and thus use of
    /// it is more subject to change.
    /// </para>
    /// <para>
    /// The term might be simply the analyzed term at this position. Depending on the highlighter's
    /// configuration, the match term may be a phrase (instead of a word), and in such a case might be
    /// a series of space-separated analyzed terms. If the match is from a <see cref="Lucene.Search.MultiTermQuery"/> then the match term may be the toString() of that
    /// query.
    /// </para>
    /// <para>
    /// Only <see cref="NumMatches"/> are valid.
    /// </para>
    /// </summary>
    public virtual BytesRef[] MatchTerms => matchTerms;

    public virtual int[] MatchTermFreqsInDoc => matchTermFreqInDoc;
}
