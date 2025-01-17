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
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Lucene.Search;
public class FieldDoc : ScoreDoc
{
    /// <summary>
    /// Expert: The values which are used to sort the referenced document. The order of these will
    /// match the original sort criteria given by a Sort object. Each Object will have been returned
    /// from the <code>value</code> method corresponding FieldComparator used to sort this field.
    /// </summary>
    /// <remarks>
    /// @seeSort
    /// @seeIndexSearcher#search(Query,int,Sort)
    /// </remarks>
    public Array fields;
    /// <summary>
    /// Expert: Creates one of these objects with empty sort information.
    /// </summary>
    public FieldDoc(int doc, float score) : base(doc, score)
    {
    }

    /// <summary>
    /// Expert: Creates one of these objects with the given sort information.
    /// </summary>
    public FieldDoc(int doc, float score, Array fields) : base(doc, score)
    {
        this.fields = fields;
    }

    /// <summary>
    /// Expert: Creates one of these objects with the given sort information.
    /// </summary>
    public FieldDoc(int doc, float score, object[] fields, int shardIndex) : base(doc, score, shardIndex)
    {
        this.fields = fields;
    }

    // A convenience method for debugging.
    public override string ToString()
    {
        // super.toString returns the doc and score information, so just add the
        // fields information
        StringBuilder sb = new StringBuilder(base.ToString());
        sb.Append(" fields=");
        sb.Append(DummyArrays.ToString(fields));
        return sb.ToString();
    }
}