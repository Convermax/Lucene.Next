using Lucene.Index;
using Lucene.Store;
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

namespace Lucene.Misc;
[SuppressForbidden(reason: "System.out required: command line tool")]
public class GetTermInfo
{
    public static void Main(string[] args)
    {
        FSDirectory dir = null;
        string inputStr = null;
        string field = null;
        if (args.Length == 3)
        {
            dir = FSDirectory.Open(new DirectoryInfo(args[0]));
            field = args[1];
            inputStr = args[2];
        }
        else
        {
            Usage();
            DummySystem.Exit(1);
        }

        DoGetTermInfo(dir, new Term(field, inputStr));
    }

    public static void DoGetTermInfo(Lucene.Store.Directory dir, Term term)
    {
        IndexReader reader = DirectoryReader.Open(dir);
        DummySystem.@out.Printf(Locale.ROOT, "%s:%s \t totalTF = %,d \t doc freq = %,d \n", term.Field(), term.Text(), reader.TotalTermFreq(term), reader.DocFreq(term));
    }

    private static void Usage()
    {
        DummySystem.@out.Println("\n\nusage:\n\t" + "java " + typeof(GetTermInfo).GetName() + " <index dir> field term \n\n");
    }
}