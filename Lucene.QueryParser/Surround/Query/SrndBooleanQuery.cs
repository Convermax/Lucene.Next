using Lucene.Search;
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
internal class SrndBooleanQuery
{
    public static void AddQueriesToBoolean(BooleanQuery.Builder bq, IList<Lucene.Search.Query> queries, BooleanClause.Occur occur)
    {
        for (int i = 0; i < queries.Count; i++)
        {
            bq.Add(queries[i], occur);
        }
    }

    public static Lucene.Search.Query MakeBooleanQuery(IList<Lucene.Search.Query> queries, BooleanClause.Occur occur)
    {
        if (queries.Count <= 1)
        {
            throw new InvalidOperationException("Too few subqueries: " + queries.Count);
        }

        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        AddQueriesToBoolean(bq, queries.SubList(0, queries.Count), occur);
        return bq.Build();
    }
}