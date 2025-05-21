using Org.Apache.Lucene.Search;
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
public abstract class BasicModel
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public BasicModel()
    {
    }

    /// <summary>
    /// Returns the informative content score combined with the after effect, more specifically {@code
    /// informationContentScore * aeTimes1pTfn / (1 + tfn)}. This function must be non-decreasing with
    /// {@code tfn}.
    /// </summary>
    public abstract double Score(BasicStats stats, double tfn, double aeTimes1pTfn);
    /// <summary>
    /// Returns an explanation for the score. Subclasses must override this method.
    /// </summary>
    public abstract Explanation Explain(BasicStats stats, double tfn, double aeTimes1pTfn);
    /// <summary>
    /// Subclasses must override this method to return the code of the basic model formula. Refer to
    /// the original paper for the list.
    /// </summary>
    public abstract override string ToString();
}