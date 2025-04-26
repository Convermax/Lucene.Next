using Lucene.Index;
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

namespace Lucene.Search;
public interface LeafCollector
{
    /// <summary>
    /// Called before successive calls to {@link #collect(int)}. Implementations that need the score of
    /// the current document (passed-in to {@link #collect(int)}), should save the passed-in Scorer and
    /// call scorer.score() when needed.
    /// </summary>
    void SetScorer(Scorable scorer);
    /// <summary>
    /// Called once for every document matching a query, with the unbased document number.
    /// 
    /// <p>Note: The collection of the current segment can be terminated by throwing a {@link
    /// CollectionTerminatedException}. In this case, the last docs of the current {@link
    /// org.apache.lucene.index.LeafReaderContext} will be skipped and {@link IndexSearcher} will
    /// swallow the exception and continue collection with the next leaf.
    /// 
    /// <p>Note: This is called in an inner search loop. For good search performance, implementations
    /// of this method should not call {@link StoredFields#document} on every hit. Doing so can slow
    /// searches by an order of magnitude or more.
    /// </summary>
    void Collect(int doc);
    /// <summary>
    /// Collect a range of doc IDs, between {@code min} inclusive and {@code max} exclusive. {@code
    /// max} is guaranteed to be greater than {@code min}.
    /// 
    /// <p>Extending this method is typically useful to take advantage of pre-aggregated data exposed
    /// in a {@link DocValuesSkipper}.
    /// 
    /// <p>The default implementation calls {@link #collect(DocIdStream)} on a {@link DocIdStream} that
    /// matches the given range.
    /// 
    /// <p>The position of the {@link Scorable} set via {@link #setScorer} is undefined within this
    /// method. Overrides must not call {@link Scorable#score()}, and if the {@link Scorable} is a
    /// {@link Scorer}, must not assume {@link Scorer#docID()} corresponds to any document being
    /// collected. Use {@link #collect(int)} if per-document scores are needed.
    /// </summary>
    /// <remarks>@see#collect(int)</remarks>
    void CollectRange(int min, int max)
    {
        Collect(new RangeDocIdStream(min, max));
    }

    /// <summary>
    /// Bulk-collect doc IDs.
    /// 
    /// <p>Note: The provided {@link DocIdStream} may be reused across calls and should be consumed
    /// immediately.
    /// 
    /// <p>Note: The provided {@link DocIdStream} typically only holds a small subset of query matches.
    /// This method may be called multiple times per segment.
    /// 
    /// <p>Like {@link #collect(int)}, it is guaranteed that doc IDs get collected in order, ie. doc
    /// IDs are collected in order within a {@link DocIdStream}, and if called twice, all doc IDs from
    /// the second {@link DocIdStream} will be greater than all doc IDs from the first {@link
    /// DocIdStream}.
    /// 
    /// <p>It is legal for callers to mix calls to {@link #collect(DocIdStream)} and {@link
    /// #collect(int)}.
    /// 
    /// <p>The position of the {@link Scorable} set via {@link #setScorer} is undefined within this
    /// method. Overrides must not call {@link Scorable#score()}, and if the {@link Scorable} is a
    /// {@link Scorer}, must not assume {@link Scorer#docID()} corresponds to any document being
    /// collected. Use {@link #collect(int)} if per-document scores are needed.
    /// 
    /// <p>The default implementation calls {@code stream.forEach(this::collect)}.
    /// </summary>
    void Collect(DocIdStream stream)
    {
        DefaultCollect(stream);
    }
    void DefaultCollect(DocIdStream stream)
    {
        stream.ForEach(this.Collect);
    }

    /// <summary>
    /// Optionally returns an iterator over competitive documents.
    /// 
    /// <p>Collectors should delegate this method to their comparators if their comparators provide the
    /// skipping functionality over non-competitive docs.
    /// 
    /// <p>The default is to return {@code null} which is interpreted as the collector provide any
    /// competitive iterator.
    /// </summary>
    DocIdSetIterator CompetitiveIterator()
    {
        return null;
    }

    /// <summary>
    /// Hook that gets called once the leaf that is associated with this collector has finished
    /// collecting successfully, including when a {@link CollectionTerminatedException} is thrown. This
    /// is typically useful to compile data that has been collected on this leaf, e.g. to convert facet
    /// counts on leaf ordinals to facet counts on global ordinals. The default implementation does
    /// nothing.
    /// 
    /// <p>Note: It can be assumed that this method will only be called once per LeafCollector
    /// instance.
    /// </summary>
    void Finish()
    {
    }
}