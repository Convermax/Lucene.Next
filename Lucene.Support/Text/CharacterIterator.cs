namespace Lucene.Support;

public abstract class CharacterIterator : ICloneable
{
    public static char Done => '\uFFFF';
    public abstract char Current();
    public abstract char First();
    public abstract int GetBeginIndex();
    public abstract int GetEndIndex();
    public abstract char Next();
    public virtual object Clone()
    {
        return MemberwiseClone();
    }
}
