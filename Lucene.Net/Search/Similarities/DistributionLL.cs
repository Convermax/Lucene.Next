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
public class DistributionLL : Distribution
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public DistributionLL()
    {
    }

    public override double Score(BasicStats stats, double tfn, double lambda)
    {
        return -Math.Log(lambda / (tfn + lambda));
    }

    public override string ToString()
    {
        return "LL";
    }
}