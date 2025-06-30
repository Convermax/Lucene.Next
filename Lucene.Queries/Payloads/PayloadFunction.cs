using Lucene.Queries.Spans;
using Lucene.Search;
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

namespace Lucene.Queries.Payloads;
public abstract class PayloadFunction
{
    /// <summary>
    /// Calculate the score up to this point for this doc and field
    /// </summary>
    /// <param name = "docId">The current doc</param>
    /// <param name = "field">The field</param>
    /// <param name = "start">The start position of the matching Span</param>
    /// <param name = "end">The end position of the matching Span</param>
    /// <param name = "numPayloadsSeen">The number of payloads seen so far</param>
    /// <param name = "currentScore">The current score so far</param>
    /// <param name = "currentPayloadScore">The score for the current payload</param>
    /// <returns>The new current Score</returns>
    /// <remarks>@seeSpans</remarks>
    public abstract float CurrentScore(int docId, string field, int start, int end, int numPayloadsSeen, float currentScore, float currentPayloadScore);
    /// <summary>
    /// Calculate the final score for all the payloads seen so far for this doc/field
    /// </summary>
    /// <param name = "docId">The current doc</param>
    /// <param name = "field">The current field</param>
    /// <param name = "numPayloadsSeen">The total number of payloads seen on this document</param>
    /// <param name = "payloadScore">The raw score for those payloads</param>
    /// <returns>The final score for the payloads</returns>
    public abstract float DocScore(int docId, string field, int numPayloadsSeen, float payloadScore);
    public virtual Explanation Explain(int docId, string field, int numPayloadsSeen, float payloadScore)
    {
        return Explanation.Match(DocScore(docId, field, numPayloadsSeen, payloadScore), GetType().GetSimpleName() + ".docScore()");
    }

    public abstract override int GetHashCode();
    public abstract override bool Equals(object o);
}