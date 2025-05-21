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
public abstract class SortedNumericDocValues : DocValuesIterator
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected SortedNumericDocValues()
    {
    }

    /// <summary>
    /// Iterates to the next value in the current document. Do not call this more than {@link
    /// #docValueCount} times for the document.
    /// </summary>
    public abstract long NextValue();
    /// <summary>
    /// Retrieves the number of values for the current document. This must always be greater than zero.
    /// It is illegal to call this method after {@link #advanceExact(int)} returned {@code false}.
    /// </summary>
    public abstract int DocValueCount();
}