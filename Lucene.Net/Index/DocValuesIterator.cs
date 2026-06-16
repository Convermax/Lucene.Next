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

namespace Lucene.Index;
internal abstract class DocValuesIterator : DocIdSetIterator
{
    /// <summary>
    /// Advance the iterator to exactly {@code target} and return whether {@code target} has a value.
    /// {@code target} must be greater than or equal to the current {@link #docID() doc ID} and must be
    /// a valid doc ID, ie. &ge; 0 and &lt; {@code maxDoc}. After this method returns, {@link #docID()}
    /// returns {@code target}.
    /// 
    /// <p>Note: it is illegal to call {@link DocIdSetIterator#intoBitSet} or {@link
    /// DocIdSetIterator#docIDRunEnd()} when this method returns false.
    /// </summary>
    public abstract bool AdvanceExact(int target);
}