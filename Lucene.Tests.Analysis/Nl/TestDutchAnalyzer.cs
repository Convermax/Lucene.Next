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

namespace Lucene.Analysis.Nl;
public class TestDutchAnalyzer : BaseTokenStreamTestCase
{
    public virtual void TestWithSnowballExamples()
    {
        Check("lichaamsziek", "lichaamsziek");
        Check("lichamelijk", "licham");
        Check("lichamelijke", "licham");
        Check("lichamelijkheden", "licham");
        Check("lichamen", "licham");
        Check("lichere", "licher");
        Check("licht", "licht");
        Check("lichtbeeld", "lichtbeeld");
        Check("lichtbruin", "lichtbruin");
        Check("lichtdoorlatende", "lichtdoorlat");
        Check("lichte", "licht");
        Check("lichten", "licht");
        Check("lichtende", "lichtend");
        Check("lichtenvoorde", "lichtenvoord");
        Check("lichter", "lichter");
        Check("lichtere", "lichter");
        Check("lichters", "lichter");
        Check("lichtgevoeligheid", "lichtgevoel");
        Check("lichtgewicht", "lichtgewicht");
        Check("lichtgrijs", "lichtgrijs");
        Check("lichthoeveelheid", "lichthoevel");
        Check("lichtintensiteit", "lichtintensiteit");
        Check("lichtje", "lichtj");
        Check("lichtjes", "lichtjes");
        Check("lichtkranten", "lichtkrant");
        Check("lichtkring", "lichtkring");
        Check("lichtkringen", "lichtkring");
        Check("lichtregelsystemen", "lichtregelsystem");
        Check("lichtste", "lichtst");
        Check("lichtstromende", "lichtstrom");
        Check("lichtte", "licht");
        Check("lichtten", "licht");
        Check("lichttoetreding", "lichttoetred");
        Check("lichtverontreinigde", "lichtverontreinigd");
        Check("lichtzinnige", "lichtzinn");
        Check("lid", "lid");
        Check("lidia", "lidia");
        Check("lidmaatschap", "lidmaatschap");
        Check("lidstaten", "lidstat");
        Check("lidvereniging", "lidveren");
        Check("opgingen", "opging");
        Check("opglanzing", "opglanz");
        Check("opglanzingen", "opglanz");
        Check("opglimlachten", "opglimlacht");
        Check("opglimpen", "opglimp");
        Check("opglimpende", "opglimp");
        Check("opglimping", "opglimp");
        Check("opglimpingen", "opglimp");
        Check("opgraven", "opgrav");
        Check("opgrijnzen", "opgrijnz");
        Check("opgrijzende", "opgrijz");
        Check("opgroeien", "opgroei");
        Check("opgroeiende", "opgroei");
        Check("opgroeiplaats", "opgroeiplat");
        Check("ophaal", "ophal");
        Check("ophaaldienst", "ophaaldienst");
        Check("ophaalkosten", "ophaalkost");
        Check("ophaalsystemen", "ophaalsystem");
        Check("ophaalt", "ophaalt");
        Check("ophaaltruck", "ophaaltruck");
        Check("ophalen", "ophal");
        Check("ophalend", "ophal");
        Check("ophalers", "ophaler");
        Check("ophef", "ophef");
        Check("opheldering", "ophelder");
        Check("ophemelde", "ophemeld");
        Check("ophemelen", "ophemel");
        Check("opheusden", "opheusd");
        Check("ophief", "ophief");
        Check("ophield", "ophield");
        Check("ophieven", "ophiev");
        Check("ophoepelt", "ophoepelt");
        Check("ophoog", "ophog");
        Check("ophoogzand", "ophoogzand");
        Check("ophopen", "ophop");
        Check("ophoping", "ophop");
        Check("ophouden", "ophoud");
    }

    public virtual void TestSnowballCorrectness()
    {
        Analyzer a = new DutchAnalyzer();
        CheckOneTerm(a, "opheffen", "opheff");
        CheckOneTerm(a, "opheffende", "opheff");
        CheckOneTerm(a, "opheffing", "opheff");
        a.Dispose();
    }

    public virtual void TestReusableTokenStream()
    {
        Analyzer a = new DutchAnalyzer();
        CheckOneTerm(a, "lichaamsziek", "lichaamsziek");
        CheckOneTerm(a, "lichamelijk", "licham");
        CheckOneTerm(a, "lichamelijke", "licham");
        CheckOneTerm(a, "lichamelijkheden", "licham");
        a.Dispose();
    }

    public virtual void TestExclusionTableViaCtor()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("lichamelijk");
        DutchAnalyzer a = new DutchAnalyzer(CharArraySet.EMPTY_SET, set);
        AssertAnalyzesTo(a, "lichamelijk lichamelijke", new string[] { "lichamelijk", "licham" });
        a.Dispose();
        a = new DutchAnalyzer(CharArraySet.EMPTY_SET, set);
        AssertAnalyzesTo(a, "lichamelijk lichamelijke", new string[] { "lichamelijk", "licham" });
        a.Dispose();
    }

    /// <summary>
    /// check that the default stem overrides are used even if you use a non-default ctor.
    /// </summary>
    public virtual void TestStemOverrides()
    {
        DutchAnalyzer a = new DutchAnalyzer(CharArraySet.EMPTY_SET);
        CheckOneTerm(a, "fiets", "fiets");
        a.Dispose();
    }

    public virtual void TestEmptyStemDictionary()
    {
        DutchAnalyzer a = new DutchAnalyzer(CharArraySet.EMPTY_SET, CharArraySet.EMPTY_SET, CharArrayMap.EmptyMap());
        CheckOneTerm(a, "fiets", "fiet");
        a.Dispose();
    }

    /// <summary>
    /// Test that stopwords are not case sensitive
    /// </summary>
    public virtual void TestStopwordsCasing()
    {
        DutchAnalyzer a = new DutchAnalyzer();
        AssertAnalyzesTo(a, "Zelf", new string[] { });
        a.Dispose();
    }

    private void Check(string input, string expected)
    {
        Analyzer analyzer = new DutchAnalyzer();
        CheckOneTerm(analyzer, input, expected);
        analyzer.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new DutchAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }
}