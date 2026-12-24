using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Abstract class for enumerating a subset of all terms.
/// </para>
/// <para>
/// Term enumerations are always ordered by <c>BytesRef.CompareTo</c>. Each term in the
/// enumeration is greater than all that precede it.
/// </para>
/// <para>
/// <i>Please note:</i> Consumers of this enum cannot call <c>seek()</c>, it is forward only;
/// it throws <see cref="NotSupportedException"/> when a seeking method is called.
/// </para>
/// </summary>
public abstract class FilteredTermsEnum : TermsEnum
{
    private BytesRef initialSeekTerm;
    private bool doSeek;
    /// <summary>
    /// Which term the enum is currently positioned to.
    /// </summary>
    protected BytesRef actualTerm;
    /// <summary>
    /// The delegate <see cref="TermsEnum"/>.
    /// </summary>
    protected readonly TermsEnum tenum;
    /// <summary>
    /// Return value, if term should be accepted or the iteration should <c>END</c>. The <c>*_SEEK</c> values denote, that after handling the current term the enum should call <see cref="NextSeekTerm"/> and step forward.
    /// </summary>
    /// <seealso cref="Accept(BytesRef)"/>
    protected enum AcceptStatus
    {
        /// <summary>
        /// Accept the term and position the enum at the next term.
        /// </summary>
        YES,
        /// <summary>
        /// Accept the term and advance (<see cref="FilteredTermsEnum.NextSeekTerm(BytesRef)"/>) to the next
        /// term.
        /// </summary>
        YES_AND_SEEK,
        /// <summary>
        /// Reject the term and position the enum at the next term.
        /// </summary>
        NO,
        /// <summary>
        /// Reject the term and advance (<see cref="FilteredTermsEnum.NextSeekTerm(BytesRef)"/>) to the next
        /// term.
        /// </summary>
        NO_AND_SEEK,
        /// <summary>
        /// Reject the term and stop enumerating.
        /// </summary>
        END
    }

    /// <summary>
    /// Return if term is accepted, not accepted or the iteration should ended (and possibly seek).
    /// </summary>
    protected abstract AcceptStatus Accept(BytesRef term);
    /// <summary>
    /// Creates a filtered <see cref="TermsEnum"/> on a terms enum.
    /// </summary>
    /// <param name="tenum">the terms enumeration to filter.</param>
    protected FilteredTermsEnum(TermsEnum tenum) : this(tenum, true)
    {
    }

    /// <summary>
    /// Creates a filtered <see cref="TermsEnum"/> on a terms enum.
    /// </summary>
    /// <param name="tenum">the terms enumeration to filter.</param>
    protected FilteredTermsEnum(TermsEnum tenum, bool startWithSeek)
    {
        if (Asserts.Enabled && !(tenum != null))
            throw new InvalidOperationException("tenum!=null");
        this.tenum = tenum;
        doSeek = startWithSeek;
    }

    /// <summary>
    /// <para>
    /// Use this method to set the initial <see cref="BytesRef"/> to seek before iterating. This is a
    /// convenience method for subclasses that do not override <see cref="NextSeekTerm"/>. If the initial
    /// seek term is <c>null</c> (default), the enum is empty.
    /// </para>
    /// <para>
    /// You can only use this method, if you keep the default implementation of <see cref="NextSeekTerm"/>.
    /// </para>
    /// </summary>
    protected void SetInitialSeekTerm(BytesRef term)
    {
        this.initialSeekTerm = term;
    }

    /// <summary>
    /// <para>
    /// On the first call to <see cref="Next"/> or if <see cref="Accept"/> returns <see cref="AcceptStatus.YES_AND_SEEK"/> or <see cref="AcceptStatus.NO_AND_SEEK"/>, this method will be called to
    /// eventually seek the underlying TermsEnum to a new position. On the first call, <c>currentTerm</c> will be <c>null</c>, later calls will provide the term the underlying enum is
    /// positioned at. This method returns per default only one time the initial seek term and then
    /// <c>null</c>, so no repositioning is ever done.
    /// </para>
    /// <para>
    /// Override this method, if you want a more sophisticated TermsEnum, that repositions the
    /// iterator during enumeration. If this method always returns <c>null</c> the enum is empty.
    /// </para>
    /// <para>
    /// <i>Please note:</i> This method should always provide a greater term than the last
    /// enumerated term, else the behaviour of this enum violates the contract for TermsEnums.
    /// </para>
    /// </summary>
    protected virtual BytesRef NextSeekTerm(BytesRef currentTerm)
    {
        BytesRef t = initialSeekTerm;
        initialSeekTerm = null;
        return t;
    }

