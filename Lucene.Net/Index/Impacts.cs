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

namespace Org.Apache.Lucene.Index;
public abstract class Impacts
{
    /// <summary>
    /// Sole constructor. Typically invoked by sub classes.
    /// </summary>
    protected Impacts()
    {
    }

    /// <summary>
    /// Return the number of levels on which we have impacts. The returned value is always greater than
    /// 0 and may not always be the same, even on a single postings list, depending on the current doc
    /// ID.
    /// </summary>
    public abstract int NumLevels();
    /// <summary>
    /// Return the maximum inclusive doc ID until which the list of impacts returned by {@link
    /// #getImpacts(int)} is valid. This is a non-decreasing function of {@code level}.
    /// </summary>
    public abstract int GetDocIdUpTo(int level);
    /// <summary>
    /// Return impacts on the given level. These impacts are sorted by increasing frequency and
    /// increasing unsigned norm, and only valid until the doc ID returned by {@link
    /// #getDocIdUpTo(int)} for the same level, included. The returned list is never empty. NOTE: There
    /// is no guarantee that these impacts actually appear in postings, only that they trigger scores
    /// that are greater than or equal to the impacts that actually appear in postings.
    /// </summary>
    public abstract IList<Org.Apache.Lucene.Index.Impact> GetImpacts(int level);
}