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
public abstract class NumericDocValues : DocValuesIterator
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected NumericDocValues()
    {
    }

    /// <summary>
    /// Returns the numeric value for the current document ID. It is illegal to call this method after
    /// {@link #advanceExact(int)} returned {@code false}.
    /// </summary>
    /// <returns>numeric value</returns>
    public abstract long LongValue();
}