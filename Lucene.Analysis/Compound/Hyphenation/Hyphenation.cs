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

namespace Lucene.Analysis.Compound.Hyphenation;
public class Hyphenation
{
    private int[] hyphenPoints;
    /// <summary>
    /// rawWord as made of alternating strings and {@link Hyphen Hyphen} instances
    /// </summary>
    internal Hyphenation(int[] points)
    {
        hyphenPoints = points;
    }

    /// <summary>
    /// </summary>
    /// <returns>the number of hyphenation points in the word</returns>
    public virtual int Length()
    {
        return hyphenPoints.Length;
    }

    /// <summary>
    /// </summary>
    /// <returns>the hyphenation points</returns>
    public virtual int[] GetHyphenationPoints()
    {
        return hyphenPoints;
    }
}