    /// <summary>
    /// Returns the related attributes, the returned <see cref="AttributeSource"/> is shared with the
    /// delegate <c>TermsEnum</c>.
    /// </summary>
    public override AttributeSource Attributes()
    {
        return tenum.Attributes();
    }

    public override BytesRef Term()
    {
        return tenum.Term();
    }

    public override int DocFreq()
    {
        return tenum.DocFreq();
    }

    public override long TotalTermFreq()
    {
        return tenum.TotalTermFreq();
    }

    /// <summary>
    /// This enum does not support seeking!
    /// </summary>
    /// <exception cref="NotSupportedException">In general, subclasses do not support seeking.</exception>
    public override bool SeekExact(BytesRef term)
    {
        throw new NotSupportedException(GetType().GetName() + " does not support seeking");
    }

    /// <summary>
    /// This enum does not support seeking!
    /// </summary>
    /// <exception cref="NotSupportedException">In general, subclasses do not support seeking.</exception>
    public override IOBooleanSupplier PrepareSeekExact(BytesRef text)
    {
        throw new NotSupportedException(GetType().GetName() + " does not support seeking");
    }

    /// <summary>
    /// This enum does not support seeking!
    /// </summary>
    /// <exception cref="NotSupportedException">In general, subclasses do not support seeking.</exception>
    public override TermsEnum.SeekStatus SeekCeil(BytesRef term)
    {
        throw new NotSupportedException(GetType().GetName() + " does not support seeking");
    }

    /// <summary>
    /// This enum does not support seeking!
    /// </summary>
    /// <exception cref="NotSupportedException">In general, subclasses do not support seeking.</exception>
    public override void SeekExact(long ord)
    {
        throw new NotSupportedException(GetType().GetName() + " does not support seeking");
    }

    public override long Ord()
    {
        return tenum.Ord();
    }

    public override PostingsEnum Postings(PostingsEnum reuse, int flags)
    {
        return tenum.Postings(reuse, flags);
    }

    public override ImpactsEnum Impacts(int flags)
    {
        return tenum.Impacts(flags);
    }

    /// <summary>
    /// This enum does not support seeking!
    /// </summary>
    /// <exception cref="NotSupportedException">In general, subclasses do not support seeking.</exception>
    public override void SeekExact(BytesRef term, TermState state)
    {
        throw new NotSupportedException(GetType().GetName() + " does not support seeking");
    }

    /// <summary>
    /// Returns the filtered enums term state
    /// </summary>
    public override TermState TermState()
    {
        if (Asserts.Enabled && !(tenum != null))
            throw new InvalidOperationException("tenum!=null");
        return tenum.TermState();
    }

    public override BytesRef Next()
    {
        // System.out.println("FTE.next doSeek=" + doSeek);
        // new Throwable().printStackTrace(System.out);
        for (; ; )
        {
            // Seek or forward the iterator
            if (doSeek)
            {
                doSeek = false;
                BytesRef t = NextSeekTerm(actualTerm);
                // System.out.println("  seek to t=" + (t == null ? "null" : t.utf8ToString()) + " tenum=" +
                // tenum);
                // Make sure we always seek forward:
                if (Asserts.Enabled && !(actualTerm == null || t == null || t.CompareTo(actualTerm) > 0))
                    throw new InvalidOperationException("curTerm=" + actualTerm + " seekTerm=" + t);
                if (t == null || tenum.SeekCeil(t) == SeekStatus.END)
                {
                    // no more terms to seek to or enum exhausted
                    // System.out.println("  return null");
                    return null;
                }

                actualTerm = tenum.Term(); // System.out.println("  got term=" + actualTerm.utf8ToString());
            }
            else
            {
                actualTerm = tenum.Next();
                if (actualTerm == null)
                {
                    // enum exhausted
                    return null;
                }
            }

            // check if term is accepted
            switch (Accept(actualTerm))
            {
                case AcceptStatus.YES_AND_SEEK:
                    doSeek = true;
                    return actualTerm;
                case AcceptStatus.YES:
                    // term accepted
                    return actualTerm;
                case AcceptStatus.NO_AND_SEEK:
                    // invalid term, seek next time
                    doSeek = true;
                    break;
                case AcceptStatus.END:
                    // we are supposed to end the enum
                    return null;
                case AcceptStatus.NO:
                    // we just iterate again
                    break;
            }
        }
    }
}
