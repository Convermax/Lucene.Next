using Lucene.Codecs;
using Lucene.Codecs.Blockterms;
using Lucene.Codecs.Blocktreeords;
using Lucene.Codecs.Lucene103.Blocktree;
using Lucene.Codecs.Lucene104;
using Lucene.Codecs.Memory;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Tests.Codecs.Mockrandom;
public sealed class MockRandomPostingsFormat : PostingsFormat
{
    private readonly Random seedRandom;
    private static readonly string SEED_EXT = "sd";
    public MockRandomPostingsFormat() : this(null)
    {
    }

    public MockRandomPostingsFormat(Random random) : base("MockRandom")
    {
        if (random == null)
        {
            this.seedRandom = new AnonymousRandom(0L);
        }
        else
        {
            this.seedRandom = new Random((int)random.NextLong());
        }
    }

    private sealed class AnonymousRandom : Random
    {
        public AnonymousRandom(int Seed) : base(Seed)
        {
        }

        public override int Next(int arg0)
        {
            throw new InvalidOperationException("Please use MockRandomPostingsFormat(Random)");
        }
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        int minSkipInterval;
        if (state.segmentInfo.MaxDoc() > 1000000)
        {
            // Test2BPostings can OOME otherwise:
            minSkipInterval = 3;
        }
        else
        {
            minSkipInterval = 2;
        }

        // we pull this before the seed intentionally: because it's not consumed at runtime
        // (the skipInterval is written into postings header).
        // NOTE: Currently not passed to postings writer.
        //       before, it was being passed in wrongly as acceptableOverhead!
        int skipInterval = TestUtil.NextInt(seedRandom, minSkipInterval, 10);
        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("MockRandomCodec: skipInterval=" + skipInterval);
        }

