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
public class AfterEffectL : AfterEffect
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public AfterEffectL()
    {
    }

    public override double ScoreTimes1pTfn(BasicStats stats)
    {
        return 1.0;
    }

    public override Explanation Explain(BasicStats stats, double tfn)
    {
        return Explanation.Match((float)((ScoreTimes1pTfn(stats) / (1 + tfn))), GetType().GetSimpleName() + ", computed as 1 / (tfn + 1) from:", Explanation.Match((float)(tfn), "tfn, normalized term frequency"));
    }

    public override string ToString()
    {
        return "L";
    }
}