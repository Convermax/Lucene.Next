using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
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
public class TestCodecHoldsOpenFiles : LuceneTestCase
{
    public virtual void Test()
    {
        BaseDirectoryWrapper d = NewDirectory();
        d.SetCheckIndexOnClose(false);
        // we nuke files, but verify the reader still works
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewField("foo", "bar", TextField.TYPE_NOT_STORED));
            doc.Add(new IntPoint("doc", i));
            doc.Add(new IntPoint("doc2d", i, i));
            doc.Add(new NumericDocValuesField("dv", i));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Commit();
        w.Dispose();
        foreach (string name in d.ListAll())
        {
            d.DeleteFile(name);
        }

        foreach (LeafReaderContext cxt in r.Leaves())
        {
            TestUtil.CheckReader(cxt.Reader());
        }

        r.Dispose();
        d.Dispose();
    }
}