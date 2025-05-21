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

namespace Org.Apache.Lucene.Search;
public interface VectorScorer
{
    /// <summary>
    /// Compute the score for the current document ID.
    /// </summary>
    /// <returns>the score for the current document ID</returns>
    /// <exception cref = "IOException">if an exception occurs during score computation</exception>
    float Score();
    /// <summary>
    /// </summary>
    /// <returns>a {@link DocIdSetIterator} over the documents.</returns>
    DocIdSetIterator GetEnumerator();
}