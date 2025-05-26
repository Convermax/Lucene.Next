using Org.Apache.Lucene.Codecs;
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
public class TestTermBytesComparator : LuceneTestCase
{
    public virtual void TestComparison()
    {
        TermBytes[] vocab = new TermBytes[]
        {
            TermBytes(1, "abaco"),
            TermBytes(2, "amiga"),
            TermBytes(5, "amigo"),
            TermBytes(2, "arco"),
            TermBytes(1, "bloom"),
            TermBytes(1, "frien"),
            TermBytes(6, "frienchies"),
            TermBytes(6, "friend"),
            TermBytes(7, "friendalan"),
            TermBytes(7, "friende"),
            TermBytes(8, "friendez")
        };
        IList<BlockLine> lines = GenerateBlockLines(vocab);
        Org.Apache.Lucene.Store.Directory directory = new ByteBuffersDirectory();
        using (Org.Apache.Lucene.Store.IndexOutput indexOutput = directory.CreateOutput("temp.bin", IOContext.DEFAULT))
        {
            indexOutput.WriteVInt(5);
        }

        MockBlockReader blockReader = new MockBlockReader(lines, directory);
        AssertAlwaysGreater(blockReader, new BytesRef("z"));
        AssertGreaterUntil(1, blockReader, new BytesRef("abacu"));
        AssertGreaterUntil(4, blockReader, new BytesRef("bar"));
        AssertGreaterUntil(2, blockReader, new BytesRef("amigas"));
        AssertGreaterUntil(10, blockReader, new BytesRef("friendez"));
    }

    private TermsEnum.SeekStatus AssertGreaterUntil(int expectedPosition, MockBlockReader blockReader, BytesRef lookedTerm)
    {
        TermsEnum.SeekStatus seekStatus = blockReader.SeekInBlock(lookedTerm);
        AssertEquals("looked Term: " + lookedTerm.Utf8ToString(), expectedPosition, blockReader.lineIndexInBlock - 1);
        // reset the state
        blockReader.Reset();
        return seekStatus;
    }

    private void AssertAlwaysGreater(MockBlockReader blockReader, BytesRef lookedTerm)
    {
        TermsEnum.SeekStatus seekStatus = AssertGreaterUntil(-1, blockReader, lookedTerm);
        AssertEquals(TermsEnum.SeekStatus.END, seekStatus);
    }

    private IList<BlockLine> GenerateBlockLines(TermBytes[] words)
    {
        IList<BlockLine> lines = new List(words.Length);
        foreach (TermBytes word in words)
        {
            lines.Add(new BlockLine(word, null));
        }

        return lines;
    }

    internal class MockBlockReader : BlockReader
    {
        private IList<BlockLine> lines;
        internal MockBlockReader(IList<BlockLine> lines, Org.Apache.Lucene.Store.Directory directory) : base(null, directory.OpenInput("temp.bin", IOContext.DEFAULT), CreateMockPostingReaderBase(), new FieldMetadata(null, 1), null)
        {
            this.lines = lines;
        }

        protected override int CompareToMiddleAndJump(BytesRef searchedTerm)
        {
            // Do not jump in test.
            return -1;
        }

        protected override BlockLine ReadLineInBlock()
        {
            if (lineIndexInBlock >= lines.Count)
            {
                lineIndexInBlock = 0;
                return blockLine = null;
            }

            return blockLine = lines[lineIndexInBlock++];
        }

        protected override void InitializeHeader(BytesRef searchedTerm, long targetBlockStartFP)
        {
            // Force blockStartFP to an impossible value so we never trigger the optimization
            // that keeps the current block with our mock block reader.
            blockStartFP = long.MinValue;
            base.InitializeHeader(searchedTerm, targetBlockStartFP);
        }

        protected override BlockHeader ReadHeader()
        {
            return blockHeader = lineIndexInBlock >= lines.Count ? null : new BlockHeader(lines.Count, 0, 0, 0, 0, 0);
        }

        internal virtual void Reset()
        {
            lineIndexInBlock = 0;
            blockHeader = null;
            blockLine = null;
        }
    }

    private static TermBytes TermBytes(int mdpLength, string term)
    {
        return new TermBytes(mdpLength, new BytesRef(term));
    }

    private static PostingsReaderBase CreateMockPostingReaderBase()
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
}