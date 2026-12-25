using Lucene.Search;

namespace Lucene.Tests.Search;

internal class AssertingMatchesIterator : IMatchesIterator
{
    private readonly IMatchesIterator @in;
    private State state = State.Unpositioned;
    private enum State
    {
        Unpositioned,
        Iterating,
        Exhausted
    }

    internal AssertingMatchesIterator(IMatchesIterator @in)
    {
        this.@in = @in;
    }

    public virtual bool Next()
    {
        if (Asserts.Enabled && !(state != State.Exhausted))
            throw new InvalidOperationException(Convert.ToString(state));
        bool more = @in.Next();
        if (more == false)
        {
            state = State.Exhausted;
        }
        else
        {
            state = State.Iterating;
        }

        return more;
    }

    public virtual int StartPosition()
    {
        if (Asserts.Enabled && !(state == State.Iterating))
            throw new InvalidOperationException(Convert.ToString(state));
        return @in.StartPosition();
    }

    public virtual int EndPosition()
    {
        if (Asserts.Enabled && !(state == State.Iterating))
            throw new InvalidOperationException(Convert.ToString(state));
        return @in.EndPosition();
    }

    public virtual int StartOffset()
    {
        if (Asserts.Enabled && !(state == State.Iterating))
            throw new InvalidOperationException(Convert.ToString(state));
        return @in.StartOffset();
    }

    public virtual int EndOffset()
    {
        if (Asserts.Enabled && !(state == State.Iterating))
            throw new InvalidOperationException(Convert.ToString(state));
        return @in.EndOffset();
    }

    public virtual IMatchesIterator GetSubMatches()
    {
        if (Asserts.Enabled && !(state == State.Iterating))
            throw new InvalidOperationException(Convert.ToString(state));
        return @in.GetSubMatches();
    }

    public virtual Query GetQuery()
    {
        if (Asserts.Enabled && !(state == State.Iterating))
            throw new InvalidOperationException(Convert.ToString(state));
        return @in.GetQuery();
    }
}
