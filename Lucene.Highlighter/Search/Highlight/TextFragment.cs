using System.Text;

namespace Lucene.Search.Highlight;

/// <summary>
/// Low-level class used to record information about a section of a document with a score.
/// </summary>
public class TextFragment
{
    internal StringBuilder markedUpText;
    internal int fragNum;
    internal int textStartPos;
    internal int textEndPos;
    internal float score;

    public TextFragment(StringBuilder markedUpText, int textStartPos, int fragNum)
    {
        this.markedUpText = markedUpText;
        this.textStartPos = textStartPos;
        this.fragNum = fragNum;
    }

    public virtual float Score
    {
        get => score;
        internal set => this.score = value;
    }

    /// <param name="frag2">Fragment to be merged into this one</param>
    public virtual void Merge(TextFragment frag2)
    {
        textEndPos = frag2.textEndPos;
        score = Math.Max(score, frag2.score);
    }

    /// <returns>true if this fragment follows the one passed</returns>
    public virtual bool Follows(TextFragment fragment)
    {
        return textStartPos == fragment.textEndPos;
    }

    /// <returns>the fragment sequence number</returns>
    public virtual int FragNum => fragNum;

    /* Returns the marked-up text for this text fragment
    */
    public override string ToString()
    {
        return markedUpText.ToString(textStartPos, textEndPos - textStartPos);
    }
}
