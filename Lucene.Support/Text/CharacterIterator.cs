namespace Lucene.Support;

public abstract class CharacterIterator : ICloneable
{
    public static char Done => '\uFFFF';
    public abstract char Current { get; }
    public abstract char First();
    public abstract int BeginIndex { get; }
    public abstract int EndIndex { get; }
    public abstract char Next();
    public virtual object Clone()
    {
        return MemberwiseClone();
    }
}
