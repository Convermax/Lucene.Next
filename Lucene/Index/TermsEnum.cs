using Lucene.Store;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Index;
public abstract class TermsEnum : BytesRefIterator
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
    public abstract AttributeSource Attributes();
    /// <summary>
    /// Represents returned result from {@link #seekCeil}.
    /// </summary>
    public enum SeekStatus
    {
        /// <summary>
        /// The term was not found, and the end of iteration was hit.
        /// </summary>
        END,
        /// <summary>
        /// The precise term was found.
        /// </summary>
        FOUND,
        /// <summary>
        /// A different term was found after the requested term
        /// </summary>
        NOT_FOUND
    }

    /// <summary>
    /// Attempts to seek to the exact term, returning true if the term is found. If this returns false,
    /// the enum is unpositioned. For some codecs, seekExact may be substantially faster than {@link
    /// #seekCeil}.
    /// </summary>
    /// <returns>true if the term is found; return false if the enum is unpositioned.</returns>
    public abstract bool SeekExact(BytesRef text);
    /// <summary>
    /// Two-phase {@link #seekExact}. The first phase typically calls {@link IndexInput#prefetch} on
    /// the right range of bytes under the hood, while the second phase {@link IOBooleanSupplier#get()}
    /// actually seeks the term within these bytes. This can be used to parallelize I/O across multiple
    /// terms by calling {@link #prepareSeekExact} on multiple terms enums before calling {@link
    /// IOBooleanSupplier#get()}.
    /// 
    /// <p><b>NOTE</b>: It is illegal to call other methods on this {@link TermsEnum} after calling
    /// this method until {@link IOBooleanSupplier#get()} is called.
    /// 
    /// <p><b>NOTE</b>: This may return {@code null} if this {@link TermsEnum} can identify that the
    /// term may not exist without performing any I/O.
    /// 
    /// <p><b>NOTE</b>: The returned {@link IOBooleanSupplier} must be consumed in the same thread.
    /// </summary>
    public abstract IOBooleanSupplier PrepareSeekExact(BytesRef text);
    /// <summary>
    /// Seeks to the specified term, if it exists, or to the next (ceiling) term. Returns SeekStatus to
    /// indicate whether exact term was found, a different term was found, or EOF was hit. The target
    /// term may be before or after the current term. If this returns SeekStatus.END, the enum is
    /// unpositioned.
    /// </summary>
    public abstract Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text);
    /// <summary>
    /// Seeks to the specified term by ordinal (position) as previously returned by {@link #ord}. The
    /// target ord may be before or after the current ord, and must be within bounds.
    /// </summary>
    public abstract void SeekExact(long ord);
    /// <summary>
    /// Expert: Seeks a specific position by {@link TermState} previously obtained from {@link
    /// #termState()}. Callers should maintain the {@link TermState} to use this method. Low-level
    /// implementations may position the TermsEnum without re-seeking the term dictionary.
    /// 
    /// <p>Seeking by {@link TermState} should only be used iff the state was obtained from the same
    /// {@link TermsEnum} instance.
    /// 
    /// <p>NOTE: Using this method with an incompatible {@link TermState} might leave this {@link
    /// TermsEnum} in undefined state. On a segment level {@link TermState} instances are compatible
    /// only iff the source and the target {@link TermsEnum} operate on the same field. If operating on
    /// segment level, TermState instances must not be used across segments.
    /// 
    /// <p>NOTE: A seek by {@link TermState} might not restore the {@link AttributeSource}'s state.
    /// {@link AttributeSource} states must be maintained separately if this method is used.
    /// </summary>
    /// <param name = "term">the term the TermState corresponds to</param>
    /// <param name = "state">the {@link TermState}</param>
    public abstract void SeekExact(BytesRef term, TermState state);
    /// <summary>
    /// Returns current term. Do not call this when the enum is unpositioned.
    /// </summary>
    public abstract BytesRef Term();
    /// <summary>
    /// Returns ordinal position for current term. This is an optional method (the codec may throw
    /// {@link UnsupportedOperationException}). Do not call this when the enum is unpositioned.
    /// </summary>
    public abstract long Ord();
    /// <summary>
    /// Returns the number of documents containing the current term. Do not call this when the enum is
    /// unpositioned. {@link SeekStatus#END}.
    /// </summary>
    public abstract int DocFreq();
    /// <summary>
    /// Returns the total number of occurrences of this term across all documents (the sum of the
    /// freq() for each doc that has this term). Note that, like other term measures, this measure does
    /// not take deleted documents into account.
    /// </summary>
    public abstract long TotalTermFreq();
    /// <summary>
    /// Get {@link PostingsEnum} for the current term. Do not call this when the enum is unpositioned.
    /// This method will not return null.
    /// 
    /// <p><b>NOTE</b>: the returned iterator may return deleted documents, so deleted documents have
    /// to be checked on top of the {@link PostingsEnum}.
    /// 
    /// <p>Use this method if you only require documents and frequencies, and do not need any proximity
    /// data. This method is equivalent to {@link #postings(PostingsEnum, int) postings(reuse,
    /// PostingsEnum.FREQS)}
    /// </summary>
    /// <param name = "reuse">pass a prior PostingsEnum for possible reuse</param>
    /// <remarks>@see#postings(PostingsEnum, int)</remarks>
    public PostingsEnum Postings(PostingsEnum reuse)
    {
        return Postings(reuse, PostingsEnum.FREQS);
    }

    /// <summary>
    /// Get {@link PostingsEnum} for the current term, with control over whether freqs, positions,
    /// offsets or payloads are required. Do not call this when the enum is unpositioned. This method
    /// will not return null.
    /// 
    /// <p><b>NOTE</b>: the returned iterator may return deleted documents, so deleted documents have
    /// to be checked on top of the {@link PostingsEnum}.
    /// </summary>
    /// <param name = "reuse">pass a prior PostingsEnum for possible reuse</param>
    /// <param name = "flags">specifies which optional per-document values you require; see {@link
    ///     PostingsEnum#FREQS}</param>
    public abstract PostingsEnum Postings(PostingsEnum reuse, int flags);
    /// <summary>
    /// Return a {@link ImpactsEnum}.
    /// </summary>
    /// <remarks>@see#postings(PostingsEnum, int)</remarks>
    public abstract ImpactsEnum Impacts(int flags);
    /// <summary>
    /// Expert: Returns the TermsEnums internal state to position the TermsEnum without re-seeking the
    /// term dictionary.
    /// 
    /// <p>NOTE: A seek by {@link TermState} might not capture the {@link AttributeSource}'s state.
    /// Callers must maintain the {@link AttributeSource} states separately
    /// </summary>
    /// <remarks>
    /// @seeTermState
    /// @see#seekExact(BytesRef, TermState)
    /// </remarks>
    public abstract TermState TermState();
    /// <summary>
    /// Expert: prefer using seekExact() to seekCeil().
    /// 
    /// <p>This is consumed within Lucene when performing key lookups for update and delete operations.
    /// Override this for implementations that use an approximate membership filter to ensure that the
    /// membership filter is consulted.
    /// </summary>
    public virtual bool PreferSeekExact()
    {
        return false;
    }

    /// <summary>
    /// An empty TermsEnum for quickly returning an empty instance e.g. in {@link
    /// lucene.search.MultiTermQuery}
    /// 
    /// <p><em>Please note:</em> This enum should be unmodifiable, but it is currently possible to add
    /// Attributes to it. This should not be a problem, as the enum is always empty and the existence
    /// of unused Attributes does not matter.
    /// </summary>
     // Avoid refactoring that results in a dependency on a subclass, like
    // BaseTermsEnum. See: https://github.com/apache/lucene/issues/15317
    public static readonly Lucene.Index.TermsEnum EMPTY = new AnonymousLuceneIndexTermsEnum();
    private sealed class AnonymousLuceneIndexTermsEnum : Lucene.Index.TermsEnum
    {
        private AttributeSource atts;
        public override AttributeSource Attributes()
        {
            if (atts == null)
            {
                atts = new AttributeSource();
            }

            return atts;
        }

        public override bool SeekExact(BytesRef text)
        {
            return SeekCeil(text) == SeekStatus.FOUND;
        }

        public override IOBooleanSupplier PrepareSeekExact(BytesRef text)
        {
            return IOBooleanSupplier.ToSupplier(() => SeekExact(text));
        }

        public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef term)
        {
            return SeekStatus.END;
        }

        public override void SeekExact(long ord)
        {
        }

        public override BytesRef Term()
        {
            throw new InvalidOperationException("this method should never be called");
        }

        public override int DocFreq()
        {
            throw new InvalidOperationException("this method should never be called");
        }

        public override long TotalTermFreq()
        {
            throw new InvalidOperationException("this method should never be called");
        }

        public override long Ord()
        {
            throw new InvalidOperationException("this method should never be called");
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            throw new InvalidOperationException("this method should never be called");
        }

        public override ImpactsEnum Impacts(int flags)
        {
            throw new InvalidOperationException("this method should never be called");
        }

        public override BytesRef Next()
        {
            return null;
        }

        public override TermState TermState()
        {
            throw new InvalidOperationException("this method should never be called");
        }

        public override void SeekExact(BytesRef term, TermState state)
        {
            throw new InvalidOperationException("this method should never be called");
        }
    }

    public abstract Lucene.Util.BytesRef Next();
}