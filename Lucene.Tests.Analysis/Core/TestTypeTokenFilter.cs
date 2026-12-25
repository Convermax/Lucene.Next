using System.Text;
using Lucene.Analysis.Standard;
using Lucene.Analysis.TokenAttributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Analysis.Core;

public class TestTypeTokenFilter : BaseTokenStreamTestCase
{
    public virtual void TestTypeFilter()
    {
        StringReader reader = new StringReader("121 is palindrome, while 123 is not");
        HashSet<string> stopTypes = AsSet("<NUM>");
        StandardTokenizer input = new StandardTokenizer(NewAttributeFactory());
        input.SetReader(reader);
        TokenStream stream = new TypeTokenFilter(input, stopTypes);
        AssertTokenStreamContents(stream, new string[] { "is", "palindrome", "while", "is", "not" });
    }

    /// <summary>
    /// Test Position increments applied by TypeTokenFilter with and without enabling this option.
    /// </summary>
    public virtual void TestStopPositions()
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 10; i < 20; i++)
        {
            if (i % 3 != 0)
            {
                sb.Append(i).Append(" ");
            }
            else
            {
                string w = English.IntToEnglish(i).Trim();
                sb.Append(w).Append(" ");
            }
        }

        Log(sb.ToString());
        string[] stopTypes = new string[]
        {
            "<NUM>"
        };
        HashSet<string> stopSet = AsSet(stopTypes);
        // with increments
        StringReader reader = new StringReader(sb.ToString());
        StandardTokenizer input = new StandardTokenizer();
        input.SetReader(reader);
        TypeTokenFilter typeTokenFilter = new TypeTokenFilter(input, stopSet);
        TestPositions(typeTokenFilter);
    }

    private void TestPositions(TypeTokenFilter stpf)
    {
        ITypeAttribute typeAtt = stpf.GetAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        ICharTermAttribute termAttribute = stpf.GetAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        IPositionIncrementAttribute posIncrAtt = stpf.GetAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        stpf.Reset();
        while (stpf.IncrementToken())
        {
            Log("Token: " + termAttribute.ToString() + ": " + typeAtt.Type() + " - " + posIncrAtt.GetPositionIncrement());
            AssertEquals("if position increment is enabled the positionIncrementAttribute value should be 3, otherwise 1", posIncrAtt.GetPositionIncrement(), 3);
        }

        stpf.End();
        stpf.Dispose();
    }

    public virtual void TestTypeFilterWhitelist()
    {
        StringReader reader = new StringReader("121 is palindrome, while 123 is not");
        ISet<string> stopTypes = Collections.Singleton("<NUM>");
        StandardTokenizer input = new StandardTokenizer(NewAttributeFactory());
        input.SetReader(reader);
        TokenStream stream = new TypeTokenFilter(input, stopTypes, true);
        AssertTokenStreamContents(stream, new string[] { "121", "123" });
    }

    // print debug info depending on VERBOSE
    private static void Log(string s)
    {
        if (VERBOSE)
        {
            JavaSystem.Out.Println(s);
        }
    }
}
