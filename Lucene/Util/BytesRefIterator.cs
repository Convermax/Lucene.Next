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
using System.IO.Pipes;

namespace Lucene.Util;
public interface BytesRefIterator
{
    /// <summary>
    /// Increments the iteration to the next {@link BytesRef} in the iterator. Returns the resulting
    /// {@link BytesRef} or <code>null</code> if the end of the iterator is reached. The returned
    /// BytesRef may be re-used across calls to next. After this method returns null, do not call it
    /// again: the results are undefined.
    /// </summary>
    /// <returns>the next {@link BytesRef} in the iterator or <code>null</code> if the end of the
    ///     iterator is reached.</returns>
    /// <exception cref = "IOException">If there is a low-level I/O error.</exception>
    BytesRef Next();
    /// <summary>
    /// Singleton BytesRefIterator that iterates over 0 BytesRefs.
    /// </summary>
    internal static BytesRefIterator EMPTY = new AnonymousBytesRefIterator(() => null);
    private class AnonymousBytesRefIterator : BytesRefIterator
    {
        private Func<BytesRef> value;

        public AnonymousBytesRefIterator(Func<BytesRef> value)
        {
            this.value = value;
        }

        public BytesRef Next()
        {
            return value();
        }
    }
    static BytesRefIterator Create(Func<BytesRef> callback) => new AnonymousBytesRefIterator(callback);
}

