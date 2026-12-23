using Lucene.Codecs.Uniformsplit;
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

namespace Lucene.Codecs.Uniformsplit.Sharedterms;
public class UnionFieldMetadataBuilder
{
    private long dictionaryStartFP;
    private long minStartBlockFP;
    private long maxEndBlockFP;
    private BytesRef maxLastTerm;
    public UnionFieldMetadataBuilder()
    {
        dictionaryStartFP = -1;
        minStartBlockFP = long.MaxValue;
        maxEndBlockFP = long.MinValue;
    }

    public virtual UnionFieldMetadataBuilder AddFieldMetadata(FieldMetadata fieldMetadata)
    {
        if (Asserts.Enabled && !(dictionaryStartFP == -1 || dictionaryStartFP == fieldMetadata.GetDictionaryStartFP()))
            throw new InvalidOperationException("dictionaryStartFP==-1||dictionaryStartFP==fieldMetadata.GetDictionaryStartFP()");
        dictionaryStartFP = fieldMetadata.GetDictionaryStartFP();
        minStartBlockFP = Math.Min(minStartBlockFP, fieldMetadata.GetFirstBlockStartFP());
        maxEndBlockFP = Math.Max(maxEndBlockFP, fieldMetadata.GetLastBlockStartFP());
        if (maxLastTerm == null || maxLastTerm.CompareTo(fieldMetadata.GetLastTerm()) < 0)
        {
            maxLastTerm = fieldMetadata.GetLastTerm();
        }

        return this;
    }

    public virtual FieldMetadata Build()
    {
        if (maxLastTerm == null)
        {
            throw new InvalidOperationException("no field metadata was provided");
        }

        return new FieldMetadata(dictionaryStartFP, minStartBlockFP, maxEndBlockFP, maxLastTerm);
    }
}