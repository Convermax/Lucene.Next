using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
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

namespace Lucene.Queryparser.Surround.Query;
public class SingleFieldTestDb
{
    private Lucene.Store.Directory db;
    private string[] docs;
    private string fieldName;
    public SingleFieldTestDb(Random random, string[] documents, string fName)
    {
        try
        {
            db = new MockDirectoryWrapper(random, new ByteBuffersDirectory());
            docs = documents;
            fieldName = fName;
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(db, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(random)));
            for (int j = 0; j < docs.Length; j++)
            {
                Lucene.Document.Document d = new Lucene.Document.Document();
                d.Add(new TextField(fieldName, docs[j], Field.Store.NO));
                writer.AddDocument(d);
            }

            writer.Dispose();
        }
        catch (IOException ioe)
        {
            throw new Exception(nameof(IOException), ioe);
        }
    }

    internal virtual Lucene.Store.Directory GetDb()
    {
        return db;
    }

    internal virtual string[] GetDocs()
    {
        return docs;
    }

    internal virtual string GetFieldname()
    {
        return fieldName;
    }
}