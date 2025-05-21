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

namespace Org.Apache.Lucene.Search;
public abstract class IndriScorer : Scorer
{
    private float boost;
    protected IndriScorer(float boost)
    {
        this.boost = boost;
    }

    public abstract override DocIdSetIterator GetEnumerator();
    public abstract override float GetMaxScore(int upTo);
    public abstract override float Score();
    public abstract override float SmoothingScore(int docId);
    public abstract override int DocID();
    public virtual float GetBoost()
    {
        return this.boost;
    }
}