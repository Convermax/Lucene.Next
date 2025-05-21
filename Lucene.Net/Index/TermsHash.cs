using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Index;
internal abstract class TermsHash
{
    internal readonly TermsHash nextTermsHash;
    internal readonly IntBlockPool intPool;
    internal readonly ByteBlockPool bytePool;
    internal ByteBlockPool termBytePool;
    internal readonly Counter bytesUsed;
    internal TermsHash(IntBlockPool.Allocator intBlockAllocator, ByteBlockPool.Allocator byteBlockAllocator, Counter bytesUsed, TermsHash nextTermsHash)
    {
        this.nextTermsHash = nextTermsHash;
        this.bytesUsed = bytesUsed;
        intPool = new IntBlockPool(intBlockAllocator);
        bytePool = new ByteBlockPool(byteBlockAllocator);
        if (nextTermsHash != null)
        {
            // We are primary
            termBytePool = bytePool;
            nextTermsHash.termBytePool = bytePool;
        }
    }

    public virtual void Abort()
    {
        try
        {
            Reset();
        }
        finally
        {
            if (nextTermsHash != null)
            {
                nextTermsHash.Abort();
            }
        }
    }

    // Clear all state
    internal virtual void Reset()
    {
        // we don't reuse so we drop everything and don't fill with 0
        intPool.Reset(false, false);
        bytePool.Reset(false, false);
    }

    internal virtual void Flush(Dictionary<string, TermsHashPerField> fieldsToFlush, SegmentWriteState state, Org.Apache.Lucene.Index.Sorter.DocMap sortMap, NormsProducer norms)
    {
        if (nextTermsHash != null)
        {
            Dictionary<string, TermsHashPerField> nextChildFields = new Dictionary();
            foreach (KeyValuePair<string, TermsHashPerField> entry in fieldsToFlush.EntrySet())
            {
                nextChildFields.Put(entry.GetKey(), entry.GetValue().GetNextPerField());
            }

            nextTermsHash.Flush(nextChildFields, state, sortMap, norms);
        }
    }

    internal abstract TermsHashPerField AddField(FieldInvertState fieldInvertState, FieldInfo fieldInfo);
    internal virtual void FinishDocument(int docID)
    {
        if (nextTermsHash != null)
        {
            nextTermsHash.FinishDocument(docID);
        }
    }

    internal virtual void StartDocument()
    {
        if (nextTermsHash != null)
        {
            nextTermsHash.StartDocument();
        }
    }
}