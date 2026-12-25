using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Iterator to seek (<c>SeekCeil(BytesRef)</c>, <c>SeekExact(BytesRef)</c>) or step through
/// (<c>Next</c> terms to obtain frequency information (<c>DocFreq</c>), <see cref="PostingsEnum"/> or
/// <see cref="PostingsEnum"/> for the current term (<c>Postings</c>.
/// </para>
/// <para>
/// Term enumerations are always ordered by BytesRef.compareTo, which is Unicode sort order if the
/// terms are UTF-8 bytes. Each term in the enumeration is greater than the one before it.
/// </para>
/// <para>
/// The TermsEnum is unpositioned when you first obtain it and you must first successfully call
/// <c>Next</c> or one of the <c>seek</c> methods.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class TermsEnum : IBytesRefIterator
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected TermsEnum()
    {
    }

    /// <summary>
    /// Returns the related attributes.
    /// </summary>
    public abstract AttributeSource Attributes { get; }
    /// <summary>
    /// Represents returned result from <see cref="SeekCeil"/>.
    /// </summary>
    public enum SeekStatus
    {
        /// <summary>
        /// The term was not found, and the end of iteration was hit.
        /// </summary>
        End,
        /// <summary>
        /// The precise term was found.
        /// </summary>
        Found,
        /// <summary>
        /// A different term was found after the requested term
        /// </summary>
        NotFound
    }

    /// <summary>
    /// Attempts to seek to the exact term, returning true if the term is found. If this returns false,
    /// the enum is unpositioned. For some codecs, seekExact may be substantially faster than <see cref="SeekCeil"/>.
    /// </summary>
    /// <returns>true if the term is found; return false if the enum is unpositioned.</returns>
    public abstract bool SeekExact(BytesRef text);
    /// <summary>
    /// <para>
    /// Two-phase <see cref="SeekExact(long)"/>. The first phase typically calls <see cref="Lucene.Store.IndexInput.Prefetch"/> on
    /// the right range of bytes under the hood, while the second phase <c>IOBooleanSupplier.Get()</c>
    /// actually seeks the term within these bytes. This can be used to parallelize I/O across multiple
    /// terms by calling <see cref="PrepareSeekExact"/> on multiple terms enums before calling <c>IOBooleanSupplier.Get()</c>.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: It is illegal to call other methods on this <see cref="TermsEnum"/> after calling
    /// this method until <c>IOBooleanSupplier.Get()</c> is called.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: This may return <c>null</c> if this <see cref="TermsEnum"/> can identify that the
    /// term may not exist without performing any I/O.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: The returned <see cref="IOBooleanSupplier"/> must be consumed in the same thread.
    /// </para>
    /// </summary>
    public abstract IOBooleanSupplier PrepareSeekExact(BytesRef text);
    /// <summary>
    /// Seeks to the specified term, if it exists, or to the next (ceiling) term. Returns SeekStatus to
    /// indicate whether exact term was found, a different term was found, or EOF was hit. The target
    /// term may be before or after the current term. If this returns SeekStatus.END, the enum is
    /// unpositioned.
    /// </summary>
    public abstract TermsEnum.SeekStatus SeekCeil(BytesRef text);
    /// <summary>
    /// Seeks to the specified term by ordinal (position) as previously returned by <see cref="Ord"/>. The
    /// target ord may be before or after the current ord, and must be within bounds.
    /// </summary>
    public abstract void SeekExact(long ord);
    /// <summary>
    /// <para>
    /// Expert: Seeks a specific position by <see cref="Lucene.Index.TermState"/> previously obtained from <see cref="GetTermState()"/>. Callers should maintain the <see cref="Lucene.Index.TermState"/> to use this method. Low-level
    /// implementations may position the TermsEnum without re-seeking the term dictionary.
    /// </para>
    /// <para>
    /// Seeking by <see cref="Lucene.Index.TermState"/> should only be used iff the state was obtained from the same
    /// <see cref="TermsEnum"/> instance.
    /// </para>
    /// <para>
    /// NOTE: Using this method with an incompatible <see cref="Lucene.Index.TermState"/> might leave this <see cref="TermsEnum"/> in undefined state. On a segment level <see cref="Lucene.Index.TermState"/> instances are compatible
    /// only iff the source and the target <see cref="TermsEnum"/> operate on the same field. If operating on
    /// segment level, TermState instances must not be used across segments.
    /// </para>
    /// <para>
    /// NOTE: A seek by <see cref="Lucene.Index.TermState"/> might not restore the <see cref="AttributeSource"/>'s state.
    /// <see cref="AttributeSource"/> states must be maintained separately if this method is used.
    /// </para>
    /// </summary>
    /// <param name="term">the term the TermState corresponds to</param>
    /// <param name="state">the <see cref="Lucene.Index.TermState"/></param>
    public abstract void SeekExact(BytesRef term, TermState state);
    /// <summary>
    /// Returns current term. Do not call this when the enum is unpositioned.
    /// </summary>
    public abstract BytesRef Term { get; }
    /// <summary>
    /// Returns ordinal position for current term. This is an optional method (the codec may throw
    /// <see cref="NotSupportedException"/>). Do not call this when the enum is unpositioned.
    /// </summary>
    public abstract long Ord { get; }
    /// <summary>
    /// Returns the number of documents containing the current term. Do not call this when the enum is
    /// unpositioned. <see cref="SeekStatus.End"/>.
    /// </summary>
    public abstract int DocFreq { get; }
    /// <summary>
    /// Returns the total number of occurrences of this term across all documents (the sum of the
    /// Freq for each doc that has this term). Note that, like other term measures, this measure does
    /// not take deleted documents into account.
    /// </summary>
    public abstract long TotalTermFreq { get; }
    /// <summary>
    /// <para>
    /// Get <see cref="PostingsEnum"/> for the current term. Do not call this when the enum is unpositioned.
    /// This method will not return null.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: the returned iterator may return deleted documents, so deleted documents have
    /// to be checked on top of the <see cref="PostingsEnum"/>.
    /// </para>
    /// <para>
    /// Use this method if you only require documents and frequencies, and do not need any proximity
    /// data. This method is equivalent to <see cref="GetPostings(PostingsEnum, int)">postings(reuse, PostingsEnum.FREQS)</see>
    /// </para>
    /// </summary>
    /// <param name="reuse">pass a prior PostingsEnum for possible reuse</param>
    /// <seealso cref="GetPostings(PostingsEnum, int)"/>
    public PostingsEnum GetPostings(PostingsEnum reuse)
    {
        return GetPostings(reuse, PostingsEnum.Freqs);
    }

    /// <summary>
    /// <para>
    /// Get <see cref="PostingsEnum"/> for the current term, with control over whether freqs, positions,
    /// offsets or payloads are required. Do not call this when the enum is unpositioned. This method
    /// will not return null.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: the returned iterator may return deleted documents, so deleted documents have
    /// to be checked on top of the <see cref="PostingsEnum"/>.
    /// </para>
    /// </summary>
    /// <param name="reuse">pass a prior PostingsEnum for possible reuse</param>
    /// <param name="flags">specifies which optional per-document values you require; see <see cref="PostingsEnum.Freqs"/></param>
    public abstract PostingsEnum GetPostings(PostingsEnum reuse, int flags);
    /// <summary>
    /// Return a <see cref="ImpactsEnum"/>.
    /// </summary>
    /// <seealso cref="GetPostings(PostingsEnum, int)"/>
    public abstract ImpactsEnum GetImpacts(int flags);
    /// <summary>
    /// <para>
    /// Expert: Returns the TermsEnums internal state to position the TermsEnum without re-seeking the
    /// term dictionary.
    /// </para>
    /// <para>
    /// NOTE: A seek by <see cref="Lucene.Index.TermState"/> might not capture the <see cref="AttributeSource"/>'s state.
    /// Callers must maintain the <see cref="AttributeSource"/> states separately
    /// </para>
    /// </summary>
    /// <seealso cref="Lucene.Index.TermState"/>
    /// <seealso cref="SeekExact(BytesRef, TermState)"/>
    public abstract TermState GetTermState();
    /// <summary>
    /// <para>
    /// Expert: prefer using seekExact() to seekCeil().
    /// </para>
    /// <para>
    /// This is consumed within Lucene when performing key lookups for update and delete operations.
    /// Override this for implementations that use an approximate membership filter to ensure that the
    /// membership filter is consulted.
    /// </para>
    /// </summary>
    public virtual bool PreferSeekExact => false;

    // Avoid refactoring that results in a dependency on a subclass, like
    // BaseTermsEnum. See: https://github.com/apache/lucene/issues/15317
    /// <summary>
    /// <para>
    /// An empty TermsEnum for quickly returning an empty instance e.g. in <c>lucene.search.MultiTermQuery</c>
    /// </para>
    /// <para>
    /// <i>Please note:</i> This enum should be unmodifiable, but it is currently possible to add
    /// Attributes to it. This should not be a problem, as the enum is always empty and the existence
    /// of unused Attributes does not matter.
    /// </para>
    /// </summary>
    // Avoid refactoring that results in a dependency on a subclass, like
    // BaseTermsEnum. See: https://github.com/apache/lucene/issues/15317
    public static readonly TermsEnum Empty = new AnonymousTermsEnum();
    private sealed class AnonymousTermsEnum : TermsEnum
    {
        private AttributeSource atts;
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

        public override bool SeekExact(BytesRef text)
        {
            return SeekCeil(text) == SeekStatus.Found;
        }

        public override IOBooleanSupplier PrepareSeekExact(BytesRef text)
        {
            return IOBooleanSupplier.ToSupplier(() => SeekExact(text));
        }

        public override TermsEnum.SeekStatus SeekCeil(BytesRef term)
        {
            return SeekStatus.End;
        }

        public override void SeekExact(long ord)
        {
        }

        public override BytesRef Term
        {
            get
            {
                throw new InvalidOperationException("this method should never be called");
            }
        }

        public override int DocFreq
        {
            get
            {
                throw new InvalidOperationException("this method should never be called");
            }
        }

        public override long TotalTermFreq
        {
            get
            {
                throw new InvalidOperationException("this method should never be called");
            }
        }

        public override long Ord
        {
            get
            {
                throw new InvalidOperationException("this method should never be called");
            }
        }

        public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
        {
            throw new InvalidOperationException("this method should never be called");
        }

        public override ImpactsEnum GetImpacts(int flags)
        {
            throw new InvalidOperationException("this method should never be called");
        }

        public override BytesRef Next()
        {
            return null;
        }

        public override TermState GetTermState()
        {
            throw new InvalidOperationException("this method should never be called");
        }

        public override void SeekExact(BytesRef term, TermState state)
        {
            throw new InvalidOperationException("this method should never be called");
        }
    }

    public abstract BytesRef Next();
}
