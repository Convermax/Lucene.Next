namespace Lucene.Support;

public abstract class CharacterIterator : ICloneable
{
    public const char Done = '\uFFFF';
    public abstract char Current { get; }
    public abstract char First();
    public abstract char Last();
    public abstract char Next();
    public abstract char Previous();
    public abstract char SetIndex(int position);
    public abstract int BeginIndex { get; }
    public abstract int EndIndex { get; }
    public abstract int Index { get; }

    public virtual object Clone()
    {
        return MemberwiseClone();
    }
}
