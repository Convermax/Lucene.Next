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

namespace Lucene.Queries.Spans;
public interface SpanCollector
{
    /// <summary>
    /// Collect information from postings
    /// </summary>
    /// <param name = "postings">a {@link PostingsEnum}</param>
    /// <param name = "position">the position of the PostingsEnum</param>
    /// <param name = "term">the {@link Term} for this postings list</param>
    /// <exception cref = "IOException">on error</exception>
    void CollectLeaf(PostingsEnum postings, int position, Term term);
    /// <summary>
    /// Call to indicate that the driving Spans has moved to a new position
    /// </summary>
    void Reset();
}