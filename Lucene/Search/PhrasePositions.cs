using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// Position of a term in a document that takes into account the term offset within the phrase.
/// </summary>
internal sealed class PhrasePositions
{
    // position in doc
    internal int position;
    // remaining pos in this doc
    internal int count;
    // position in phrase
    internal int offset;
    // unique across all PhrasePositions instances
    internal readonly int ord;
    // stream of docs & positions
    internal readonly PostingsEnum postings;
    // used to make lists
    internal PhrasePositions next;
    // >=0 indicates that this is a repeating PP
    internal int rptGroup = -1;
    // index in the rptGroup
    internal int rptInd;
    // for repetitions initialization
    internal readonly Term[] terms;
    // cached frequency for the current document
    internal int freq;
    internal PhrasePositions(PostingsEnum postings, int o, int ord, Term[] terms)
    {
        this.postings = postings;
        offset = o;
        this.ord = ord;
        this.terms = terms;
    }

    internal void FirstPosition()
    {
        // use cached frequency
        count = freq;
        NextPosition();
    }

    /// <summary>
    /// Go to next location of this term current document, and set <c>position</c> as <c>location - offset</c>, so that a matching exact phrase is easily identified when all
    /// PhrasePositions have exactly the same <c>position</c>.
    /// </summary>
    internal bool NextPosition()
    {
        if (count-- > 0)
        {
            // read subsequent pos's
            position = postings.NextPosition() - offset;
            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// for debug purposes
    /// </summary>
    public override string ToString()
    {
        string s = "o:" + offset + " p:" + position + " c:" + count;
        if (rptGroup >= 0)
        {
            s += " rpt:" + rptGroup + ",i" + rptInd;
        }

        return s;
    }
}
