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
public class IndependenceSaturated : Independence
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public IndependenceSaturated()
    {
    }

    public override double Score(double freq, double expected)
    {
        return (freq - expected) / expected;
    }

    public override string ToString()
    {
        return "Saturated";
    }
}