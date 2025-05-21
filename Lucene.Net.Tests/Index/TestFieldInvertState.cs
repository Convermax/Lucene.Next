using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Util;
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
public class TestFieldInvertState : LuceneTestCase
{
    /// <summary>
    /// Similarity holds onto the FieldInvertState for subsequent verification.
    /// </summary>
    private class NeverForgetsSimilarity : Similarity
    {
        public FieldInvertState lastState;
        private static readonly NeverForgetsSimilarity INSTANCE = new NeverForgetsSimilarity();
        private NeverForgetsSimilarity()
        {
        }

        public override long ComputeNorm(FieldInvertState state)
        {
            this.lastState = state;
            return 1;
        }

        public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
        {
            throw new NotSupportedException();
        }
    }

    public virtual void TestBasic()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetSimilarity(NeverForgetsSimilarity.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTokenStream(new Token("a", 0, 1), new Token("b", 2, 3), new Token("c", 4, 5)), TextField.TYPE_NOT_STORED);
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetSimilarity(NeverForgetsSimilarity.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        int numTokens = AtLeast(10000);
        Token[] tokens = new Token[numTokens];
        Dictionary<Character, int> counts = new Dictionary();
        int numStacked = 0;
        int maxTermFreq = 0;
        int pos = -1;
        for (int i = 0; i < numTokens; i++)
        {
            char tokenChar = (char)(('a' + Random().NextInt(numUniqueTokens)));
            int oldCount = counts[tokenChar];
            int newCount;
            if (oldCount == null)
            {
                newCount = 1;
            }
            else
            {
                newCount = 1 + oldCount;
            }

            counts.Put(tokenChar, newCount);
            maxTermFreq = Math.Max(maxTermFreq, newCount);
            Token token = new Token(Character.ToString(tokenChar), 2 * i, 2 * i + 1);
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

        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTokenStream(tokens), TextField.TYPE_NOT_STORED);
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