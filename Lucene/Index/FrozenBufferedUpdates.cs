using Lucene.Search;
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
internal sealed class FrozenBufferedUpdates
{
    /* NOTE: we now apply this frozen packet immediately on creation, yet this process is heavy, and runs
     * in multiple threads, and this compression is sizable (~8.3% of the original size), so it's important
     * we run this before applying the deletes/updates. */
    /* Query we often undercount (say 24 bytes), plus int. */
    internal static readonly int BYTES_PER_DEL_QUERY = RamUsageEstimator.NUM_BYTES_OBJECT_REF + sizeof(int) + 24;
    // Terms, in sorted order:
    internal readonly PrefixCodedTerms deleteTerms;
    // Parallel array of deleted query, and the docIDUpto for each
    internal readonly Query[] deleteQueries;
    internal readonly int[] deleteQueryLimits;
    /// <summary>
    /// Counts down once all deletes/updates have been applied
    /// </summary>
    public readonly CountDownLatch applied = new CountDownLatch(1);
    private readonly System.Threading.Lock applyLock = new System.Threading.Lock();
    private readonly IDictionary<string, FieldUpdatesBuffer> fieldUpdates;
    /// <summary>
    /// How many total documents were deleted/updated.
    /// </summary>
    public long totalDelCount;
    private readonly int fieldUpdatesCount;
    internal readonly int bytesUsed;
    // assigned by BufferedUpdatesStream once pushed
    private long delGen = -1;
    // non-null iff this frozen packet represents
    internal readonly SegmentCommitInfo privateSegment;
    // a segment private deletes. in that case is should
    // only have Queries and doc values updates
    private readonly InfoStream infoStream;
    public FrozenBufferedUpdates(InfoStream infoStream, BufferedUpdates updates, SegmentCommitInfo privateSegment)
    {
        this.infoStream = infoStream;
        this.privateSegment = privateSegment;
        if (Asserts.Enabled && !(privateSegment == null || updates.deleteTerms.IsEmpty()))
            throw new InvalidOperationException("segment private packet should only have del queries");
        PrefixCodedTerms.Builder builder = new PrefixCodedTerms.Builder();
        updates.deleteTerms.ForEachOrdered<BytesRef>(((term, _) => builder.Add(term)));
        deleteTerms = builder.Finish();
        deleteQueries = new Query[updates.deleteQueries.Count];
        deleteQueryLimits = new int[updates.deleteQueries.Count];
        int upto = 0;
        foreach (KeyValuePair<Query, int> ent in updates.deleteQueries.EntrySet())
        {
            deleteQueries[upto] = ent.GetKey();
            deleteQueryLimits[upto] = ent.GetValue();
            upto++;
        }

        // TODO if a Term affects multiple fields, we could keep the updates key'd by Term
        // so that it maps to all fields it affects, sorted by their docUpto, and traverse
        // that Term only once, applying the update to all fields that still need to be
        // updated.
        updates.fieldUpdates.Values().ForEach(v => v.Finish());
        this.fieldUpdates = Map.CopyOf(updates.fieldUpdates);
        this.fieldUpdatesCount = updates.numFieldUpdates.Get();
        bytesUsed = (int)(((deleteTerms.RamBytesUsed() + deleteQueries.Length * (long)(BYTES_PER_DEL_QUERY)) + updates.fieldUpdatesBytesUsed.Get()));
        if (infoStream != null && infoStream.IsEnabled("BD"))
        {
            infoStream.Message("BD", String.Format(Locale.ROOT, "compressed {0} to {1} bytes ({2:F2}%) for deletes/updates; private segment {3}", updates.RamBytesUsed(), bytesUsed, 100.0 * bytesUsed / updates.RamBytesUsed(), privateSegment));
        }
    }

    /// <summary>
    /// Tries to lock this buffered update instance
    /// </summary>
    /// <returns>true if the lock was successfully acquired. otherwise false.</returns>
    internal bool TryLock()
    {
        return applyLock.TryLock();
    }

    /// <summary>
    /// locks this buffered update instance
    /// </summary>
    internal void Lock()
    {
        applyLock.Lock();
    }

    /// <summary>
    /// Releases the lock of this buffered update instance
    /// </summary>
    internal void Unlock()
    {
        applyLock.Unlock();
    }

    /// <summary>
    /// Returns true iff this buffered updates instance was already applied
    /// </summary>
    internal bool IsApplied()
    {
        if (Asserts.Enabled && !(applyLock.IsHeldByCurrentThread()))
            throw new InvalidOperationException("applyLock.IsHeldByCurrentThread()");
        return applied.GetCount() == 0;
    }

