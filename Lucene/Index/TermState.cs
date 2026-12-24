using J2N;

namespace Lucene.Index;

public abstract class TermState : ICloneable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected TermState()
    {
    }

    /// <summary>
    /// Copies the content of the given {@link TermState} to this instance
    /// </summary>
    /// <param name = "other">the TermState to copy</param>
    public abstract void CopyFrom(TermState other);
    public virtual TermState Clone()
    {
        try
        {
            return (TermState)(base.MemberwiseClone());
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

    object System.ICloneable.Clone()
    {
        return Clone();
    }
}
