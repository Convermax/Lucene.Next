using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Codecs;
using Lucene.Document;
using Lucene.Tests.Analysis;
using Lucene.Tests.Codecs.Compressing;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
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

namespace Lucene.Index;
[SuppressCodecs("SimpleText", "Direct")]
[Monster("takes ~20GB-30GB of space and 10 minutes")]
public class Test2BPostingsBytes : LuceneTestCase
{
    public virtual void Test()
    {
        Lucene.Index.IndexWriterConfig defaultConfig = new Lucene.Index.IndexWriterConfig(null);
        Codec defaultCodec = defaultConfig.GetCodec();
        if ((new Lucene.Index.IndexWriterConfig(null)).GetCodec() is CompressingCodec)
        {
            Regex regex = new Regex("maxDocsPerChunk=(\\d+), blockSize=(\\d+)", RegexOptions.Compiled);
            Matcher matcher = regex.Matcher(defaultCodec.ToString());
            AssertTrue("Unexpected CompressingCodec toString() output: " + defaultCodec.ToString(), matcher.Find());
            int maxDocsPerChunk = int.Parse(matcher.Group(1));
            int blockSize = int.Parse(matcher.Group(2));
            int product = maxDocsPerChunk * blockSize;
            AssumeTrue(defaultCodec.GetName() + " maxDocsPerChunk (" + maxDocsPerChunk + ") * blockSize (" + blockSize + ") < 16 - this can trigger OOM with -Ptests.heapsize=30g", product >= 16);
        }

        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BPostingsBytes1"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(256.0).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(10)).SetOpenMode(IndexWriterConfig.OpenMode.CREATE).SetCodec(TestUtil.GetDefaultCodec()));
        w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
        MergePolicy mp = w.GetConfig().GetMergePolicy();
        if (mp is LogByteSizeMergePolicy)
        {
            // 1 petabyte:
            ((LogByteSizeMergePolicy)(mp)).SetMaxMergeMB(1024 * 1024 * 1024);
        }

        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        ft.SetOmitNorms(true);
        MyTokenStream tokenStream = new MyTokenStream();
        Lucene.Document.Field field = new Lucene.Document.Field("field", tokenStream, ft);
        doc.Add(field);
        int numDocs = 1000;
        for (int i = 0; i < numDocs; i++)
        {
            if (i % 2 == 1)
            {
                // trick blockPF's little optimization
                tokenStream.n = 65536;
            }
            else
            {
                tokenStream.n = 65537;
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        w.Dispose();
        Lucene.Index.DirectoryReader oneThousand = DirectoryReader.Open(dir);
        Lucene.Index.DirectoryReader[] subReaders = new Lucene.Index.DirectoryReader[1000];
        DummyArrays.Fill(subReaders, oneThousand);
        BaseDirectoryWrapper dir2 = NewFSDirectory(CreateTempDir("2BPostingsBytes2"));
        if (dir2 is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir2)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, new Lucene.Index.IndexWriterConfig(null));
        TestUtil.AddIndexesSlowly(w2, subReaders);
        w2.ForceMerge(1);
        w2.Dispose();
        oneThousand.Dispose();
        Lucene.Index.DirectoryReader oneMillion = DirectoryReader.Open(dir2);
        subReaders = new Lucene.Index.DirectoryReader[2000];
        DummyArrays.Fill(subReaders, oneMillion);
        BaseDirectoryWrapper dir3 = NewFSDirectory(CreateTempDir("2BPostingsBytes3"));
        if (dir3 is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir3)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        Lucene.Index.IndexWriter w3 = new Lucene.Index.IndexWriter(dir3, new Lucene.Index.IndexWriterConfig(null));
        TestUtil.AddIndexesSlowly(w3, subReaders);
        w3.ForceMerge(1);
        w3.Dispose();
        oneMillion.Dispose();
        dir.Dispose();
        dir2.Dispose();
        dir3.Dispose();
    }

    public sealed class MyTokenStream : TokenStream
    {
        private readonly CharTermAttribute termAtt;
        internal int index;
        internal int n;

        public MyTokenStream()
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        }

        public override bool IncrementToken()
        {
            if (index < n)
            {
                ClearAttributes();
                termAtt.                Buffer[0] = 'a';
                termAtt.SetLength(1);
                index++;
                return true;
            }

            return false;
        }

        public override void Reset()
        {
            index = 0;
        }
    }
}