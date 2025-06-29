using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Tests.Analysis;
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
[SuppressCodecs("SimpleText", "Direct", "Compressing")]
[TimeoutSuite(millis: 4 * TimeUnits.HOUR)]
public class Test2BPostings : LuceneTestCase
{
    [Nightly]
    public virtual void Test()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BPostings"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(256.0).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(10)).SetOpenMode(IndexWriterConfig.OpenMode.CREATE);
        iwc.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        MergePolicy mp = w.GetConfig().GetMergePolicy();
        if (mp is LogByteSizeMergePolicy)
        {
            // 1 petabyte:
            ((LogByteSizeMergePolicy)(mp)).SetMaxMergeMB(1024 * 1024 * 1024);
        }

        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetOmitNorms(true);
        ft.SetIndexOptions(IndexOptions.DOCS);
        Lucene.Document.Field field = new Lucene.Document.Field("field", new MyTokenStream(), ft);
        doc.Add(field);
        int numDocs = (int.MaxValue / 26) + 1;
        for (int i = 0; i < numDocs; i++)
        {
            w.AddDocument(doc);
            if (VERBOSE && i % 100000 == 0)
            {
                DummySystem.@out.Println(i + " of " + numDocs + "...");
            }
        }

        w.ForceMerge(1);
        w.Dispose();
        dir.Dispose();
    }

    public sealed class MyTokenStream : TokenStream
    {
        private readonly CharTermAttribute termAtt;
        internal int index;

        public MyTokenStream()
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        }

        public override bool IncrementToken()
        {
            if (index <= 'z')
            {
                ClearAttributes();
                termAtt.SetLength(1);
                termAtt.                Buffer[0] = (char)(index++);
                return true;
            }

            return false;
        }

        public override void Reset()
        {
            index = 'a';
        }
    }
}