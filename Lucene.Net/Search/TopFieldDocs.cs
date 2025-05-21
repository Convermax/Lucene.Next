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

namespace Org.Apache.Lucene.Search;
public class TopFieldDocs : TopDocs
{
    /// <summary>
    /// The fields which were used to sort results by.
    /// </summary>
    public SortField[] fields;
    /// <summary>
    /// Creates one of these objects.
    /// </summary>
    /// <param name = "totalHits">Total number of hits for the query.</param>
    /// <param name = "scoreDocs">The top hits for the query.</param>
    /// <param name = "fields">The sort criteria used to find the top hits.</param>
    public TopFieldDocs(TotalHits totalHits, ScoreDoc[] scoreDocs, SortField[] fields) : base(totalHits, scoreDocs)
    {
        this.fields = fields;
    }
}