        long seed = seedRandom.NextLong();
        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("MockRandomCodec: writing to seg=" + state.segmentInfo.name + " formatID=" + state.segmentSuffix + " seed=" + seed);
        }

        string seedFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, SEED_EXT);
        using (Lucene.Store.IndexOutput @out = state.directory.CreateOutput(seedFileName, state.context))
        {
            CodecUtil.WriteIndexHeader(@out, "MockRandomSeed", 0, state.segmentInfo.GetId(), state.segmentSuffix);
            @out.WriteLong(seed);
            CodecUtil.WriteFooter(@out);
        }

        Random random = new Random((int)seed);
        // consume a random for buffersize
        random.NextInt();
        PostingsWriterBase postingsWriter = new Lucene104PostingsWriter(state);
        FieldsConsumer fields;
        int t1 = random.NextInt(4);
        if (t1 == 0)
        {
            bool success = false;
            try
            {
                fields = new FSTTermsWriter(state, postingsWriter);
                success = true;
            }
            finally
            {
                if (!success)
                {
                    postingsWriter.Dispose();
                }
            }
        }
        else if (t1 == 1)
        {
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("MockRandomCodec: writing BlockTree terms dict");
            }

            // TODO: would be nice to allow 1 but this is very
            // slow to write
            int minTermsInBlock = TestUtil.NextInt(random, 2, 100);
            int maxTermsInBlock = Math.Max(2, (minTermsInBlock - 1) * 2 + random.NextInt(100));
            bool success = false;
            try
            {
                fields = new Lucene103BlockTreeTermsWriter(state, postingsWriter, minTermsInBlock, maxTermsInBlock);
                success = true;
            }
            finally
            {
                if (!success)
                {
                    postingsWriter.Dispose();
                }
            }
        }
        else if (t1 == 2)
        {
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("MockRandomCodec: writing Block terms dict");
            }

            bool success = false;
            TermsIndexWriterBase indexWriter;
            try
            {
                if (random.NextBoolean())
                {
                    int termIndexInterval = TestUtil.NextInt(random, 1, 100);
                    if (LuceneTestCase.VERBOSE)
                    {
                        DummySystem.@out.Println("MockRandomCodec: fixed-gap terms index (tii=" + termIndexInterval + ")");
                    }

                    indexWriter = new FixedGapTermsIndexWriter(state, termIndexInterval);
                }
                else
                {
                    VariableGapTermsIndexWriter.IndexTermSelector selector;
                    int n2 = random.NextInt(3);
                    if (n2 == 0)
                    {
                        int tii = TestUtil.NextInt(random, 1, 100);
                        selector = new VariableGapTermsIndexWriter.EveryNTermSelector(tii);
                        if (LuceneTestCase.VERBOSE)
                        {
                            DummySystem.@out.Println("MockRandomCodec: variable-gap terms index (tii=" + tii + ")");
                        }
                    }
                    else if (n2 == 1)
                    {
                        int docFreqThresh = TestUtil.NextInt(random, 2, 100);
                        int tii = TestUtil.NextInt(random, 1, 100);
                        selector = new VariableGapTermsIndexWriter.EveryNOrDocFreqTermSelector(docFreqThresh, tii);
                    }
                    else
                    {
                        long seed2 = random.NextLong();
                        int gap = TestUtil.NextInt(random, 2, 40);
                        if (LuceneTestCase.VERBOSE)
                        {
                            DummySystem.@out.Println("MockRandomCodec: random-gap terms index (max gap=" + gap + ")");
                        }

                        selector = new AnonymousIndexTermSelector(seed2, gap);
                    }

                    indexWriter = new VariableGapTermsIndexWriter(state, selector);
                }

                success = true;
            }
            finally
            {
                if (!success)
                {
                    postingsWriter.Dispose();
                }
            }

            success = false;
            try
            {
                fields = new BlockTermsWriter(indexWriter, state, postingsWriter);
                success = true;
            }
            finally
            {
                if (!success)
                {
                    try
                    {
                        postingsWriter.Dispose();
                    }
                    finally
                    {
                        indexWriter.Dispose();
                    }
                }
            }
        }
        else if (t1 == 3)
        {
            // Use OrdsBlockTree terms dict
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("MockRandomCodec: writing OrdsBlockTree");
            }

            // TODO: would be nice to allow 1 but this is very
            // slow to write
            int minTermsInBlock = TestUtil.NextInt(random, 2, 100);
            int maxTermsInBlock = Math.Max(2, (minTermsInBlock - 1) * 2 + random.NextInt(100));
            bool success = false;
            try
            {
                fields = new OrdsBlockTreeTermsWriter(state, postingsWriter, minTermsInBlock, maxTermsInBlock);
                success = true;
            }
            finally
            {
                if (!success)
                {
                    postingsWriter.Dispose();
                }
            }
        }
        else
        {
            // BUG!
            throw new InvalidOperationException();
        }

        return fields;
    }

    private sealed class AnonymousIndexTermSelector : VariableGapTermsIndexWriter.IndexTermSelector
    {
        internal readonly Random rand;
        public override bool IsIndexTerm(BytesRef term, TermStats stats)
        {
            return rand.NextInt(gap) == gap / 2;
        }

        public override void NewField(FieldInfo fieldInfo)
        {
        }

        private readonly long seed2;
        private readonly int gap;
        public AnonymousIndexTermSelector(long seed2, int gap)
        {
            this.seed2 = seed2;
            this.gap = gap;
            rand = new Random((int)seed2);
        }
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        string seedFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, SEED_EXT);
        Lucene.Store.ChecksumIndexInput @in = state.directory.OpenChecksumInput(seedFileName);
        CodecUtil.CheckIndexHeader(@in, "MockRandomSeed", 0, 0, state.segmentInfo.GetId(), state.segmentSuffix);
        long seed = @in.ReadLong();
        CodecUtil.CheckFooter(@in);
        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("MockRandomCodec: reading from seg=" + state.segmentInfo.name + " formatID=" + state.segmentSuffix + " seed=" + seed);
        }

        @in.Dispose();
        Random random = new Random((int)seed);
        int readBufferSize = TestUtil.NextInt(random, 1, 4096);
        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("MockRandomCodec: readBufferSize=" + readBufferSize);
        }

        PostingsReaderBase postingsReader = new Lucene104PostingsReader(state);
        FieldsProducer fields;
        int t1 = random.NextInt(4);
        if (t1 == 0)
        {
            bool success = false;
            try
            {
                fields = new FSTTermsReader(state, postingsReader);
                success = true;
            }
            finally
            {
                if (!success)
                {
                    postingsReader.Dispose();
                }
            }
        }
        else if (t1 == 1)
        {
            // Use BlockTree terms dict
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("MockRandomCodec: reading BlockTree terms dict");
            }

            bool success = false;
            try
            {
                fields = new Lucene103BlockTreeTermsReader(postingsReader, state);
                success = true;
            }
            finally
            {
                if (!success)
                {
                    postingsReader.Dispose();
                }
            }
        }
        else if (t1 == 2)
        {
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("MockRandomCodec: reading Block terms dict");
            }

            TermsIndexReaderBase indexReader;
            bool success = false;
            try
            {
                bool doFixedGap = random.NextBoolean();
                if (doFixedGap)
                {
                    if (LuceneTestCase.VERBOSE)
                    {
                        DummySystem.@out.Println("MockRandomCodec: fixed-gap terms index");
                    }

                    indexReader = new FixedGapTermsIndexReader(state);
                }
                else
                {
                    int n2 = random.NextInt(3);
                    if (n2 == 1)
                    {
                        random.NextInt();
                    }
                    else if (n2 == 2)
                    {
                        random.NextLong();
                    }

                    if (LuceneTestCase.VERBOSE)
                    {
                        DummySystem.@out.Println("MockRandomCodec: variable-gap terms index");
                    }

                    indexReader = new VariableGapTermsIndexReader(state);
                }

                success = true;
            }
            finally
            {
                if (!success)
                {
                    postingsReader.Dispose();
                }
            }

            success = false;
            try
            {
                fields = new BlockTermsReader(indexReader, postingsReader, state);
                success = true;
            }
            finally
            {
                if (!success)
                {
                    try
                    {
                        postingsReader.Dispose();
                    }
                    finally
                    {
                        indexReader.Dispose();
                    }
                }
            }
        }
        else if (t1 == 3)
        {
            // Use OrdsBlockTree terms dict
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("MockRandomCodec: reading OrdsBlockTree terms dict");
            }

            bool success = false;
            try
            {
                fields = new OrdsBlockTreeTermsReader(postingsReader, state);
                success = true;
            }
            finally
            {
                if (!success)
                {
                    postingsReader.Dispose();
                }
            }
        }
        else
        {
            // BUG!
            throw new InvalidOperationException();
        }

        return fields;
    }
}