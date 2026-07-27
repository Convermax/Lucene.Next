using Lucene.Analysis;
using Lucene.Document;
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
using Number = System.DummyNumber;

namespace Lucene.Index;
public interface IndexableField
{
    /// <summary>
    /// Field name
    /// </summary>
    string Name();
    /// <summary>
    /// {@link IndexableFieldType} describing the properties of this field.
    /// </summary>
    IndexableFieldType FieldType();
    /// <summary>
    /// Creates the TokenStream used for indexing this field. If appropriate, implementations should
    /// use the given Analyzer to create the TokenStreams.
    /// </summary>
    /// <param name = "analyzer">Analyzer that should be used to create the TokenStreams from</param>
    /// <param name = "reuse">TokenStream for a previous instance of this field <b>name</b>. This allows custom
    ///     field types (like StringField and NumericField) that do not use the analyzer to still have
    ///     good performance. Note: the passed-in type may be inappropriate, for example if you mix up
    ///     different types of Fields for the same field name. So it's the responsibility of the
    ///     implementation to check.</param>
    /// <returns>TokenStream value for indexing the document. Should always return a non-null value if
    ///     the field is to be indexed</returns>
    TokenStream TokenStream(Analyzer analyzer, TokenStream reuse);
    /// <summary>
    /// Non-null if this field has a binary value
    /// </summary>
    BytesRef BinaryValue();
    /// <summary>
    /// Non-null if this field has a string value
    /// </summary>
    string StringValue();
    /// <summary>
    /// Non-null if this field has a string value
    /// </summary>
    ICharSequence GetCharSequenceValue()
    {
        return CharBuffer.Wrap(StringValue());
    }

    /// <summary>
    /// Non-null if this field has a Reader value
    /// </summary>
    System.IO.TextReader ReaderValue();
    /// <summary>
    /// Non-null if this field has a numeric value
    /// </summary>
    Number NumericValue();
    /// <summary>
    /// Stored value. This method is called to populate stored fields and must return a non-null value
    /// if the field stored.
    /// </summary>
    StoredValue StoredValue();
    /// <summary>
    /// Describes how this field should be inverted. This must return a non-null value if the field
    /// indexes terms and postings.
    /// </summary>
    InvertableType? InvertableType();
}