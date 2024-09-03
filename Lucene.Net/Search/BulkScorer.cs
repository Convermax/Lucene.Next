using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public abstract class BulkScorer
{
    /// <summary>
    /// Scores and collects all matching documents.
    /// </summary>
    /// <param name = "collector">The collector to which all matching documents are passed.</param>
    /// <param name = "acceptDocs">{@link Bits} that represents the allowed documents to match, or {@code null}
    ///     if they are all allowed to match.</param>
    public virtual void Score(LeafCollector collector, Bits acceptDocs)
    {
        int next = Score(collector, acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
    }

    /// <summary>
    /// Collects matching documents in a range and return an estimation of the next matching document
    /// which is on or after {@code max}.
    /// 
    /// <p>The return value must be:
    /// 
    /// <ul>
    ///   <li>&gt;= {@code max},
    ///   <li>{@link DocIdSetIterator#NO_MORE_DOCS} if there are no more matches,
    ///   <li>&lt;= the first matching document that is &gt;= {@code max} otherwise.
    /// </ul>
    /// 
    /// <p>{@code min} is the minimum document to be considered for matching. All documents strictly
    /// before this value must be ignored.
    /// 
    /// <p>Although {@code max} would be a legal return value for this method, higher values might help
    /// callers skip more efficiently over non-matching portions of the docID space.
    /// 
    /// <p>For instance, a {@link Scorer}-based implementation could look like below:
    /// 
    /// <pre class="prettyprint">
    /// private final Scorer scorer; // set via constructor
    /// 
    /// public int score(LeafCollector collector, Bits acceptDocs, int min, int max) throws IOException {
    ///   collector.setScorer(scorer);
    ///   int doc = scorer.docID();
    ///   if (doc &lt; min) {
    ///     doc = scorer.advance(min);
    ///   }
    ///   while (doc &lt; max) {
    ///     if (acceptDocs == null || acceptDocs.get(doc)) {
    ///       collector.collect(doc);
    ///     }
    ///     doc = scorer.nextDoc();
    ///   }
    ///   return doc;
    /// }
    /// </pre>
    /// </summary>
    /// <param name = "collector">The collector to which all matching documents are passed.</param>
    /// <param name = "acceptDocs">{@link Bits} that represents the allowed documents to match, or {@code null}
    ///     if they are all allowed to match.</param>
    /// <param name = "min">Score starting at, including, this document</param>
    /// <param name = "max">Score up to, but not including, this doc</param>
    /// <returns>an under-estimation of the next matching doc after max</returns>
    public abstract int Score(LeafCollector collector, Bits acceptDocs, int min, int max);
    /// <summary>
    /// Same as {@link DocIdSetIterator#cost()} for bulk scorers.
    /// </summary>
    public abstract long Cost();
}