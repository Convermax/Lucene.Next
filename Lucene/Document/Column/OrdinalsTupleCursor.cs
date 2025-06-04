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

namespace Lucene.Document.Column;
public abstract class OrdinalsTupleCursor
{
    /// <summary>
    /// Advances to the next tuple and returns its batch-local doc-id, or {@link
    /// DocIdSetIterator#NO_MORE_DOCS} if exhausted.
    /// 
    /// <p>Returned doc-ids are batch-local ({@code 0} to {@code numDocs - 1}) and are emitted in
    /// non-decreasing order. The same doc-id may be returned multiple times when a document has
    /// multiple values.
    /// </summary>
    public abstract int NextDoc();
    /// <summary>
    /// Returns the ordinal at the current cursor position. Only valid after a successful {@link
    /// #nextDoc()} call that returned a value other than {@link DocIdSetIterator#NO_MORE_DOCS}.
    /// 
    /// <p>The returned value must be in {@code [0, dictionary.length)} where {@code dictionary} is the
    /// enclosing column's dictionary.
    /// </summary>
    public abstract int OrdValue();
}