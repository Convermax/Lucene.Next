namespace Lucene.Index;

/// <summary>
/// Encapsulates all required internal state to position the associated <see cref="TermsEnum"/> without
/// re-seeking.
/// </summary>
/// <remarks>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// <para>See <c>TermsEnum.SeekExact(BytesRef, TermState)</c></para>
/// </remarks>
/// <seealso cref="TermsEnum.GetTermState()"/>
public abstract class TermState : ICloneable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected TermState()
    {
    }

    /// <summary>
    /// Copies the content of the given <see cref="TermState"/> to this instance
    /// </summary>
    /// <param name="other">the TermState to copy</param>
    public abstract void CopyFrom(TermState other);
    public virtual TermState Clone()
    {
        try
        {
            return (TermState)base.MemberwiseClone();
        }
        catch (CloneNotSupportedException cnse)
        {
            // should not happen
            throw new Exception(nameof(CloneNotSupportedException), cnse);
        }
    }

    public override string ToString()
    {
        return "TermState";
    }

    object ICloneable.Clone()
    {
        return Clone();
    }
}
