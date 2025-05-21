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
public abstract class Lambda
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public Lambda()
    {
    }

    /// <summary>
    /// Computes the lambda parameter.
    /// </summary>
    public abstract float Lambda(BasicStats stats);
    /// <summary>
    /// Explains the lambda parameter.
    /// </summary>
    public abstract Explanation Explain(BasicStats stats);
    /// <summary>
    /// Subclasses must override this method to return the code of the lambda formula. Since the
    /// original paper is not very clear on this matter, and also uses the DFR naming scheme
    /// incorrectly, the codes here were chosen arbitrarily.
    /// </summary>
    public abstract override string ToString();
}