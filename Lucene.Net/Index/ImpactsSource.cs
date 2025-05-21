using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Index;
public interface ImpactsSource
{
    /// <summary>
    /// Shallow-advance to {@code target}. This is cheaper than calling {@link
    /// DocIdSetIterator#advance(int)} and allows further calls to {@link #getImpacts()} to ignore doc
    /// IDs that are less than {@code target} in order to get more precise information about impacts.
    /// This method may not be called on targets that are less than the current {@link
    /// DocIdSetIterator#docID()}. After this method has been called, {@link
    /// DocIdSetIterator#nextDoc()} may not be called if the current doc ID is less than {@code target
    /// - 1} and {@link DocIdSetIterator#advance(int)} may not be called on targets that are less than
    /// {@code target}.
    /// </summary>
    void AdvanceShallow(int target);
    /// <summary>
    /// Get information about upcoming impacts for doc ids that are greater than or equal to the
    /// maximum of {@link DocIdSetIterator#docID()} and the last target that was passed to {@link
    /// #advanceShallow(int)}. This method may not be called on an unpositioned iterator on which
    /// {@link #advanceShallow(int)} has never been called. NOTE: advancing this iterator may
    /// invalidate the returned impacts, so they should not be used after the iterator has been
    /// advanced.
    /// </summary>
    Impacts GetImpacts();
}