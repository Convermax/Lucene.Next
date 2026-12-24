namespace Lucene.Support;

public class PrimitiveIterator
{
    public abstract class OfInt
    {
        public virtual int Next()
        {
            return NextInt();
        }

        public abstract bool HasNext();

        public abstract int NextInt();
    }
}
