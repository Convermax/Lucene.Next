using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Codecs.Bloom;
public class DefaultBloomFilterFactory : BloomFilterFactory
{
    public override FuzzySet GetSetForField(SegmentWriteState state, FieldInfo info)
    {
        // Assume all of the docs have a unique term (e.g. a primary key) and we hope to maintain a set
        // with 10% of bits set
        return FuzzySet.CreateOptimalSet(state.segmentInfo.MaxDoc(), 0.1023F);
    }

    public override bool IsSaturated(FuzzySet bloomFilter, FieldInfo fieldInfo)
    {
        // Don't bother saving bitsets if >90% of bits are set - we don't want to
        // throw any more memory at this problem.
        return bloomFilter.GetSaturation() > 0.9F;
    }
}