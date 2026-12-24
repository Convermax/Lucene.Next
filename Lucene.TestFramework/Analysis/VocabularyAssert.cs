using System.Text;
using Lucene.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Tests.Analysis;

public class VocabularyAssert
{
    /// <summary>
    /// Run a vocabulary test against two data files.
    /// </summary>
    public static void AssertVocabulary(Analyzer a, Stream voc, Stream @out)
    {
        StreamReader vocReader = new StreamReader(voc, Encoding.UTF8);
        StreamReader outputReader = new StreamReader(@out, Encoding.UTF8);
        string inputWord = null;
        while ((inputWord = vocReader.ReadLine()) != null)
        {
            string expectedWord = outputReader.ReadLine();
            JUnitAssert.AssertNotNull(expectedWord);
            BaseTokenStreamTestCase.CheckOneTerm(a, inputWord, expectedWord);
        }
    }

    /// <summary>
    /// Run a vocabulary test against one file: tab separated.
    /// </summary>
    public static void AssertVocabulary(Analyzer a, Stream vocOut)
    {
        StreamReader vocReader = new StreamReader(vocOut, Encoding.UTF8);
        string inputLine = null;
        while ((inputLine = vocReader.ReadLine()) != null)
        {
            if (inputLine.StartsWith("#", StringComparison.Ordinal) || inputLine.Trim().Length == 0)
                continue;
            /* comment */
            string[] words = inputLine.Split("\t");
            BaseTokenStreamTestCase.CheckOneTerm(a, words[0], words[1]);
        }
    }

    /// <summary>
    /// Run a vocabulary test against two data files inside a zip file
    /// </summary>
    public static void AssertVocabulary(Analyzer a, FileSystemInfo zipFile, string voc, string @out)
    {
        FileSystemInfo tmp = LuceneTestCase.CreateTempDir();
        using (Stream @in = Files.NewInputStream(zipFile))
        {
            TestUtil.Unzip(@in, tmp);
        }

        using (Stream v = Files.NewInputStream(tmp.Resolve(voc)))
        using (Stream o = Files.NewInputStream(tmp.Resolve(@out)))
        {
            AssertVocabulary(a, v, o);
        }
    }

    /// <summary>
    /// Run a vocabulary test against a tab-separated data file inside a zip file
    /// </summary>
    public static void AssertVocabulary(Analyzer a, FileSystemInfo zipFile, string vocOut)
    {
        FileSystemInfo tmp = LuceneTestCase.CreateTempDir();
        using (Stream @in = Files.NewInputStream(zipFile))
        {
            TestUtil.Unzip(@in, tmp);
        }

        using (Stream @in = Files.NewInputStream(tmp.Resolve(vocOut)))
        {
            AssertVocabulary(a, @in);
        }
    }
}
