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

namespace Lucene.Util;
public interface FloatComparator
{
    /// <summary>
    /// Represents a function that returns a {@code float} result
    /// </summary>
    public interface ToFloatFunction<T>
    {
        float ApplyAsFloat(T obj);
    }

    static IComparer<T> Comparing<T>(ToFloatFunction<T> function)
    {
        return ((a, b) => Float.Compare(function.ApplyAsFloat(a), function.ApplyAsFloat(b)));
    }

    /// <summary>
    /// Float-specialized {@link Comparator#compare}
    /// </summary>
    /// <remarks>@seejava.util.Comparator#compare</remarks>
    int Compare(float f1, float f2);
}