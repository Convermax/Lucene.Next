using Lucene.Codecs;
using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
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
[SuppressFileSystems("ExtrasFS")]
public class TestAllFilesDetectMismatchedChecksum : LuceneTestCase
{
    public virtual void Test()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetCodec(TestUtil.GetDefaultCodec());
        // Disable CFS, which makes it harder to test due to its double checksumming
        conf.SetUseCompoundFile(false);
        conf.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType textWithTermVectorsType = new FieldType(TextField.TYPE_STORED);
        textWithTermVectorsType.SetStoreTermVectors(true);
        Lucene.Document.Field text = new Lucene.Document.Field("text", "", textWithTermVectorsType);
        doc.Add(text);
        Lucene.Document.Field termString = new StringField("string", "", Field.Store.YES);
        doc.Add(termString);
        Lucene.Document.Field dvString = new SortedDocValuesField("string", new BytesRef());
        doc.Add(dvString);
        Lucene.Document.Field pointNumber = new LongPoint("long", 0L);
        doc.Add(pointNumber);
        Lucene.Document.Field dvNumber = new NumericDocValuesField("long", 0L);
        doc.Add(dvNumber);
        KnnFloatVectorField vector = new KnnFloatVectorField("vector", new float[16]);
        doc.Add(vector);
        for (int i = 0; i < 100; i++)
        {
            text.SetStringValue(TestUtil.RandomAnalysisString(Random(), 20, true));
            string randomString = TestUtil.RandomSimpleString(Random(), 5);
            termString.SetStringValue(randomString);
            dvString.SetBytesValue(new BytesRef(randomString));
            long number = Random().NextInt(10);
            pointNumber.SetLongValue(number);
            dvNumber.SetLongValue(number);
            DummyArrays.Fill(vector.VectorValue(), i % 4);
            riw.AddDocument(doc);
        }

        riw.DeleteDocuments(LongPoint.NewRangeQuery("long", 0, 2));
        riw.Dispose();
        CheckMismatchedChecksum(dir);
        dir.Dispose();
    }

    private void CheckMismatchedChecksum(Lucene.Store.Directory dir)
    {
        foreach (string name in dir.ListAll())
        {
            if (name.Equals(IndexWriter.WRITE_LOCK_NAME) == false)
            {
                CorruptFile(dir, name);
            }
        }
    }

    private void CorruptFile(Lucene.Store.Directory dir, string victim)
    {
        using (BaseDirectoryWrapper dirCopy = NewDirectory())
        {
            dirCopy.SetCheckIndexOnClose(false);
            long victimLength = dir.FileLength(victim);
            long flipOffset = TestUtil.NextLong(Random(), Math.Max(0, victimLength - CodecUtil.FooterLength()), victimLength - 1);
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: now corrupt file " + victim + " by changing byte at offset " + flipOffset + " (length= " + victimLength + ")");
            }

            foreach (string name in dir.ListAll())
            {
                if (name.Equals(victim) == false)
                {
                    dirCopy.CopyFrom(dir, name, name, IOContext.DEFAULT);
                }
                else
                {
                    using (Lucene.Store.IndexOutput @out = dirCopy.CreateOutput(name, IOContext.DEFAULT))
                    using (IndexInput @in = dir.OpenInput(name, IOContext.READONCE))
                    {
                        @out.CopyBytes(@in, flipOffset);
                        @out.WriteByte((byte)((@in.ReadByte() + TestUtil.NextInt(Random(), 0x01, 0xFF))));
                        @out.CopyBytes(@in, victimLength - flipOffset - 1);
                    }
                }

                dirCopy.Sync(Collections.Singleton(name));
            }

            // corruption must be detected
            ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() =>
            {
                using (IndexReader reader = DirectoryReader.Open(dirCopy))
                {
                    foreach (LeafReaderContext context in reader.Leaves())
                    {
                        context.Reader().CheckIntegrity();
                    }
                }
            }));
        }
    }
}