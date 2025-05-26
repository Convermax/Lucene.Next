using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Bloom;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Tests.Codecs.Bloom;
public sealed class TestBloomFilteredLucenePostings : PostingsFormat
{
    private BloomFilteringPostingsFormat @delegate;
    // Special class used to avoid OOM exceptions where Junit tests create many
    // fields.
    internal class LowMemoryBloomFactory : BloomFilterFactory
    {
        public override FuzzySet GetSetForField(SegmentWriteState state, FieldInfo info)
        {
            return FuzzySet.CreateSetBasedOnMaxMemory(1024);
        }

        public override bool IsSaturated(FuzzySet bloomFilter, FieldInfo fieldInfo)
        {
            // For test purposes always maintain the BloomFilter - even past the point
            // of usefulness when all bits are set
            return false;
        }
    }

    public TestBloomFilteredLucenePostings() : base("TestBloomFilteredLucenePostings")
    {
        @delegate = new BloomFilteringPostingsFormat(TestUtil.GetDefaultPostingsFormat(), new LowMemoryBloomFactory());
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        return @delegate.FieldsConsumer(state);
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        return @delegate.FieldsProducer(state);
    }

    public override string ToString()
    {
        return "TestBloomFilteredLucenePostings(" + @delegate + ")";
    }
}