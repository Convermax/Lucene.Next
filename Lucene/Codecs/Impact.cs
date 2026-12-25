namespace Lucene.Codecs;

/// <summary>
/// Per-document scoring factors.
/// </summary>
public sealed class Impact
{
    /// <summary>
    /// Term frequency of the term in the document.
    /// </summary>
    public int Freq;
    /// <summary>
    /// Norm factor of the document.
    /// </summary>
    public long Norm;
    /// <summary>
    /// Constructor.
    /// </summary>
    public Impact(int freq, long norm)
    {
        this.Freq = freq;
        this.Norm = norm;
    }

    public override string ToString()
    {
        return "{freq=" + Freq + ",norm=" + Norm + "}";
    }

    public override int GetHashCode()
    {
        int h = Freq;
        h = 31 * h + Norm.GetHashCode();
        return h;
    }

    public override bool Equals(object obj)
    {
        if (obj == null || GetType() != obj.GetType())
            return false;
        Impact other = (Impact)obj;
        return Freq == other.Freq && Norm == other.Norm;
    }
}
