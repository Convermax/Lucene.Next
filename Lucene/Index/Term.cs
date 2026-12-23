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

namespace Lucene.Index;
public sealed class Term : IComparable<Term>, IEquatable<object>, Accountable
{
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(Term)) + RamUsageEstimator.ShallowSizeOfInstance(typeof(BytesRef));
    internal string field;
    internal BytesRef bytes;
    /// <summary>
    /// Constructs a Term with the given field and bytes.
    /// 
    /// <p>Note that a null field or null bytes value results in undefined behavior for most Lucene
    /// APIs that accept a Term parameter.
    /// 
    /// <p>The provided BytesRef is copied when it is non null.
    /// </summary>
    public Term(string fld, BytesRef bytes)
    {
        field = fld;
        this.bytes = bytes == null ? null : BytesRef.DeepCopyOf(bytes);
    }

    /// <summary>
    /// Constructs a Term with the given field and the bytes from a builder.
    /// 
    /// <p>Note that a null field value results in undefined behavior for most Lucene APIs that accept
    /// a Term parameter.
    /// </summary>
    public Term(string fld, BytesRefBuilder bytesBuilder)
    {
        field = fld;
        this.bytes = bytesBuilder.ToBytesRef();
    }

    /// <summary>
    /// Constructs a Term with the given field and text.
    /// 
    /// <p>Note that a null field or null text value results in undefined behavior for most Lucene APIs
    /// that accept a Term parameter.
    /// </summary>
    public Term(string fld, string text) : this(fld, new BytesRef(text))
    {
    }

    /// <summary>
    /// Constructs a Term with the given field and empty text. This serves two purposes: 1) reuse of a
    /// Term with the same field. 2) pattern for a query.
    /// </summary>
    /// <param name = "fld">field's name</param>
    public Term(string fld) : this(fld, new BytesRef())
    {
    }

    /// <summary>
    /// Returns the field of this term. The field indicates the part of a document which this term came
    /// from.
    /// </summary>
    public string Field()
    {
        return field;
    }

    /// <summary>
    /// Returns the text of this term. In the case of words, this is simply the text of the word. In
    /// the case of dates and other types, this is an encoding of the object as a string.
    /// </summary>
    public string Text()
    {
        return ToString(bytes);
    }

    /// <summary>
    /// Returns human-readable form of the term text. If the term is not unicode, the raw bytes will be
    /// printed instead.
    /// </summary>
    public static string ToString(BytesRef termText)
    {
        // the term might not be text, but usually is. so we make a best effort
        var decoder = Encoding.GetEncoding(Encoding.UTF8.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

        //CharsetDecoder decoder = StandardCharsets.UTF_8.NewDecoder().OnMalformedInput(CodingErrorAction.REPORT).OnUnmappableCharacter(CodingErrorAction.REPORT);
        try
        {
            return decoder.GetString(termText.bytes, termText.offset, termText.length);
            //return decoder.Decode(Special.ByteBuffer.Wrap(termText.bytes, termText.offset, termText.length)).ToString();
        }
        catch (DecoderFallbackException _)
        {
            return termText.ToString();
        }
    }

    /// <summary>
    /// Returns the bytes of this term, these should not be modified.
    /// </summary>
    public BytesRef Bytes()
    {
        return bytes;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null)
            return false;
        if (obj is not Term other)
            return false;
        if (field == null)
        {
            if (other.field != null)
                return false;
        }
        else if (!field.Equals(other.field))
            return false;
        if (bytes == null)
        {
            if (other.bytes != null)
                return false;
        }
        else if (!bytes.Equals(other.bytes))
            return false;
        return true;
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 1;
        result = prime * result + ((field == null) ? 0 : field.GetHashCode());
        result = prime * result + ((bytes == null) ? 0 : bytes.GetHashCode());
        return result;
    }

    /// <summary>
    /// Compares two terms, returning a negative integer if this term belongs before the argument, zero
    /// if this term is equal to the argument, and a positive integer if this term belongs after the
    /// argument.
    /// 
    /// <p>The ordering of terms is first by field, then by text.
    /// </summary>
    public int CompareTo(Term other)
    {
        if (field.Equals(other.field))
        {
            return bytes.CompareTo(other.bytes);
        }
        else
        {
            return string.CompareOrdinal(field, other.field);
        }
    }

    /// <summary>
    /// Resets the field and text of a Term.
    /// 
    /// <p>WARNING: the provided BytesRef is not copied, but used directly. Therefore the bytes should
    /// not be modified after construction, for example, you should clone a copy rather than pass
    /// reused bytes from a TermsEnum.
    /// </summary>
    internal void Set(string fld, BytesRef bytes)
    {
        field = fld;
        this.bytes = bytes;
    }

    public override string ToString()
    {
        return field + ":" + Text();
    }

    public long RamBytesUsed()
    {
        return BASE_RAM_BYTES + RamUsageEstimator.SizeOfObject(field) + (bytes != null ? RamUsageEstimator.AlignObjectSize(bytes.bytes.Length + RamUsageEstimator.NUM_BYTES_ARRAY_HEADER) : 0L);
    }

    public BytesRef this[string fld]
    {
        set { Set(fld, value); }
    }
}