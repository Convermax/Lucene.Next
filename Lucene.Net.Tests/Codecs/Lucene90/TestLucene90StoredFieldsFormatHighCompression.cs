using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene100;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Codecs.Lucene90;
public class TestLucene90StoredFieldsFormatHighCompression : BaseStoredFieldsFormatTestCase
{
    protected override Codec GetCodec()
    {
        return new Lucene100Codec(Lucene100Codec.Mode.BEST_COMPRESSION);
    }

    /// <summary>
    /// Change compression params (leaving it the same for old segments) and tests that nothing breaks.
    /// </summary>
    public virtual void TestMixedCompressions()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        for (int i = 0; i < 10; i++)
        {
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetCodec(new Lucene100Codec(RandomPicks.RandomFrom(Random(), Lucene100Codec.Mode.Values())));
            Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StoredField("field1", "value1"));
            doc.Add(new StoredField("field2", "value2"));
            iw.AddDocument(doc);
            if (Random().NextInt(4) == 0)
            {
                iw.ForceMerge(1);
            }

            iw.Commit();
            iw.Dispose();
        }

        Org.Apache.Lucene.Index.DirectoryReader ir = DirectoryReader.Open(dir);
        AssertEquals(10, ir.NumDocs());
        StoredFields storedFields = ir.StoredFields();
        for (int i = 0; i < 10; i++)
        {
            Org.Apache.Lucene.Document.Document doc = storedFields.Document(i);
            AssertEquals("value1", doc["field1"]);
            AssertEquals("value2", doc["field2"]);
        }

        ir.Dispose();
        // checkindex
        dir.Dispose();
    }

    public virtual void TestInvalidOptions()
    {
        ExpectThrows(typeof(NullReferenceException), (() =>
        {
            new Lucene100Codec(null);
        }));
        ExpectThrows(typeof(NullReferenceException), (() =>
        {
            new Lucene90StoredFieldsFormat(null);
        }));
    }
}