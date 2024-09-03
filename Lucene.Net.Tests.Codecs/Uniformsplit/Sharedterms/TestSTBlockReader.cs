using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene90.Tests;
using Org.Apache.Lucene.Codecs.Uniformsplit;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Uniformsplit.Sharedterms;
public class TestSTBlockReader : LuceneTestCase
{
    private static readonly string MOCK_BLOCK_OUTPUT_NAME = "TestSTBlockReader.tmp";
    private FieldInfos fieldInfos;
    private IList<MockSTBlockLine> blockLines;
    private IndexDictionary.BrowserSupplier supplier;
    private ByteBuffersDirectory directory;
    public override void SetUp()
    {
        base.SetUp();
        fieldInfos = MockFieldInfos();
        IList<BlockLineDefinition> vocab = new List();
        vocab.Add(BlockLineDef(1, "abaco", "f1", "f3"));
        vocab.Add(BlockLineDef(2, "amiga", "f1", "f2", "f4"));
        vocab.Add(BlockLineDef(5, "amigo", "f1", "f2", "f3", "f4"));
        vocab.Add(BlockLineDef(2, "arco", "f1"));
        vocab.Add(BlockLineDef(1, "bloom", "f2"));
        vocab.Add(BlockLineDef(1, "frien", "f2"));
        vocab.Add(BlockLineDef(6, "frienchies", "f3"));
        blockLines = GenerateBlockLines(vocab);
        directory = new ByteBuffersDirectory();
        using (Org.Apache.Lucene.Store.IndexOutput blockOutput = directory.CreateOutput(MOCK_BLOCK_OUTPUT_NAME, IOContext.DEFAULT))
        {
            blockOutput.WriteVInt(5);
        }

        IndexDictionary.Builder builder = new FSTDictionary.Builder();
        builder.Add(new BytesRef("a"), 0);
        IndexDictionary indexDictionary = builder.Build();
        supplier = new AnonymousBrowserSupplier(indexDictionary);
    }

    private sealed class AnonymousBrowserSupplier : IndexDictionary.BrowserSupplier
    {
        public IndexDictionary.Browser Get()
        {
            return indexDictionary.Browser();
        }

        private readonly IndexDictionary indexDictionary;
        public AnonymousBrowserSupplier(IndexDictionary indexDictionary)
        {
            this.indexDictionary = indexDictionary;
        }
    }

    public override void TearDown()
    {
        try
        {
            blockLines.Clear();
            directory.Dispose();
        }
        finally
        {
            base.TearDown();
        }
    }

    public virtual void TestSeekExactIgnoreFieldF1()
    {
        // when block reader for field 1 -> f1
        MockSTBlockReader blockReader = new MockSTBlockReader(supplier, blockLines, directory, fieldInfos.FieldInfo("f1"), fieldInfos);
        // when seekCeil
        blockReader.SeekCeil(new BytesRef("arco2"));
        // then
        AssertNull(blockReader.Term());
        // when seekCeilIgnoreField
        blockReader.SeekCeilIgnoreField(new BytesRef("arco2"));
        // then
        AssertEquals("bloom", blockReader.Term().Utf8ToString());
    }

    public virtual void TestSeekExactIgnoreFieldF2()
    {
        MockSTBlockReader blockReader = new MockSTBlockReader(supplier, blockLines, directory, fieldInfos.FieldInfo("f2"), fieldInfos);
        // when seekCeil
        blockReader.SeekCeilIgnoreField(new BytesRef("arco2"));
        // then
        AssertEquals("bloom", blockReader.Term().Utf8ToString());
    }

    public virtual void TestSeekExactIgnoreFieldF3()
    {
        MockSTBlockReader blockReader = new MockSTBlockReader(supplier, blockLines, directory, fieldInfos.FieldInfo("f3"), fieldInfos);
        // when seekCeilIgnoreField
        blockReader.SeekCeilIgnoreField(new BytesRef("arco2"));
        // then
        AssertEquals("bloom", blockReader.Term().Utf8ToString());
        // when seekCeil
        blockReader.SeekCeil(new BytesRef("arco2"));
        // then
        AssertEquals("frienchies", blockReader.Term().Utf8ToString());
    }

    public virtual void TestSeekExactIgnoreFieldF4()
    {
        MockSTBlockReader blockReader = new MockSTBlockReader(supplier, blockLines, directory, fieldInfos.FieldInfo("f4"), fieldInfos);
        // when seekCeilIgnoreField
        blockReader.SeekCeilIgnoreField(new BytesRef("abaco"));
        // then
        AssertEquals("abaco", blockReader.Term().Utf8ToString());
        // when seekCeil
        blockReader.SeekCeil(new BytesRef("abaco"));
        // then
        AssertEquals("amiga", blockReader.Term().Utf8ToString());
    }

    private static FieldInfos MockFieldInfos()
    {
        return new FieldInfos(new FieldInfo[] { MockFieldInfo("f1", 0), MockFieldInfo("f2", 1), MockFieldInfo("f3", 2), MockFieldInfo("f4", 3) });
    }

