using Lucene.Index;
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

namespace Lucene.Codecs.Bloom;
public class DefaultBloomFilterFactory : BloomFilterFactory
{
    public override FuzzySet GetSetForField(SegmentWriteState state, FieldInfo info)
    {
        // Initially assume all the docs have a unique term (e.g., a primary key) and target a
        // false-positive rate of 10%. If the "all docs have a unique term" assumptions ends up false,
        // the underlying bitset may be downsized in a way that reduces the memory footprint while
        // still maintaining the target max 10% false-positive probability.
        return FuzzySet.CreateOptimalSet(state.segmentInfo.MaxDoc(), 0.1023F);
    }

    public override bool IsSaturated(FuzzySet bloomFilter, FieldInfo fieldInfo)
    {
        // Don't bother saving bitsets if >90% of bits are set - we don't want to
        // throw any more memory at this problem.
        return bloomFilter.GetSaturation() > 0.9F;
    }
}