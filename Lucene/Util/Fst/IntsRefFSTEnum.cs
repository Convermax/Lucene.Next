namespace Lucene.Util.Fst;

/// <summary>
/// Enumerates all input (IntsRef) + output pairs in an FST.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class IntsRefFSTEnum<T> : FSTEnum<T>
    where T : class
{
    private readonly IntsRef current = new IntsRef(10);
    private readonly InputOutput<T> result = new InputOutput<T>();
    private IntsRef target;
    /// <summary>
    /// Holds a single input (IntsRef) + output pair.
    /// </summary>
    public class InputOutput<T>
    {
        public IntsRef Input;
        public T Output;
    }

    /// <summary>
    /// doFloor controls the behavior of advance: if it's true doFloor is true, advance positions to
    /// the biggest term before target.
    /// </summary>
    public IntsRefFSTEnum(FST<T> fst) : base(fst)
    {
        result.Input = current;
        current.Offset = 1;
    }

    public InputOutput<T> Current => result;

    public InputOutput<T> Next()
    {
        // System.out.println("  enum.next");
        DoNext();
        return SetResult();
    }

    /// <summary>
    /// Seeks to smallest term that's &gt;= target.
    /// </summary>
    public InputOutput<T> SeekCeil(IntsRef target)
    {
        this.target = target;
        targetLength = target.Length;
        base.DoSeekCeil();
        return SetResult();
    }

    /// <summary>
    /// Seeks to biggest term that's &lt;= target.
    /// </summary>
    public InputOutput<T> SeekFloor(IntsRef target)
    {
        this.target = target;
        targetLength = target.Length;
        base.DoSeekFloor();
        return SetResult();
    }

    /// <summary>
    /// Seeks to exactly this term, returning null if the term doesn't exist. This is faster than using
    /// <see cref="SeekFloor"/> or <see cref="SeekCeil"/> because it short-circuits as soon the match is not
    /// found.
    /// </summary>
    public InputOutput<T> SeekExact(IntsRef target)
    {
        this.target = target;
        targetLength = target.Length;
        if (DoSeekExact())
        {
            if (Asserts.Enabled && !(upto == 1 + target.Length))
                throw new InvalidOperationException("upto==1+target.length");
            return SetResult();
        }
        else
        {
            return null;
        }
    }

    protected override int TargetLabel
    {
        get
        {
            if (upto - 1 == target.Length)
            {
                return FST.EndLabel;
            }
            else
            {
                return target.Ints[target.Offset + upto - 1];
            }
        }
    }

    protected override int CurrentLabel
    {
        get
        {
            // current.offset fixed at 1
            return current.Ints[upto];
        }
        set => current.Ints[upto] = value;
    }

    protected override void Grow()
    {
        current.Ints = ArrayUtil.Grow(current.Ints, upto + 1);
    }

    private InputOutput<T> SetResult()
    {
        if (upto == 0)
        {
            return null;
        }
        else
        {
            current.Length = upto - 1;
            result.Output = output[upto];
            return result;
        }
    }
}
