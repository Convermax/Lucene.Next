using Lucene.Tests.Util;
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

namespace Lucene.Queryparser.Surround.Query;
public class Test02Boolean : LuceneTestCase
{
    public static void Main(string[] args)
    {
        TestRunner.Run(new TestSuite(typeof(Test02Boolean)));
    }

    internal readonly string fieldName = "bi";
    internal bool verbose = false;
    internal int maxBasicQueries = 16;
    internal string[] docs1 = new[]
    {
        "word1 word2 word3",
        "word4 word5",
        "ord1 ord2 ord3",
        "orda1 orda2 orda3 word2 worda3",
        "a c e a b c"
    };
    public override void SetUp()
    {
        base.SetUp();
        db1 = new SingleFieldTestDb(Random(), docs1, fieldName);
    }

    internal SingleFieldTestDb db1;
    public virtual void NormalTest1(string query, int[] expdnrs)
    {
        BooleanQueryTestFacade tbq = new BooleanQueryTestFacade(query, expdnrs, db1, fieldName, this, new BasicQueryFactory(maxBasicQueries));
        tbq.SetVerbose(verbose);
        tbq.DoTest();
    }

    public virtual void Test02Terms01()
    {
        int[] expdnrs = new[]
        {
            0
        };
        NormalTest1("word1", expdnrs);
    }

    public virtual void Test02Terms02()
    {
        int[] expdnrs = new[]
        {
            0,
            1,
            3
        };
        NormalTest1("word*", expdnrs);
    }

    public virtual void Test02Terms03()
    {
        int[] expdnrs = new[]
        {
            2
        };
        NormalTest1("ord2", expdnrs);
    }

    public virtual void Test02Terms04()
    {
        int[] expdnrs = new[]
        {
        };
        NormalTest1("kxork*", expdnrs);
    }

    public virtual void Test02Terms05()
    {
        int[] expdnrs = new[]
        {
            0,
            1,
            3
        };
        NormalTest1("wor*", expdnrs);
    }

    public virtual void Test02Terms06()
    {
        int[] expdnrs = new[]
        {
        };
        NormalTest1("ab", expdnrs);
    }

    public virtual void Test02Terms10()
    {
        int[] expdnrs = new[]
        {
        };
        NormalTest1("abc?", expdnrs);
    }

    public virtual void Test02Terms13()
    {
        int[] expdnrs = new[]
        {
            0,
            1,
            3
        };
        NormalTest1("word?", expdnrs);
    }

    public virtual void Test02Terms14()
    {
        int[] expdnrs = new[]
        {
            0,
            1,
            3
        };
        NormalTest1("w?rd?", expdnrs);
    }

    public virtual void Test02Terms20()
    {
        int[] expdnrs = new[]
        {
            0,
            1,
            3
        };
        NormalTest1("w*rd?", expdnrs);
    }

    public virtual void Test02Terms21()
    {
        int[] expdnrs = new[]
        {
            3
        };
        NormalTest1("w*rd??", expdnrs);
    }

    public virtual void Test02Terms22()
    {
        int[] expdnrs = new[]
        {
            3
        };
        NormalTest1("w*?da?", expdnrs);
    }

    public virtual void Test02Terms23()
    {
        int[] expdnrs = new[]
        {
        };
        NormalTest1("w?da?", expdnrs);
    }

    public virtual void Test03And01()
    {
        int[] expdnrs = new[]
        {
            0
        };
        NormalTest1("word1 AND word2", expdnrs);
    }

    public virtual void Test03And02()
    {
        int[] expdnrs = new[]
        {
            3
        };
        NormalTest1("word* and ord*", expdnrs);
    }

    public virtual void Test03And03()
    {
        int[] expdnrs = new[]
        {
            0
        };
        NormalTest1("and(word1,word2)", expdnrs);
    }

    public virtual void Test04Or01()
    {
        int[] expdnrs = new[]
        {
            0,
            3
        };
        NormalTest1("word1 or word2", expdnrs);
    }

    public virtual void Test04Or02()
    {
        int[] expdnrs = new[]
        {
            0,
            1,
            2,
            3
        };
        NormalTest1("word* OR ord*", expdnrs);
    }

    public virtual void Test04Or03()
    {
        int[] expdnrs = new[]
        {
            0,
            3
        };
        NormalTest1("OR (word1, word2)", expdnrs);
    }

    public virtual void Test05Not01()
    {
        int[] expdnrs = new[]
        {
            3
        };
        NormalTest1("word2 NOT word1", expdnrs);
    }

    public virtual void Test05Not02()
    {
        int[] expdnrs = new[]
        {
            0
        };
        NormalTest1("word2* not ord*", expdnrs);
    }

    public virtual void Test06AndOr01()
    {
        int[] expdnrs = new[]
        {
            0
        };
        NormalTest1("(word1 or ab)and or(word2,xyz, defg)", expdnrs);
    }

    public virtual void Test07AndOrNot02()
    {
        int[] expdnrs = new[]
        {
            0
        };
        NormalTest1("or( word2* not ord*, and(xyz,def))", expdnrs);
    }
}