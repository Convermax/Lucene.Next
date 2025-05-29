using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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

namespace Org.Apache.Lucene.Index;
public class TestOmitNorms : LuceneTestCase
{
    // Tests that merging of docs with different omitNorms throws error
    public virtual void TestMixedMergeThrowsError()
    {
        Org.Apache.Lucene.Store.Directory ram = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(ram, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(3).SetMergePolicy(NewLogMergePolicy(2)));
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        // this field will have norms
        FieldType fieldType1 = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType1.SetOmitNorms(false);
        fieldType1.SetStoreTermVectors(false);
        Org.Apache.Lucene.Document.Field f1 = new Org.Apache.Lucene.Document.Field("f1", "This field has norms", fieldType1);
        d.Add(f1);
        // this field will NOT have norms
        FieldType fieldType2 = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType2.SetOmitNorms(true);
        fieldType2.SetStoreTermVectors(false);
        Org.Apache.Lucene.Document.Field f2 = new Org.Apache.Lucene.Document.Field("f2", "This field has NO norms in all docs", fieldType2);
        d.Add(f2);
        for (int i = 0; i < 30; i++)
        {
            writer.AddDocument(d);
        }

        // reverse omitNorms options for f1 and f2
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        d2.Add(new Org.Apache.Lucene.Document.Field("f1", "This field has NO norms", fieldType2));
        d2.Add(new Org.Apache.Lucene.Document.Field("f2", "This field has norms", fieldType1));
        ArgumentException exception = ExpectThrows(typeof(ArgumentException), (() => writer.AddDocument(d2)));
        AssertEquals("cannot change field \"f1\" from omitNorms=false to inconsistent omitNorms=true", exception.GetMessage());
        writer.ForceMerge(1);
        writer.Dispose();
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(ram));
        FieldInfos fi = reader.GetFieldInfos();
        // assert original omitNorms
        AssertTrue("OmitNorms field bit must not be set.", fi.FieldInfo("f1").OmitsNorms() == false);
        AssertTrue("OmitNorms field bit must be set.", fi.FieldInfo("f2").OmitsNorms());
        reader.Dispose();
        ram.Dispose();
    }

    // Make sure first adding docs that do not omitNorms for
    // field X, then adding docs that do omitNorms for that same
    // field,
    public virtual void TestMixedRAM()
    {
        Org.Apache.Lucene.Store.Directory ram = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(ram, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(10).SetMergePolicy(NewLogMergePolicy(2)));
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        // this field will have norms
        Org.Apache.Lucene.Document.Field f1 = NewTextField("f1", "This field has norms", Field.Store.NO);
        d.Add(f1);
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetOmitNorms(true);
        Org.Apache.Lucene.Document.Field f2 = NewField("f2", "This field has NO norms in all docs", customType);
        d.Add(f2);
        for (int i = 0; i < 5; i++)
        {
            writer.AddDocument(d);
        }

        for (int i = 0; i < 20; i++)
        {
            writer.AddDocument(d);
        }

        // force merge
        writer.ForceMerge(1);
        // flush
        writer.Dispose();
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(ram));
        FieldInfos fi = reader.GetFieldInfos();
        AssertTrue("OmitNorms field bit should not be set.", !fi.FieldInfo("f1").OmitsNorms());
        AssertTrue("OmitNorms field bit should be set.", fi.FieldInfo("f2").OmitsNorms());
        reader.Dispose();
        ram.Dispose();
    }

    private void AssertNoNrm(Org.Apache.Lucene.Store.Directory dir)
    {
        string[] files = dir.ListAll();
        for (int i = 0; i < files.Length; i++)
        {
            // TODO: this relies upon filenames
            AssertFalse(files[i].EndsWith(".nrm") || files[i].EndsWith(".len"));
        }
    }

    // Verifies no *.nrm exists when all fields omit norms:
    public virtual void TestNoNrmFile()
    {
        Org.Apache.Lucene.Store.Directory ram = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(ram, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(3).SetMergePolicy(NewLogMergePolicy()));
        LogMergePolicy lmp = (LogMergePolicy)(writer.GetConfig().GetMergePolicy());
        lmp.SetMergeFactor(2);
        lmp.SetNoCFSRatio(0.0);
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetOmitNorms(true);
        Org.Apache.Lucene.Document.Field f1 = NewField("f1", "This field has no norms", customType);
        d.Add(f1);
        for (int i = 0; i < 30; i++)
        {
            writer.AddDocument(d);
        }

        writer.Commit();
        AssertNoNrm(ram);
        // force merge
        writer.ForceMerge(1);
        // flush
        writer.Dispose();
        AssertNoNrm(ram);
        ram.Dispose();
    }
}