    /// <summary>
    /// Applies pending delete-by-term, delete-by-query and doc values updates to all segments in the
    /// index, returning the number of new deleted or updated documents.
    /// </summary>
    internal long Apply(BufferedUpdatesStream.SegmentState[] segStates)
    {
        if (Asserts.Enabled && !(applyLock.IsHeldByCurrentThread()))
            throw new InvalidOperationException("applyLock.IsHeldByCurrentThread()");
        if (delGen == -1)
        {
            // we were not yet pushed
            throw new ArgumentException("gen is not yet set; call BufferedUpdatesStream.push first");
        }

        if (Asserts.Enabled && !(applied.GetCount() != 0))
            throw new InvalidOperationException("applied.GetCount()!=0");
        if (privateSegment != null)
        {
            if (Asserts.Enabled && !(segStates.Length == 1))
                throw new InvalidOperationException("segStates.length==1");
            if (Asserts.Enabled && !(privateSegment == segStates[0].reader.GetOriginalSegmentInfo()))
                throw new InvalidOperationException("privateSegment==segStates[0].reader.GetOriginalSegmentInfo()");
        }

        totalDelCount += ApplyTermDeletes(segStates);
        totalDelCount += ApplyQueryDeletes(segStates);
        totalDelCount += ApplyDocValuesUpdates(segStates);
        return totalDelCount;
    }

    private long ApplyDocValuesUpdates(BufferedUpdatesStream.SegmentState[] segStates)
    {
        if (fieldUpdates.IsEmpty())
        {
            return 0;
        }

        long startNS = DummySystem.NanoTime();
        long updateCount = 0;
        foreach (BufferedUpdatesStream.SegmentState segState in segStates)
        {
            if (delGen < segState.delGen)
            {
                // segment is newer than this deletes packet
                continue;
            }

            if (segState.rld.RefCount() == 1)
            {
                // This means we are the only remaining reference to this segment, meaning
                // it was merged away while we were running, so we can safely skip running
                // because we will run on the newly merged segment next:
                continue;
            }

            bool isSegmentPrivateDeletes = privateSegment != null;
            if (fieldUpdates.IsEmpty() == false)
            {
                updateCount += ApplyDocValuesUpdates(segState, fieldUpdates, delGen, isSegmentPrivateDeletes);
            }
        }

        if (infoStream.IsEnabled("BD"))
        {
            infoStream.Message("BD", String.Format(Locale.ROOT, "applyDocValuesUpdates {0:F1} msec for {1} segments, {2} field updates; {3} new updates", (DummySystem.NanoTime() - startNS) / (double)(TimeUnit.MILLISECONDS.ToNanos(1)), segStates.Length, fieldUpdatesCount, updateCount));
        }

        return updateCount;
    }

