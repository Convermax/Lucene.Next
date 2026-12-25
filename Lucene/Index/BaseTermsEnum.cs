using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// A base TermsEnum that adds default implementations for
///
/// <list type="bullet">
/// <item><description><c>Attributes</c></description></item>
/// <item><description><c>GetTermState()</c></description></item>
/// <item><description><c>SeekExact(BytesRef)</c></description></item>
/// <item><description><c>SeekExact(BytesRef, TermState)</c></description></item>
/// </list>
///
/// In some cases, the default implementation may be slow and consume huge memory, so subclass SHOULD
/// have its own implementation if possible.
/// </summary>
public abstract class BaseTermsEnum : TermsEnum
{
    private AttributeSource atts = null;
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected BaseTermsEnum() : base()
    {
    }

    public override TermState GetTermState()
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
        return SeekCeil(text) == SeekStatus.Found;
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

    public override AttributeSource Attributes
    {
        get
        {
            if (atts == null)
            {
                atts = new AttributeSource();
            }

            return atts;
        }
    }
}
