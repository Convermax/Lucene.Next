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

namespace Org.Apache.Lucene.Util;
public interface Unwrappable<T>
{
    /// <summary>
    /// Unwraps this instance
    /// </summary>
    T Unwrap();
    /// <summary>
    /// Unwraps all {@code Unwrappable}s around the given object.
    /// </summary>
    static T UnwrapAll<T>(T o)
    {
        while (o is Unwrappable)
        {
            o = ((Unwrappable<T>)(o)).Unwrap();
        }

        return o;
    }
}