    private static FieldInfo MockFieldInfo(string fieldName, int number)
    {
        return new FieldInfo(fieldName, number, false, false, true, IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS, DocValuesType.NONE, false, -1, Collections.EmptyMap(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, false, false);
    }

    private BlockLineDefinition BlockLineDef(int mdpLength, string term, params string[] fields)
    {
        return new BlockLineDefinition(new TermBytes(mdpLength, new BytesRef(term)), Arrays.AsList(fields));
    }

    private static IList<MockSTBlockLine> GenerateBlockLines(IEnumerable<BlockLineDefinition> blockLineDefinitions)
    {
        IList<MockSTBlockLine> lines = new List();
        foreach (BlockLineDefinition blockLineDefinition in blockLineDefinitions)
        {
            lines.Add(new MockSTBlockLine(blockLineDefinition.termBytes, blockLineDefinition.fields));
        }

        return lines;
    }

    private class BlockLineDefinition
    {
        internal readonly TermBytes termBytes;
        internal readonly IList<string> fields;
        internal BlockLineDefinition(TermBytes termBytes, IList<string> fields)
        {
            this.termBytes = termBytes;
            this.fields = fields;
        }
    }

    private class MockSTBlockLine : STBlockLine
    {
        internal readonly Dictionary<string, BlockTermState> termStates;
        internal MockSTBlockLine(TermBytes termBytes, IList<string> fields) : base(termBytes, Collections.SingletonList(new FieldMetadataTermState(null, null)))
        {
            this.termStates = new Dictionary();
            foreach (string field in fields)
            {
                termStates.Put(field, MockTermStateFactory.Create());
            }
        }

        internal virtual HashSet<string> GetFields()
        {
            return termStates.KeySet();
        }
    }

    private class MockSTBlockReader : STBlockReader
    {
        internal IList<MockSTBlockLine> lines;
        internal MockSTBlockReader(IndexDictionary.BrowserSupplier supplier, IList<MockSTBlockLine> lines, Org.Apache.Lucene.Store.Directory directory, FieldInfo fieldInfo, FieldInfos fieldInfos) : base(supplier, directory.OpenInput(MOCK_BLOCK_OUTPUT_NAME, IOContext.DEFAULT), GetMockPostingReaderBase(), MockFieldMetadata(fieldInfo, GetLastTermForField(lines, fieldInfo.name)), null, fieldInfos)
        {
            this.lines = lines;
        }

        internal static PostingsReaderBase GetMockPostingReaderBase()
        {
            return new AnonymousPostingsReaderBase();
        }

        private sealed class AnonymousPostingsReaderBase : PostingsReaderBase
        {
            public override void Init(IndexInput termsIn, SegmentReadState state)
            {
            }

            public override BlockTermState NewTermState()
            {
                return null;
            }

            public override void DecodeTerm(Org.Apache.Lucene.Store.DataInput @in, FieldInfo fieldInfo, BlockTermState state, bool absolute)
            {
            }

            public override PostingsEnum Postings(FieldInfo fieldInfo, BlockTermState state, PostingsEnum reuse, int flags)
            {
                return null;
            }

            public override ImpactsEnum Impacts(FieldInfo fieldInfo, BlockTermState state, int flags)
            {
                return null;
            }

            public override void CheckIntegrity()
            {
            }

            public override void Dispose()
            {
            }
        }

        internal static FieldMetadata MockFieldMetadata(FieldInfo fieldInfo, BytesRef lastTerm)
        {
            FieldMetadata fieldMetadata = new FieldMetadata(fieldInfo, 1);
            fieldMetadata.SetLastTerm(lastTerm);
            fieldMetadata.SetLastBlockStartFP(1);
            return fieldMetadata;
        }

        internal static BytesRef GetLastTermForField(IList<MockSTBlockLine> lines, string fieldName)
        {
            BytesRef lastTerm = null;
            foreach (MockSTBlockLine line in lines)
            {
                if (line.GetFields().Contains(fieldName))
                {
                    lastTerm = line.GetTermBytes().GetTerm();
                }
            }

            return lastTerm;
        }

        protected override BlockTermState ReadTermState()
        {
            return termState = lines[lineIndexInBlock - 1].termStates[fieldMetadata.GetFieldInfo().name];
        }

        protected override int CompareToMiddleAndJump(BytesRef searchedTerm)
        {
            blockLine = lines[lines.Count >> 1];
            lineIndexInBlock = blockHeader.GetMiddleLineIndex();
            int compare = searchedTerm.CompareTo(Term());
            if (compare < 0)
            {
                lineIndexInBlock = 0;
            }

            return compare;
        }

        protected override BlockLine ReadLineInBlock()
        {
            if (lineIndexInBlock >= lines.Count)
            {
                return blockLine = null;
            }

            return blockLine = lines[lineIndexInBlock++];
        }

        protected override void InitializeHeader(BytesRef searchedTerm, long startBlockLinePos)
        {
            // that keeps the current block with our mock block reader.
            blockStartFP = -1;
            base.InitializeHeader(searchedTerm, startBlockLinePos);
        }

        protected override BlockHeader ReadHeader()
        {
            return blockHeader = lineIndexInBlock >= lines.Count ? null : new MockBlockHeader(lines.Count);
        }
    }

    private class MockBlockHeader : BlockHeader
    {
        internal MockBlockHeader(int linesCount) : base(linesCount, 0, 0, 0, 1, 0)
        {
        }
    }
}