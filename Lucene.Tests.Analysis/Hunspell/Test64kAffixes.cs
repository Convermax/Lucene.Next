using Lucene.Store;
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

namespace Lucene.Analysis.Hunspell;
public class Test64kAffixes : LuceneTestCase
{
    public virtual void Test()
    {
        System.IO.DirectoryInfo tempDir = CreateTempDir("64kaffixes");
        System.IO.DirectoryInfo affix = tempDir.Resolve("64kaffixes.aff");
        System.IO.DirectoryInfo dict = tempDir.Resolve("64kaffixes.dic");
        BufferedWriter affixWriter = Files.NewBufferedWriter(affix, StandardCharsets.UTF_8);
        // 65k affixes with flag 1, then an affix with flag 2
        affixWriter.Write("SET UTF-8\nFLAG num\nSFX 1 Y 65536\n");
        for (int i = 0; i < 65536; i++)
        {
            affixWriter.Write("SFX 1 0 " + Integer.ToHexString(i) + " .\n");
        }

        affixWriter.Write("SFX 2 Y 1\nSFX 2 0 s\n");
        affixWriter.Dispose();
        BufferedWriter dictWriter = Files.NewBufferedWriter(dict, StandardCharsets.UTF_8);
        // drink signed with affix 2 (takes -s)
        dictWriter.Write("1\ndrink/2\n");
        dictWriter.Dispose();
        using (System.IO.Stream affStream = Files.NewInputStream(affix))
        using (System.IO.Stream dictStream = Files.NewInputStream(dict))
        using (Lucene.Store.Directory tempDir2 = NewDirectory())
        {
            Dictionary dictionary = new Dictionary(tempDir2, "dictionary", affStream, dictStream);
            Stemmer stemmer = new Stemmer(dictionary);
            // drinks should still stem to drink
            IList<CharsRef> stems = stemmer.Stem("drinks");
            AssertEquals(1, stems.Count);
            AssertEquals("drink", stems[0].ToString());
        }
    }
}