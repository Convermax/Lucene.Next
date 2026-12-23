using Lucene.Codecs;
using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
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

namespace Lucene.Index;
public class TestDuelingCodecs : LuceneTestCase
{
    internal Lucene.Store.Directory leftDir;
    internal IndexReader leftReader;
    internal Codec leftCodec;
    internal Lucene.Store.Directory rightDir;
    internal IndexReader rightReader;
    internal Codec rightCodec;
    internal RandomIndexWriter leftWriter;
    internal RandomIndexWriter rightWriter;
    internal int seed;
    // for debugging
    internal string info;
    public override void SetUp()
    {
        base.SetUp();
        leftCodec = Codec.ForName("SimpleText");
        rightCodec = new RandomCodec(Random());
        leftDir = NewFSDirectory(CreateTempDir("leftDir"));
        rightDir = NewFSDirectory(CreateTempDir("rightDir"));
        seed = Random().NextInt();
        // must use same seed because of random payloads, etc
        int maxTermLength = TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH);
        MockAnalyzer leftAnalyzer = new MockAnalyzer(new Random(seed));
        leftAnalyzer.SetMaxTokenLength(maxTermLength);
        MockAnalyzer rightAnalyzer = new MockAnalyzer(new Random(seed));
        rightAnalyzer.SetMaxTokenLength(maxTermLength);
        // but these can be different
        // TODO: this turns this into a really big test of Multi*, is that what we want?
        Lucene.Index.IndexWriterConfig leftConfig = NewIndexWriterConfig(leftAnalyzer);
        leftConfig.SetCodec(leftCodec);
        // preserve docids
        leftConfig.SetMergePolicy(NewLogMergePolicy());
        Lucene.Index.IndexWriterConfig rightConfig = NewIndexWriterConfig(rightAnalyzer);
        rightConfig.SetCodec(rightCodec);
        // preserve docids
        rightConfig.SetMergePolicy(NewLogMergePolicy());
        // must use same seed because of random docvalues fields, etc
        leftWriter = new RandomIndexWriter(new Random(seed), leftDir, leftConfig);
        rightWriter = new RandomIndexWriter(new Random(seed), rightDir, rightConfig);
        info = "left: " + leftCodec.ToString() + " / right: " + rightCodec.ToString();
    }

    public override void Dispose()
    {
        IOUtils.Dispose(leftWriter, rightWriter, leftReader, rightReader, leftDir, rightDir);
        base.Dispose();
    }

    /// <summary>
    /// populates a writer with random stuff. this must be fully reproducible with the seed!
    /// </summary>
    public static void CreateRandomIndex(int numdocs, RandomIndexWriter writer, int seed)
    {
        Random random = new Random(seed);
        RandomLongValues numericValues = RandomLongValues.Random(random);
        // primary source for our data is from linefiledocs, it's realistic.
        LineFileDocs lineFileDocs = new LineFileDocs(random);
        // TODO: we should add other fields that use things like docs&freqs but omit positions,
        // because linefiledocs doesn't cover all the possibilities.
        for (int i = 0; i < numdocs; i++)
        {
            Lucene.Document.Document document = lineFileDocs.NextDoc();
            // grab the title and add some SortedSet instances for fun
            string title = document["titleTokenized"];
            string[] split = title.SplitRegex("\\s+");
            document.RemoveFields("sortedset");
            foreach (string trash in split)
            {
                document.Add(new SortedSetDocValuesField("sortedset", new BytesRef(trash)));
            }

            // add a sorted dv field sometimes
            document.RemoveFields("sparseset");
            if (random.NextBoolean())
            {
                document.Add(new SortedDocValuesField("sparseset", new BytesRef(title)));
            }

            // add a numeric dv field sometimes
            document.RemoveFields("sparsenumeric");
            if (random.NextInt(4) == 2)
            {
                document.Add(new NumericDocValuesField("sparsenumeric", numericValues.NextValue()));
            }

            // add sortednumeric sometimes
            document.RemoveFields("sparsesortednum");
            if (random.NextInt(5) == 1)
            {
                document.Add(new SortedNumericDocValuesField("sparsesortednum", numericValues.NextValue()));
                if (random.NextBoolean())
                {
                    document.Add(new SortedNumericDocValuesField("sparsesortednum", numericValues.NextValue()));
                }
            }

            writer.AddDocument(document);
        }

        lineFileDocs.Dispose();
    }

    /// <summary>
    /// checks the two indexes are equivalent
    /// </summary>
     // we use a small amount of docs here, so it works with any codec
    public virtual void TestEquals()
    {
        int numdocs = AtLeast(20);
        CreateRandomIndex(numdocs, leftWriter, seed);
        CreateRandomIndex(numdocs, rightWriter, seed);
        leftReader = leftWriter.GetReader();
        rightReader = rightWriter.GetReader();
        AssertReaderEquals(info, leftReader, rightReader);
    }

    public virtual void TestCrazyReaderEquals()
    {
        int numdocs = AtLeast(20);
        CreateRandomIndex(numdocs, leftWriter, seed);
        CreateRandomIndex(numdocs, rightWriter, seed);
        leftReader = WrapReader(leftWriter.GetReader());
        rightReader = WrapReader(rightWriter.GetReader());
        // check that our readers are valid
        TestUtil.CheckReader(leftReader);
        TestUtil.CheckReader(rightReader);
        AssertReaderEquals(info, leftReader, rightReader);
    }
}