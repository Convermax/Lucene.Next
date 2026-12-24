using Lucene.Util;

namespace Lucene.Index;

public abstract class BaseTermsEnum : Lucene.Index.TermsEnum
{
    private AttributeSource atts = null;
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected BaseTermsEnum() : base()
    {
    }

    public override TermState TermState()
    {
        return new AnonymousTermState();
    }

    private sealed class AnonymousTermState : TermState
    {
        public override void CopyFrom(TermState other)
        {
            throw new NotSupportedException();
        }
    }

    public override bool SeekExact(BytesRef text)
    {
        return SeekCeil(text) == SeekStatus.FOUND;
    }

    public override IOBooleanSupplier PrepareSeekExact(BytesRef text)
    {
        return IOBooleanSupplier.ToSupplier(() => SeekExact(text));
    }

    public override void SeekExact(BytesRef term, TermState state)
    {
        if (!SeekExact(term))
        {
            throw new ArgumentException("term=" + term + " does not exist");
        }
    }

    public override AttributeSource Attributes()
    {
        if (atts == null)
        {
            atts = new AttributeSource();
        }

        return atts;
    }
}
