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

namespace Org.Apache.Lucene.Search.Similarities;
public abstract class Independence
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public Independence()
    {
    }

    /// <summary>
    /// Computes distance from independence
    /// </summary>
    /// <param name = "freq">actual term frequency</param>
    /// <param name = "expected">expected term frequency</param>
    public abstract double Score(double freq, double expected);
    // subclasses must provide a name
    public abstract override string ToString();
}