using Lucene.Document;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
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
public class TestFieldInvertState : LuceneTestCase
{
    /// <summary>
    /// Similarity holds onto the FieldInvertState for subsequent verification.
    /// </summary>
    private class NeverForgetsSimilarity : Similarity
    {
        public FieldInvertState lastState;
        internal static readonly NeverForgetsSimilarity INSTANCE = new NeverForgetsSimilarity();
        private NeverForgetsSimilarity()
        {
        }

        public override long ComputeNorm(FieldInvertState state)
        {
            this.lastState = state;
            return 1;
        }

        public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
        {
            throw new NotSupportedException();
        }
    }

    public virtual void TestBasic()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetSimilarity(NeverForgetsSimilarity.INSTANCE);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTokenStream(new Token("a", 0, 1), new Token("b", 2, 3), new Token("c", 4, 5)), TextField.TYPE_NOT_STORED);
        doc.Add(field);
        w.AddDocument(doc);
        FieldInvertState fis = NeverForgetsSimilarity.INSTANCE.lastState;
        AssertEquals(1, fis.GetMaxTermFrequency());
        AssertEquals(3, fis.GetUniqueTermCount());
        AssertEquals(0, fis.GetNumOverlap());
        AssertEquals(3, fis.GetLength());
        IOUtils.Dispose(w, dir);
    }

    public virtual void TestRandom()
    {
        int numUniqueTokens = TestUtil.NextInt(Random(), 1, 25);
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetSimilarity(NeverForgetsSimilarity.INSTANCE);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        int numTokens = AtLeast(10000);
        Token[] tokens = new Token[numTokens];
        Dictionary<char, int> counts = new Dictionary<char, int>();
        int numStacked = 0;
        int maxTermFreq = 0;
        int pos = -1;
        for (int i = 0; i < numTokens; i++)
        {
            char tokenChar = (char)(('a' + Random().NextInt(numUniqueTokens)));
            int? oldCount = counts.GetValueOrDefaultNullable(tokenChar);
            int newCount;
            if (oldCount == null)
            {
                newCount = 1;
            }
            else
            {
                newCount = 1 + oldCount.Value;
            }

            counts.Put(tokenChar, newCount);
            maxTermFreq = Math.Max(maxTermFreq, newCount);
            Token token = new Token(Convert.ToString(tokenChar), 2 * i, 2 * i + 1);
            if (i > 0 && Random().NextInt(7) == 3)
            {
                token.SetPositionIncrement(0);
                numStacked++;
            }
            else
            {
                pos++;
            }

            tokens[i] = token;
        }

        Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTokenStream(tokens), TextField.TYPE_NOT_STORED);
        doc.Add(field);
        w.AddDocument(doc);
        FieldInvertState fis = NeverForgetsSimilarity.INSTANCE.lastState;
        AssertEquals(maxTermFreq, fis.GetMaxTermFrequency());
        AssertEquals(counts.Count, fis.GetUniqueTermCount());
        AssertEquals(numStacked, fis.GetNumOverlap());
        AssertEquals(numTokens, fis.GetLength());
        AssertEquals(pos, fis.GetPosition());
        IOUtils.Dispose(w, dir);
    }
}