    private static long ApplyDocValuesUpdates(BufferedUpdatesStream.SegmentState segState, IDictionary<string, FieldUpdatesBuffer> updates, long delGen, bool segmentPrivateDeletes)
    {
        long updateCount = 0;
        // We first write all our updates private, and only in the end publish to the ReadersAndUpdates
        // */
        IList<DocValuesFieldUpdates> resolvedUpdates = new List<DocValuesFieldUpdates>();
        foreach (KeyValuePair<string, FieldUpdatesBuffer> fieldUpdate in updates.EntrySet())
        {
            string updateField = fieldUpdate.GetKey();
            DocValuesFieldUpdates dvUpdates = null;
            FieldUpdatesBuffer value = fieldUpdate.GetValue();
            bool isNumeric = value.IsNumeric();
            FieldUpdatesBuffer.BufferedUpdateIterator iterator = value.GetEnumerator();
            FieldUpdatesBuffer.BufferedUpdate bufferedUpdate;
            TermDocsIterator termDocsIterator = new TermDocsIterator(segState.reader, iterator.IsSortedTerms());
            while ((bufferedUpdate = iterator.Next()) != null)
            {
                // TODO: we traverse the terms in update order (not term order) so that we
                // apply the updates in the correct order, i.e. if two terms update the
                // same document, the last one that came in wins, irrespective of the
                // terms lexical order.
                // we can apply the updates in terms order if we keep an updatesGen (and
                // increment it with every update) and attach it to each NumericUpdate. Note
                // that we cannot rely only on docIDUpto because an app may send two updates
                // which will get same docIDUpto, yet will still need to respect the order
                // those updates arrived.
                // TODO: we could at least *collate* by field?
                DocIdSetIterator docIdSetIterator = termDocsIterator.NextTerm(bufferedUpdate.termField, bufferedUpdate.termValue);
                if (docIdSetIterator != null)
                {
                    int limit;
                    if (delGen == segState.delGen)
                    {
                        if (Asserts.Enabled && !(segmentPrivateDeletes))
                            throw new InvalidOperationException("segmentPrivateDeletes");
                        limit = bufferedUpdate.docUpTo;
                    }
                    else
                    {
                        limit = int.MaxValue;
                    }

                    BytesRef binaryValue;
                    long longValue;
                    if (bufferedUpdate.hasValue == false)
                    {
                        longValue = -1;
                        binaryValue = null;
                    }
                    else
                    {
                        longValue = bufferedUpdate.numericValue;
                        binaryValue = bufferedUpdate.binaryValue;
                    }

                    if (dvUpdates == null)
                    {
                        if (isNumeric)
                        {
                            DocValuesType dvType = value.GetType();
                            if (value.HasSingleValue())
                            {
                                dvUpdates = new NumericDocValuesFieldUpdates.SingleValueNumericDocValuesFieldUpdates(delGen, updateField, dvType, segState.reader.MaxDoc(), value.GetNumericValue(0));
                            }
                            else
                            {
                                dvUpdates = new NumericDocValuesFieldUpdates(delGen, updateField, dvType, value.GetMinNumeric(), value.GetMaxNumeric(), segState.reader.MaxDoc());
                            }
                        }
                        else
                        {
                            dvUpdates = new BinaryDocValuesFieldUpdates(delGen, updateField, segState.reader.MaxDoc());
                        }

                        resolvedUpdates.Add(dvUpdates);
                    }

                    Action<int> docIdConsumer;
                    DocValuesFieldUpdates update = dvUpdates;
                    if (bufferedUpdate.hasValue == false)
                    {
                        docIdConsumer = ((doc) => update.Reset(doc));
                    }
                    else if (isNumeric)
                    {
                        docIdConsumer = ((doc) => update.Add(doc, longValue));
                    }
                    else
                    {
                        docIdConsumer = ((doc) => update.Add(doc, binaryValue));
                    }

                    Bits acceptDocs = segState.rld.GetLiveDocs();
                    if (segState.rld.sortMap != null && segmentPrivateDeletes)
                    {
                        // This segment was sorted on flush; we must apply seg-private deletes carefully in this
                        // case:
                        int doc;
                        while ((doc = docIdSetIterator.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                        {
                            if (acceptDocs == null || acceptDocs[doc])
                            {
                                // The limit is in the pre-sorted doc space:
                                if (segState.rld.sortMap.NewToOld(doc) < limit)
                                {
                                    docIdConsumer.Accept(doc);
                                    updateCount++;
                                }
                            }
                        }
                    }
                    else
                    {
                        int doc;
                        while ((doc = docIdSetIterator.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                        {
                            if (doc >= limit)
                            {
                                // no more docs that can be updated for this term
                                break;
                            }

                            if (acceptDocs == null || acceptDocs[doc])
                            {
                                docIdConsumer.Accept(doc);
                                updateCount++;
                            }
                        }
                    }
                }
            }
        }

        // now freeze & publish:
        foreach (DocValuesFieldUpdates update in resolvedUpdates)
        {
            if (update.Any())
            {
                update.Finish();
                segState.rld.AddDVUpdate(update);
            }
        }

        return updateCount;
    }

    // Delete by query
    private long ApplyQueryDeletes(BufferedUpdatesStream.SegmentState[] segStates)
    {
        if (deleteQueries.Length == 0)
        {
            return 0;
        }

        long startNS = DummySystem.NanoTime();
        long delCount = 0;
        foreach (BufferedUpdatesStream.SegmentState segState in segStates)
        {
            if (delGen < segState.delGen)
            {
                // segment is newer than this deletes packet
                continue;
            }

            if (segState.rld.RefCount() == 1)
            {
                // This means we are the only remaining reference to this segment, meaning
                // it was merged away while we were running, so we can safely skip running
                // because we will run on the newly merged segment next:
                continue;
            }

            LeafReaderContext readerContext = segState.reader.GetContext();
            for (int i = 0; i < deleteQueries.Length; i++)
            {
                Query query = deleteQueries[i];
                int limit;
                if (delGen == segState.delGen)
                {
                    if (Asserts.Enabled && !(privateSegment != null))
                        throw new InvalidOperationException("privateSegment!=null");
                    limit = deleteQueryLimits[i];
                }
                else
                {
                    limit = int.MaxValue;
                }

                IndexSearcher searcher = new IndexSearcher(readerContext.Reader());
                searcher.SetQueryCache(null);
                query = searcher.Rewrite(query);
                Weight weight = searcher.CreateWeight(query, ScoreMode.COMPLETE_NO_SCORES, 1);
                Scorer scorer = weight.Scorer(readerContext);
                if (scorer != null)
                {
                    DocIdSetIterator it = scorer.GetEnumerator();
                    if (segState.rld.sortMap != null && limit != int.MaxValue)
                    {
                        if (Asserts.Enabled && !(privateSegment != null))
                            throw new InvalidOperationException("privateSegment!=null");
                        // This segment was sorted on flush; we must apply seg-private deletes carefully in this
                        // case:
                        int docID;
                        while ((docID = it.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                        {
                            // The limit is in the pre-sorted doc space:
                            if (segState.rld.sortMap.NewToOld(docID) < limit)
                            {
                                if (segState.rld.Delete(docID))
                                {
                                    delCount++;
                                }
                            }
                        }
                    }
                    else
                    {
                        int docID;
                        while ((docID = it.NextDoc()) < limit)
                        {
                            if (segState.rld.Delete(docID))
                            {
                                delCount++;
                            }
                        }
                    }
                }
            }
        }

        if (infoStream.IsEnabled("BD"))
        {
            infoStream.Message("BD", String.Format(Locale.ROOT, "applyQueryDeletes took {0:F2} msec for {1} segments and {2} queries; {3} new deletions", (DummySystem.NanoTime() - startNS) / (double)(TimeUnit.MILLISECONDS.ToNanos(1)), segStates.Length, deleteQueries.Length, delCount));
        }

        return delCount;
    }

    private long ApplyTermDeletes(BufferedUpdatesStream.SegmentState[] segStates)
    {
        if (deleteTerms.Size() == 0)
        {
            return 0;
        }

        // We apply segment-private deletes on flush:
        if (Asserts.Enabled && !(privateSegment == null))
            throw new InvalidOperationException("privateSegment==null");
        long startNS = DummySystem.NanoTime();
        long delCount = 0;
        foreach (BufferedUpdatesStream.SegmentState segState in segStates)
        {
            if (Asserts.Enabled && !(segState.delGen != delGen))
                throw new InvalidOperationException("segState.delGen=" + segState.delGen + " vs this.gen=" + delGen);
            if (segState.delGen > delGen)
            {
                // our deletes don't apply to this segment
                continue;
            }

            if (segState.rld.RefCount() == 1)
            {
                // This means we are the only remaining reference to this segment, meaning
                // it was merged away while we were running, so we can safely skip running
                // because we will run on the newly merged segment next:
                continue;
            }

            FieldTermIterator iter = deleteTerms.GetEnumerator();
            BytesRef delTerm;
            TermDocsIterator termDocsIterator = new TermDocsIterator(segState.reader, true);
            while ((delTerm = iter.Next()) != null)
            {
                DocIdSetIterator iterator = termDocsIterator.NextTerm(iter.Field(), delTerm);
                if (iterator != null)
                {
                    int docID;
                    while ((docID = iterator.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        // NOTE: there is no limit check on the docID
                        // when deleting by Term (unlike by Query)
                        // because on flush we apply all Term deletes to
                        // each segment.  So all Term deleting here is
                        // against prior segments:
                        if (segState.rld.Delete(docID))
                        {
                            delCount++;
                        }
                    }
                }
            }
        }

        if (infoStream.IsEnabled("BD"))
        {
            infoStream.Message("BD", String.Format(Locale.ROOT, "applyTermDeletes took {0:F2} msec for {1} segments and {2} del terms; {3} new deletions", (DummySystem.NanoTime() - startNS) / (double)(TimeUnit.MILLISECONDS.ToNanos(1)), segStates.Length, deleteTerms.Size(), delCount));
        }

        return delCount;
    }

    public void SetDelGen(long delGen)
    {
        if (Asserts.Enabled && !(this.delGen == -1))
            throw new InvalidOperationException("delGen was already previously set to " + this.delGen);
        this.delGen = delGen;
    }

    public long DelGen()
    {
        if (Asserts.Enabled && !(delGen != -1))
            throw new InvalidOperationException("delGen!=-1");
        return delGen;
    }

    public override string ToString()
    {
        string s = "delGen=" + delGen;
        if (deleteTerms.Size() != 0)
        {
            s += " unique deleteTerms=" + deleteTerms.Size();
        }

        if (deleteQueries.Length != 0)
        {
            s += " numDeleteQueries=" + deleteQueries.Length;
        }

        if (fieldUpdates.Count > 0)
        {
            s += " fieldUpdates=" + fieldUpdatesCount;
        }

        if (bytesUsed != 0)
        {
            s += " bytesUsed=" + bytesUsed;
        }

        if (privateSegment != null)
        {
            s += " privateSegment=" + privateSegment;
        }

        return s;
    }

    internal bool Any()
    {
        return deleteTerms.Size() > 0 || deleteQueries.Length > 0 || fieldUpdatesCount > 0;
    }

    /// <summary>
    /// This class helps iterating a term dictionary and consuming all the docs for each terms. It
    /// accepts a field, value tuple and returns a {@link DocIdSetIterator} if the field has an entry
    /// for the given value. It has an optimized way of iterating the term dictionary if the terms are
    /// passed in sorted order and makes sure terms and postings are reused as much as possible.
    /// </summary>
    internal sealed class TermDocsIterator
    {
        private readonly IOFunction<string, Terms> provider;
        private string field;
        private Lucene.Index.TermsEnum termsEnum;
        private PostingsEnum postingsEnum;
        private readonly bool sortedTerms;
        private BytesRef readerTerm;
        // only set with asserts
        private BytesRef lastTerm;
        internal TermDocsIterator(Fields fields, bool sortedTerms) : this(fields.Terms, sortedTerms)
        {
        }

        internal TermDocsIterator(LeafReader reader, bool sortedTerms) : this(reader.Terms, sortedTerms)
        {
        }

        private TermDocsIterator(IOFunction<string, Terms> provider, bool sortedTerms)
        {
            this.sortedTerms = sortedTerms;
            this.provider = provider;
        }

        private void SetField(string field)
        {
            if (this.field == null || this.field.Equals(field) == false)
            {
                this.field = field;
                Terms terms = provider(field);
                if (terms != null)
                {
                    termsEnum = terms.GetEnumerator();
                    if (sortedTerms)
                    {
                        // need to reset otherwise we fail the assertSorted below since we sort per field
                        if (Asserts.Enabled && !((lastTerm = null) == null))
                            throw new InvalidOperationException("(lastTerm=null)==null");
                        readerTerm = termsEnum.Next();
                    }
                }
                else
                {
                    termsEnum = null;
                }
            }
        }

        internal DocIdSetIterator NextTerm(string field, BytesRef term)
        {
            SetField(field);
            if (termsEnum != null)
            {
                if (sortedTerms && !termsEnum.PreferSeekExact())
                {
                    if (Asserts.Enabled && !(AssertSorted(term)))
                        throw new InvalidOperationException("AssertSorted(term)");
                    // in the sorted case we can take advantage of the "seeking forward" property
                    // this allows us depending on the term dict impl to reuse data-structures internally
                    // which speed up iteration over terms and docs significantly.
                    int cmp = term.CompareTo(readerTerm);
                    if (cmp < 0)
                    {
                        // requested term does not exist in this segment
                        return null;
                    }
                    else if (cmp == 0)
                    {
                        return GetDocs();
                    }
                    else
                    {
                        TermsEnum.SeekStatus status = termsEnum.SeekCeil(term);
                        switch (status)
                        {
                            case TermsEnum.SeekStatus.FOUND:
                                return GetDocs();
                            case TermsEnum.SeekStatus.NOT_FOUND:
                                readerTerm = termsEnum.Term();
                                return null;
                            case TermsEnum.SeekStatus.END:
                                // no more terms in this segment
                                termsEnum = null;
                                return null;
                            default:
                                throw new InvalidOperationException("unknown status");
                                break;
                        }
                    }
                }
                else if (termsEnum.SeekExact(term))
                {
                    return GetDocs();
                }
            }

            return null;
        }

        private bool AssertSorted(BytesRef term)
        {
            if (Asserts.Enabled && !(sortedTerms))
                throw new InvalidOperationException("sortedTerms");
            if (Asserts.Enabled && !(lastTerm == null || term.CompareTo(lastTerm) >= 0))
                throw new InvalidOperationException("boom: " + term.Utf8ToString() + " last: " + lastTerm.Utf8ToString());
            lastTerm = BytesRef.DeepCopyOf(term);
            return true;
        }

        private DocIdSetIterator GetDocs()
        {
            if (Asserts.Enabled && !(termsEnum != null))
                throw new InvalidOperationException("termsEnum!=null");
            return postingsEnum = termsEnum.Postings(postingsEnum, PostingsEnum.NONE);
        }
    }
}
