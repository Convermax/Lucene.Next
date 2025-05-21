using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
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
public class TestSameTokenSamePosition : LuceneTestCase
{
    /// <summary>
    /// Attempt to reproduce an assertion error that happens only with the trunk version around April
    /// 2011.
    /// </summary>
    public virtual void Test()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("eng", new BugReproTokenStream()));
        riw.AddDocument(doc);
        riw.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Same as the above, but with more docs
    /// </summary>
    public virtual void TestMoreDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 100; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new TextField("eng", new BugReproTokenStream()));
            riw.AddDocument(doc);
        }

        riw.Dispose();
        dir.Dispose();
    }
}

internal sealed class BugReproTokenStream : TokenStream
{
    private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
    private readonly OffsetAttribute offsetAtt = AddAttribute(typeof(OffsetAttribute));
    private readonly PositionIncrementAttribute posIncAtt = AddAttribute(typeof(PositionIncrementAttribute));
    private static readonly int TOKEN_COUNT = 4;
    private int nextTokenIndex = 0;
    private readonly string[] terms = new string[]
    {
        "six",
        "six",
        "drunken",
        "drunken"
    };
    private readonly int[] starts = new int[]
    {
        0,
        0,
        4,
        4
    };
    private readonly int[] ends = new int[]
    {
        3,
        3,
        11,
        11
    };
    private readonly int[] incs = new int[]
    {
        1,
        0,
        1,
        0
    };
    public override bool IncrementToken()
    {
        if (nextTokenIndex < TOKEN_COUNT)
        {
            termAtt.SetEmpty().Append(terms[nextTokenIndex]);
            offsetAtt.SetOffset(starts[nextTokenIndex], ends[nextTokenIndex]);
            posIncAtt.SetPositionIncrement(incs[nextTokenIndex]);
            nextTokenIndex++;
            return true;
        }
        else
        {
            return false;
        }
    }

    public override void Reset()
    {
        base.Reset();
        this.nextTokenIndex = 0;
    }
}