using Org.Apache.Lucene.Codecs.Lucene90.Tests;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Codecs.Uniformsplit;
public class TestBlockWriter : LuceneTestCase
{
    private BlockWriter blockWriter;
    private ByteBuffersIndexOutput blockOutput;
    public override void SetUp()
    {
        base.SetUp();
        blockOutput = new ByteBuffersIndexOutput(ByteBuffersDataOutput.NewResettableInstance(), "Test", "Test");
        blockWriter = new BlockWriter(blockOutput, 10, 2, null);
    }

    public virtual void TestAddLine()
    {
        BytesRef term = new BytesRef("mike");
        blockWriter.AddLine(term, MockTermStateFactory.Create(), null);
        AssertEquals(1, blockWriter.blockLines.Count);
        AssertEquals(term, blockWriter.lastTerm);
    }

    public virtual void TestAddMultipleLinesSingleBlock()
    {
        string[] terms = new string[]
        {
            "ana",
            "bark",
            "condor",
            "dice",
            "elephant"
        };
        foreach (string t in terms)
        {
            blockWriter.AddLine(new BytesRef(t), MockTermStateFactory.Create(), null);
        }

        AssertEquals(terms.Length, blockWriter.blockLines.Count);
        AssertEquals(new BytesRef(terms[terms.Length - 1]), blockWriter.lastTerm);
    }

    public virtual void TestAddMultipleLinesMultiBlock()
    {
        string[] terms = new string[]
        {
            "ana",
            "bark",
            "condor",
            "dice",
            "elephant",
            "fork",
            "gain",
            "hyper",
            "identifier",
            "judge",
            "ko",
            "large"
        };
        // in order to build a block a FieldMetadata must be set
        blockWriter.SetField(new FieldMetadata(GetMockFieldInfo("content", 0), 0));
        FSTDictionary.Builder dictionaryBuilder = new FSTDictionary.Builder();
        foreach (string t in terms)
        {
            blockWriter.AddLine(new BytesRef(t), MockTermStateFactory.Create(), dictionaryBuilder);
        }

        // at least one block was flushed
        AssertTrue(blockOutput.GetFilePointer() > 0);
        // last term is always the last term to be writen
        AssertEquals(new BytesRef(terms[terms.Length - 1]), blockWriter.lastTerm);
        // remains 'large' to be flushed
        AssertEquals(1, blockWriter.blockLines.Count);
        blockWriter.FinishLastBlock(dictionaryBuilder);
        // we release memory
        AssertTrue(blockWriter.blockLines.IsEmpty());
        AssertNull(blockWriter.lastTerm);
        AssertEquals(0, blockWriter.blockLinesWriteBuffer.Count);
        AssertEquals(0, blockWriter.termStatesWriteBuffer.Count);
    }

    private static FieldInfo GetMockFieldInfo(string fieldName, int number)
    {
        return new FieldInfo(fieldName, number, false, false, true, IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS, DocValuesType.NONE, DocValuesSkipIndexType.NONE, -1, Collections.EmptyMap(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, true, false);
    }
}