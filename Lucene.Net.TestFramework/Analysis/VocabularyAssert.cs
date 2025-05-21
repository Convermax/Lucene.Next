using Org.Apache.Lucene.Analysis;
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

namespace Org.Apache.Lucene.Tests.Analysis;
public class VocabularyAssert
{
    /// <summary>
    /// Run a vocabulary test against two data files.
    /// </summary>
    public static void AssertVocabulary(Analyzer a, System.IO.Stream voc, System.IO.Stream @out)
    {
        System.IO.StreamReader vocReader = new System.IO.StreamReader(new System.IO.StreamReader(voc, StandardCharsets.UTF_8));
        System.IO.StreamReader outputReader = new System.IO.StreamReader(new System.IO.StreamReader(@out, StandardCharsets.UTF_8));
        string inputWord = null;
        while ((inputWord = vocReader.ReadLine()) != null)
        {
            string expectedWord = outputReader.ReadLine();
            DummyAssert.AssertNotNull(expectedWord);
            BaseTokenStreamTestCase.CheckOneTerm(a, inputWord, expectedWord);
        }
    }

    /// <summary>
    /// Run a vocabulary test against one file: tab separated.
    /// </summary>
    public static void AssertVocabulary(Analyzer a, System.IO.Stream vocOut)
    {
        System.IO.StreamReader vocReader = new System.IO.StreamReader(new System.IO.StreamReader(vocOut, StandardCharsets.UTF_8));
        string inputLine = null;
        while ((inputLine = vocReader.ReadLine()) != null)
        {
            if (inputLine.StartsWith("#") || inputLine.Trim().Length() == 0)
                continue;
            /* comment */
            string[] words = inputLine.Split("\t");
            BaseTokenStreamTestCase.CheckOneTerm(a, words[0], words[1]);
        }
    }

    /// <summary>
    /// Run a vocabulary test against two data files inside a zip file
    /// </summary>
    public static void AssertVocabulary(Analyzer a, System.IO.DirectoryInfo zipFile, string voc, string @out)
    {
        System.IO.DirectoryInfo tmp = LuceneTestCase.CreateTempDir();
        using (System.IO.Stream @in = Files.NewInputStream(zipFile))
        {
            TestUtil.Unzip(@in, tmp);
        }

        using (System.IO.Stream v = Files.NewInputStream(tmp.Resolve(voc)))
        using (System.IO.Stream o = Files.NewInputStream(tmp.Resolve(@out)))
        {
            AssertVocabulary(a, v, o);
        }
    }

    /// <summary>
    /// Run a vocabulary test against a tab-separated data file inside a zip file
    /// </summary>
    public static void AssertVocabulary(Analyzer a, System.IO.DirectoryInfo zipFile, string vocOut)
    {
        System.IO.DirectoryInfo tmp = LuceneTestCase.CreateTempDir();
        using (System.IO.Stream @in = Files.NewInputStream(zipFile))
        {
            TestUtil.Unzip(@in, tmp);
        }

        using (System.IO.Stream @in = Files.NewInputStream(tmp.Resolve(vocOut)))
        {
            AssertVocabulary(a, @in);
        }
    }
}