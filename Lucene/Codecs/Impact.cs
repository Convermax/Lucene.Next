namespace Lucene.Codecs;

/// <summary>
/// Per-document scoring factors.
/// </summary>
public sealed class Impact
{
    /// <summary>
    /// Term frequency of the term in the document.
    /// </summary>
    public int freq;
    /// <summary>
    /// Norm factor of the document.
    /// </summary>
    public long norm;
    /// <summary>
    /// Constructor.
    /// </summary>
    public Impact(int freq, long norm)
    {
        this.freq = freq;
        this.norm = norm;
    }

    public override string ToString()
    {
        return "{freq=" + freq + ",norm=" + norm + "}";
    }

    public override int GetHashCode()
    {
        int h = freq;
        h = 31 * h + norm.GetHashCode();
        return h;
    }

    public override bool Equals(object obj)
    {
        if (obj == null || GetType() != obj.GetType())
            return false;
        Impact other = (Impact)obj;
        return freq == other.freq && norm == other.norm;
    }
}
