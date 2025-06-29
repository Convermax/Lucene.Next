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
        Check("lichamelijk", "lichamelijk");
        Check("lichamelijke", "lichamelijk");
        Check("lichamelijkheden", "lichamelijk");
        Check("lichamen", "lichaam");
        Check("lichere", "licher");
        Check("licht", "licht");
        Check("lichtbeeld", "lichtbeeld");
        Check("lichtbruin", "lichtbruin");
        Check("lichtdoorlatende", "lichtdoorlaat");
        Check("lichte", "licht");
        Check("lichten", "licht");
        Check("lichtende", "licht");
        Check("lichtenvoorde", "lichtenvoor");
        Check("lichter", "lichter");
        Check("lichtere", "lichter");
        Check("lichters", "lichter");
        Check("lichtgevoeligheid", "lichtvoel");
        Check("lichtgewicht", "lichtwicht");
        Check("lichtgrijs", "lichtgrijs");
        Check("lichthoeveelheid", "lichthoeveel");
        Check("lichtintensiteit", "lichtintens");
        Check("lichtje", "licht");
        Check("lichtjes", "licht");
        Check("lichtkranten", "lichtkrant");
        Check("lichtkring", "lichtkr");
        Check("lichtkringen", "lichtkr");
        Check("lichtregelsystemen", "lichtrelsysteem");
        Check("lichtste", "licht");
        Check("lichtstromende", "lichtstroom");
        Check("lichtte", "licht");
        Check("lichtten", "licht");
        Check("lichttoetreding", "lichttoetreed");
        Check("lichtverontreinigde", "lichtverontrein");
        Check("lichtzinnige", "lichtzin");
        Check("lid", "lid");
        Check("lidia", "lidia");
        Check("lidmaatschap", "lidmaatschap");
        Check("lidstaten", "lidstaat");
        Check("lidvereniging", "lidvereen");
        Check("opgingen", "opg");
        Check("opglanzing", "opglans");
        Check("opglanzingen", "opglans");
        Check("opglimlachten", "opglimlacht");
        Check("opglimpen", "opglimp");
        Check("opglimpende", "opglimp");
        Check("opglimping", "opglimp");
        Check("opglimpingen", "opglimp");
        Check("opgraven", "opgraaf");
        Check("opgrijnzen", "opgrijns");
        Check("opgrijzende", "opgrijs");
        Check("opgroeien", "opgroei");
        Check("opgroeiende", "opgroeiend");
        Check("opgroeiplaats", "opgroeiplaats");
        Check("ophaal", "ophaal");
        Check("ophaaldienst", "ophaaldienst");
        Check("ophaalkosten", "ophaalkost");
        Check("ophaalsystemen", "ophaalsysteem");
        Check("ophaalt", "ophaalt");
        Check("ophaaltruck", "ophaaltruck");
        Check("ophalen", "ophaal");
        Check("ophalend", "ophaal");
        Check("ophalers", "ophaler");
        Check("ophef", "ophef");
        Check("opheldering", "opheldeer");
        Check("ophemelde", "ophemel");
        Check("ophemelen", "ophemeel");
        Check("opheusden", "opheus");
        Check("ophief", "ophief");
        Check("ophield", "ophield");
        Check("ophieven", "ophief");
        Check("ophoepelt", "ophoepelt");
        Check("ophoog", "ophoog");
        Check("ophoogzand", "ophoogzand");
        Check("ophopen", "ophoop");
        Check("ophoping", "ophoop");
        Check("ophouden", "ophoud");
    }

    public virtual void TestSnowballCorrectness()
    {
        Analyzer a = new DutchAnalyzer();
        CheckOneTerm(a, "opheffen", "ophef");
        CheckOneTerm(a, "opheffende", "ophef");
        CheckOneTerm(a, "opheffing", "ophef");
        a.Dispose();
    }

    public virtual void TestReusableTokenStream()
    {
        Analyzer a = new DutchAnalyzer();
        CheckOneTerm(a, "lichaamsziek", "lichaamsziek");
        CheckOneTerm(a, "lichamelijk", "lichamelijk");
        CheckOneTerm(a, "lichamelijke", "lichamelijk");
        CheckOneTerm(a, "lichamelijkheden", "lichamelijk");
        a.Dispose();
    }

    public virtual void TestExclusionTableViaCtor()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("lichamelijk");
        DutchAnalyzer a = new DutchAnalyzer(CharArraySet.EMPTY_SET, set);
        AssertAnalyzesTo(a, "lichamelijk lichamelijke", new string[] { "lichamelijk", "lichamelijk" });
        a.Dispose();
        a = new DutchAnalyzer(CharArraySet.EMPTY_SET, set);
        AssertAnalyzesTo(a, "lichamelijk lichamelijke", new string[] { "lichamelijk", "lichamelijk" });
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
        DutchAnalyzer a = new DutchAnalyzer(CharArraySet.EMPTY_SET, CharArraySet.EMPTY_SET, CharArrayMap<string>.EmptyMap<string>());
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