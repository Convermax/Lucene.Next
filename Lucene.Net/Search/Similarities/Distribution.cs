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
public abstract class Distribution
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public Distribution()
    {
    }

    /// <summary>
    /// Computes the score.
    /// </summary>
    public abstract double Score(BasicStats stats, double tfn, double lambda);
    /// <summary>
    /// Explains the score. Returns the name of the model only, since both {@code tfn} and {@code
    /// lambda} are explained elsewhere.
    /// </summary>
    public virtual Explanation Explain(BasicStats stats, double tfn, double lambda)
    {
        return Explanation.Match((float)(Score(stats, tfn, lambda)), GetType().GetSimpleName());
    }

    /// <summary>
    /// Subclasses must override this method to return the name of the distribution.
    /// </summary>
    public abstract override string ToString();
}