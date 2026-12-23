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

namespace Lucene.Search.Similarities;
public class DistributionSPL : Distribution
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public DistributionSPL()
    {
    }

    public override double Score(BasicStats stats, double tfn, double lambda)
    {
        if (Asserts.Enabled && !(lambda != 1))
            throw new InvalidOperationException("lambda!=1");
        // tfn/(tfn+1) -> 1 - 1/(tfn+1), guaranteed to be non decreasing when tfn increases
        double q = 1 - 1 / (tfn + 1);
        if (q == 1)
        {
            q = MathUtils.NextDown(1.0);
        }

        double pow = Math.Pow(lambda, q);
        if (pow == lambda)
        {
            // this can happen because of floating-point rounding
            // but then we return infinity when taking the log, so we enforce
            // that pow is different from lambda
            if (lambda < 1)
            {
                // x^y > x when x < 1 and y < 1
                pow = MathUtils.NextUp(lambda);
            }
            else
            {
                // x^y < x when x > 1 and y < 1
                pow = MathUtils.NextDown(lambda);
            }
        }

        double fraction = (pow - lambda) / (1 - lambda);
        // Clamp to avoid negative scores due to floating-point rounding errors
        return Math.Max(0.0, -Math.Log(fraction));
    }

    public override string ToString()
    {
        return "SPL";
    }
}