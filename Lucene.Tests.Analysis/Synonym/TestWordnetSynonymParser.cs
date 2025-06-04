using Lucene.Analysis;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Synonym;
public class TestWordnetSynonymParser : BaseTokenStreamTestCase
{
    internal string synonymsFile = "s(100000001,1,'woods',n,1,0).\n" + "s(100000001,2,'wood',n,1,0).\n" + "s(100000001,3,'forest',n,1,0).\n" + "s(100000002,1,'wolfish',n,1,0).\n" + "s(100000002,2,'ravenous',n,1,0).\n" + "s(100000003,1,'king',n,1,1).\n" + "s(100000003,2,'baron',n,1,1).\n" + "s(100000004,1,'king''s evil',n,1,1).\n" + "s(100000004,2,'king''s meany',n,1,1).\n";
    public virtual void TestSynonyms()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        WordnetSynonymParser parser = new WordnetSynonymParser(true, true, analyzer);
        parser.Parse(new System.IO.StringReader(synonymsFile));
        SynonymMap map = parser.Build();
        analyzer.Dispose();
        analyzer = new AnonymousAnalyzer(map);
        /* all expansions */
        AssertAnalyzesTo(analyzer, "Lost in the woods", new string[] { "Lost", "in", "the", "woods", "wood", "forest" }, new int[] { 0, 5, 8, 12, 12, 12 }, new int[] { 4, 7, 11, 17, 17, 17 }, new int[] { 1, 1, 1, 1, 0, 0 });
        /* single quote */
        AssertAnalyzesTo(analyzer, "king", new string[] { "king", "baron" });
        /* multi words */
        AssertAnalyzesTo(analyzer, "king's evil", new string[] { "king's", "king's", "evil", "meany" });
        /* all expansions, test types */
        AssertAnalyzesTo(analyzer, "Lost in the forest", new string[] { "Lost", "in", "the", "forest", "woods", "wood" }, new string[] { "word", "word", "word", "word", "SYNONYM", "SYNONYM" });
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new SynonymFilter(tokenizer, map, false));
        }

        private readonly SynonymMap map;
        public AnonymousAnalyzer(SynonymMap map)
        {
            this.map = map;
        }
    }
}