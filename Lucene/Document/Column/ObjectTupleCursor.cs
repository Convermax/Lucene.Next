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
public abstract class ObjectTupleCursor<T>
{
    /// <summary>
    /// Advances to the next tuple and returns its doc-id, or {@link DocIdSetIterator#NO_MORE_DOCS} if
    /// exhausted.
    /// 
    /// <p>Returned doc-ids are batch-local (0 to {@code numDocs - 1}) and are emitted in
    /// non-decreasing order. The same doc-id may be returned multiple times when a document has
    /// multiple values.
    /// </summary>
    public abstract int NextDoc();
    /// <summary>
    /// Returns the value at the current cursor position. Only valid until the next call to {@link
    /// #nextDoc()}, and only after a {@code nextDoc()} that returned a value other than {@link
    /// DocIdSetIterator#NO_MORE_DOCS}.
    /// </summary>
    public abstract T Value();
}