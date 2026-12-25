using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Implements a <see cref="TermsEnum"/> wrapping a provided <see cref="SortedSetDocValues"/>.
/// </summary>
internal class SortedSetDocValuesTermsEnum : BaseTermsEnum
{
    private readonly SortedSetDocValues values;
    private long currentOrd = -1;
    private readonly BytesRefBuilder scratch;
    /// <summary>
    /// Creates a new TermsEnum over the provided values
    /// </summary>
    public SortedSetDocValuesTermsEnum(SortedSetDocValues values)
    {
        this.values = values;
        scratch = new BytesRefBuilder();
    }

    public override TermsEnum.SeekStatus SeekCeil(BytesRef text)
    {
        long ord = values.LookupTerm(text);
        if (ord >= 0)
        {
            currentOrd = ord;
            scratch.CopyBytes(text);
            return SeekStatus.Found;
        }
        else
        {
            currentOrd = -ord - 1;
            if (currentOrd == values.ValueCount)
            {
                return SeekStatus.End;
            }
            else
            {
                // TODO: hmm can we avoid this "extra" lookup?:
                scratch.CopyBytes(values.LookupOrd(currentOrd));
                return SeekStatus.NotFound;
            }
        }
    }

    public override bool SeekExact(BytesRef text)
    {
        long ord = values.LookupTerm(text);
        if (ord >= 0)
        {
            currentOrd = ord;
            scratch.CopyBytes(text);
            return true;
        }
        else
        {
            return false;
        }
    }

    public override void SeekExact(long ord)
    {
        if (Asserts.Enabled && !(ord >= 0 && ord < values.ValueCount))
            throw new InvalidOperationException("ord>=0&&ord<values.GetValueCount()");
        currentOrd = (int)ord;
        scratch.CopyBytes(values.LookupOrd(currentOrd));
    }

    public override BytesRef Next()
    {
        currentOrd++;
        if (currentOrd >= values.ValueCount)
        {
            return null;
        }

        scratch.CopyBytes(values.LookupOrd(currentOrd));
        return scratch.Get();
    }

    public override BytesRef Term => scratch.Get();

    public override long Ord => currentOrd;

    public override int DocFreq
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public override long TotalTermFreq
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
    {
        throw new NotSupportedException();
    }

    public override ImpactsEnum GetImpacts(int flags)
    {
        throw new NotSupportedException();
    }

    public override void SeekExact(BytesRef term, TermState state)
    {
        if (Asserts.Enabled && !(state != null && state is OrdTermState))
            throw new InvalidOperationException("state!=null&&stateisOrdTermState");
        this.SeekExact(((OrdTermState)state).Ord);
    }

    public override TermState GetTermState()
    {
        OrdTermState state = new OrdTermState();
        state.Ord = currentOrd;
        return state;
    }
}
