using Lucene.Analysis;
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

namespace Lucene.Index;
public interface IndexableFieldType
{
    /// <summary>
    /// True if the field's value should be stored
    /// </summary>
    bool IsStored { get; }

    /// <summary>
    /// True if this field's value should be analyzed by the {@link Analyzer}.
    /// 
    /// <p>This has no effect if {@link #indexOptions()} returns IndexOptions.NONE.
    /// </summary>
    // TODO: shouldn't we remove this?  Whether/how a field is
    // tokenized is an impl detail under Field?
    bool IsTokenized { get; }

    /// <summary>
    /// True if this field's indexed form should be also stored into term vectors.
    /// 
    /// <p>This builds a miniature inverted-index for this field which can be accessed in a
    /// document-oriented way from {@link TermVectors#get(int,String)}.
    /// 
    /// <p>This option is illegal if {@link #indexOptions()} returns IndexOptions.NONE.
    /// </summary>
    bool StoreTermVectors { get; }

    /// <summary>
    /// True if this field's token character offsets should also be stored into term vectors.
    /// 
    /// <p>This option is illegal if term vectors are not enabled for the field ({@link
    /// #storeTermVectors()} is false)
    /// </summary>
    bool StoreTermVectorOffsets();
    /// <summary>
    /// True if this field's token positions should also be stored into the term vectors.
    /// 
    /// <p>This option is illegal if term vectors are not enabled for the field ({@link
    /// #storeTermVectors()} is false).
    /// </summary>
    bool StoreTermVectorPositions { get; }

    /// <summary>
    /// True if this field's token payloads should also be stored into the term vectors.
    /// 
    /// <p>This option is illegal if term vector positions are not enabled for the field ({@link
    /// #storeTermVectors()} is false).
    /// </summary>
    bool StoreTermVectorPayloads();
    /// <summary>
    /// True if normalization values should be omitted for the field.
    /// 
    /// <p>This saves memory, but at the expense of scoring quality (length normalization will be
    /// disabled), and if you omit norms, you cannot use index-time boosts.
    /// </summary>
    bool OmitNorms { get; }

    /// <summary>
    /// {@link IndexOptions}, describing what should be recorded into the inverted index
    /// </summary>
    IndexOptions IndexOptions { get; }

    /// <summary>
    /// DocValues {@link DocValuesType}: how the field's value will be indexed into docValues.
    /// </summary>
    DocValuesType DocValuesType();
    /// <summary>
    /// Whether a skip index for doc values should be created on this field.
    /// </summary>
    DocValuesSkipIndexType DocValuesSkipIndexType();
    /// <summary>
    /// If this is positive (representing the number of point dimensions), the field is indexed as a
    /// point.
    /// </summary>
    int PointDimensionCount();
    /// <summary>
    /// The number of dimensions used for the index key
    /// </summary>
    int PointIndexDimensionCount();
    /// <summary>
    /// The number of bytes in each dimension's values.
    /// </summary>
    int PointNumBytes();
    /// <summary>
    /// The number of dimensions of the field's vector value
    /// </summary>
    int VectorDimension();
    /// <summary>
    /// The {@link VectorEncoding} of the field's vector value
    /// </summary>
    VectorEncoding VectorEncoding();
    /// <summary>
    /// The {@link VectorSimilarityFunction} of the field's vector value
    /// </summary>
    VectorSimilarityFunction VectorSimilarityFunction();
    /// <summary>
    /// Attributes for the field type.
    /// 
    /// <p>Attributes are not thread-safe, user must not add attributes while other threads are
    /// indexing documents with this field type.
    /// </summary>
    /// <returns>Map</returns>
    Dictionary<string, string> GetAttributes();
}