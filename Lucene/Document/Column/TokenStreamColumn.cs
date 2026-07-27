using Lucene.Analysis;
using Lucene.Index;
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

namespace Lucene.Document.Column;
public abstract class TokenStreamColumn : Column
{
    /// <summary>
    /// Creates a TokenStreamColumn with the given field name, type, and density.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if {@code fieldType} is not indexed or not tokenized</exception>
    protected TokenStreamColumn(string name, IndexableFieldType fieldType, DensityEnum density) : base(name, fieldType, density)
    {
        if (fieldType.IndexOptions == IndexOptions.NONE || fieldType.IsTokenized == false)
        {
            throw new ArgumentException("TokenStreamColumn \"" + name + "\" requires fieldType.indexOptions() != NONE and fieldType.tokenized() == true; got" + " indexOptions=" + fieldType.IndexOptions + ", tokenized=" + fieldType.IsTokenized);
        }
    }

    /// <summary>
    /// Returns a fresh tuple cursor starting at the beginning of the batch.
    /// </summary>
    public abstract ObjectTupleCursor<TokenStream> Tuples();
}