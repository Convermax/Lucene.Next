using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Util;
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
public class TestFieldReuse : BaseTokenStreamTestCase
{
    public virtual void TestStringField()
    {
        Org.Apache.Lucene.Document.Field stringField = new Org.Apache.Lucene.Document.Field("foo", "bar", StringField.TYPE_NOT_STORED);
        // passing null
        TokenStream ts = stringField.TokenStream(null, null);
        AssertTokenStreamContents(ts, new string[] { "bar" }, new int[] { 0 }, new int[] { 3 });
        // now reuse previous stream
        stringField = new Org.Apache.Lucene.Document.Field("foo", "baz", StringField.TYPE_NOT_STORED);
        TokenStream ts2 = stringField.TokenStream(null, ts);
        AssertSame(ts, ts2);
        AssertTokenStreamContents(ts, new string[] { "baz" }, new int[] { 0 }, new int[] { 3 });
        // pass a bogus stream and ensure it's still ok
        stringField = new Org.Apache.Lucene.Document.Field("foo", "beer", StringField.TYPE_NOT_STORED);
        TokenStream bogus = new CannedTokenStream();
        ts = stringField.TokenStream(null, bogus);
        AssertNotSame(ts, bogus);
        AssertTokenStreamContents(ts, new string[] { "beer" }, new int[] { 0 }, new int[] { 4 });
    }

    internal class MyField : IndexableField
    {
        internal TokenStream lastSeen;
        internal TokenStream lastReturned;
        public virtual string Name()
        {
            return "foo";
        }

        public virtual IndexableFieldType FieldType()
        {
            return StringField.TYPE_NOT_STORED;
        }

        public virtual TokenStream TokenStream(Analyzer analyzer, TokenStream reuse)
        {
            lastSeen = reuse;
            return lastReturned = new CannedTokenStream(new Token("unimportant", 0, 10));
        }

        public virtual BytesRef BinaryValue()
        {
            return null;
        }

        public virtual string StringValue()
        {
            return null;
        }

        public virtual System.IO.TextReader ReaderValue()
        {
            return null;
        }

        public virtual Number NumericValue()
        {
            return null;
        }

        public virtual StoredValue StoredValue()
        {
            return null;
        }

        public virtual InvertableType InvertableType()
        {
            return InvertableType.TOKEN_STREAM;
        }
    }

    public virtual void TestIndexWriterActuallyReuses()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        MyField field1 = new MyField();
        iw.AddDocument(Collections.SingletonList(field1));
        TokenStream previous = field1.lastReturned;
        AssertNotNull(previous);
        MyField field2 = new MyField();
        iw.AddDocument(Collections.SingletonList(field2));
        AssertSame(previous, field2.lastSeen);
        iw.Dispose();
        dir.Dispose();
    }
}