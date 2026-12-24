using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestSameTokenSamePosition : LuceneTestCase
{
    /// <summary>
    /// Attempt to reproduce an assertion error that happens only with the trunk version around April
    /// 2011.
    /// </summary>
    public virtual void Test()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 100; i++)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new TextField("eng", new BugReproTokenStream()));
            riw.AddDocument(doc);
        }

        riw.Dispose();
        dir.Dispose();
    }
}

internal sealed class BugReproTokenStream : TokenStream
{
    private readonly CharTermAttribute termAtt;
    private readonly OffsetAttribute offsetAtt;
    private readonly PositionIncrementAttribute posIncAtt;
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

    public BugReproTokenStream()
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
    }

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
