using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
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
using Int64 = J2N.Numerics.Int64;

namespace Lucene.Codecs.Blockterms;
public class VariableGapTermsIndexWriter : TermsIndexWriterBase
{
    protected Lucene.Store.IndexOutput metaOut;
    protected Lucene.Store.IndexOutput @out;
    /// <summary>
    /// Extension of terms index file
    /// </summary>
    internal static readonly string TERMS_INDEX_EXTENSION = "tiv";
    /// <summary>
    /// Extension of terms meta file
    /// </summary>
    internal static readonly string TERMS_META_EXTENSION = "tmv";
    internal static readonly string META_CODEC_NAME = "VariableGapTermsMeta";
    internal static readonly string CODEC_NAME = "VariableGapTermsIndex";
    internal static readonly int VERSION_START = 4;
    internal static readonly int VERSION_CURRENT = VERSION_START;
    private readonly FieldInfos fieldInfos; // unread
    private readonly IndexTermSelector policy;
    /// <summary>
    /// Hook for selecting which terms should be placed in the terms index.
    /// 
    /// <p>{@link #newField} is called at the start of each new field, and {@link #isIndexTerm} for
    /// each term in that field.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public abstract class IndexTermSelector
    {
        /// <summary>
        /// Called sequentially on every term being written, returning true if this term should be
        /// indexed
        /// </summary>
        public abstract bool IsIndexTerm(BytesRef term, TermStats stats);
        /// <summary>
        /// Called when a new field is started.
        /// </summary>
        public abstract void NewField(FieldInfo fieldInfo);
    }

    /// <summary>
    /// Same policy as {@link FixedGapTermsIndexWriter}
    /// </summary>
    public sealed class EveryNTermSelector : IndexTermSelector
    {
        private int count;
        private readonly int interval;
        public EveryNTermSelector(int interval)
        {
            this.interval = interval;
            // First term is first indexed term:
            count = interval;
        }

        public override bool IsIndexTerm(BytesRef term, TermStats stats)
        {
            if (count >= interval)
            {
                count = 1;
                return true;
            }
            else
            {
                count++;
                return false;
            }
        }

        public override void NewField(FieldInfo fieldInfo)
        {
            count = interval;
        }
    }

    /// <summary>
    /// Sets an index term when docFreq &gt;= docFreqThresh, or every interval terms. This should
    /// reduce seek time to high docFreq terms.
    /// </summary>
    public sealed class EveryNOrDocFreqTermSelector : IndexTermSelector
    {
        private int count;
        private readonly int docFreqThresh;
        private readonly int interval;
        public EveryNOrDocFreqTermSelector(int docFreqThresh, int interval)
        {
            this.interval = interval;
            this.docFreqThresh = docFreqThresh;
            // First term is first indexed term:
            count = interval;
        }

        public override bool IsIndexTerm(BytesRef term, TermStats stats)
        {
            if (stats.docFreq >= docFreqThresh || count >= interval)
            {
                count = 1;
                return true;
            }
            else
            {
                count++;
                return false;
            }
        }

        public override void NewField(FieldInfo fieldInfo)
        {
            count = interval;
        }
    }

    public VariableGapTermsIndexWriter(SegmentWriteState state, IndexTermSelector policy)
    {
        fieldInfos = state.fieldInfos;
        this.policy = policy;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, TERMS_META_EXTENSION);
        string indexFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, TERMS_INDEX_EXTENSION);
        try
        {
            metaOut = state.directory.CreateOutput(metaFileName, state.context);
            @out = state.directory.CreateOutput(indexFileName, state.context);
            CodecUtil.WriteIndexHeader(metaOut, META_CODEC_NAME, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.WriteIndexHeader(@out, CODEC_NAME, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    public override FieldWriter AddField(FieldInfo field, long termsFilePointer)
    {
        /// <summary>
        /// //// System.out.println("VGW: field=" + field.name);
        /// </summary>
        policy.NewField(field);
        return new FSTFieldWriter(field, termsFilePointer, this);
    }

    /// <summary>
    /// NOTE: if your codec does not sort in unicode code point order, you must override this method,
    /// to simply return indexedTerm.length.
    /// </summary>
    protected virtual int IndexedTermPrefixLength(BytesRef priorTerm, BytesRef indexedTerm)
    {
        // As long as codec sorts terms in unicode codepoint
        // order, we can safely strip off the non-distinguishing
        // suffix to save RAM in the loaded terms index.
        int idxTermOffset = indexedTerm.offset;
        int priorTermOffset = priorTerm.offset;
        int limit = Math.Min(priorTerm.length, indexedTerm.length);
        for (int byteIdx = 0; byteIdx < limit; byteIdx++)
        {
            if (priorTerm.bytes[priorTermOffset + byteIdx] != indexedTerm.bytes[idxTermOffset + byteIdx])
            {
                return byteIdx + 1;
            }
        }

        return Math.Min(1 + priorTerm.length, indexedTerm.length);
    }

    private class FSTFieldWriter : FieldWriter
    {
        private readonly FSTCompiler<Int64> fstCompiler;
        private readonly PositiveIntOutputs fstOutputs;
        private readonly long startTermsFilePointer;
        internal readonly FieldInfo fieldInfo;
        internal FST<Int64> fst;
        private readonly BytesRefBuilder lastTerm = new BytesRefBuilder();
        private bool first = true;
        public FSTFieldWriter(FieldInfo fieldInfo, long termsFilePointer, VariableGapTermsIndexWriter pclass)
        {
            this.pclass = pclass;
            this.fieldInfo = fieldInfo;
            fstOutputs = PositiveIntOutputs.GetSingleton();
            fstCompiler = new FSTCompiler.Builder<Int64>(FST.INPUT_TYPE.BYTE1, fstOutputs).Build();
            /// <summary>
            /// //// System.out.println("VGW: field=" + fieldInfo.name);
            /// </summary>
             // Always put empty string in
            fstCompiler.Add(new IntsRef(), termsFilePointer);
            startTermsFilePointer = termsFilePointer;
        }

        public override bool CheckIndexTerm(BytesRef text, TermStats stats)
        {
            // System.out.println("VGW: index term=" + text.utf8ToString());
            // NOTE: we must force the first term per field to be
            // indexed, in case policy doesn't:
            if (this.pclass.policy.IsIndexTerm(text, stats) || first)
            {
                first = false;
                // System.out.println("  YES");
                return true;
            }
            else
            {
                lastTerm.CopyBytes(text);
                return false;
            }
        }

        private readonly IntsRefBuilder scratchIntsRef = new IntsRefBuilder();
        public override void Add(BytesRef text, TermStats stats, long termsFilePointer)
        {
            if (text.length == 0)
            {
                // We already added empty string in ctor
                if (Asserts.Enabled && !(termsFilePointer == startTermsFilePointer))
                    throw new InvalidOperationException("termsFilePointer==startTermsFilePointer");
                return;
            }

            int lengthSave = text.length;
            text.length = this.pclass.IndexedTermPrefixLength(lastTerm.Get(), text);
            try
            {
                fstCompiler.Add(Util.Fst.Util.ToIntsRef(text, scratchIntsRef), termsFilePointer);
            }
            finally
            {
                text.length = lengthSave;
            }

            lastTerm.CopyBytes(text);
        }

        public override void Finish(long termsFilePointer)
        {
            fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
            if (fst != null)
            {
                this.pclass.metaOut.WriteInt(fieldInfo.number);
                this.pclass.metaOut.WriteVLong(this.pclass.@out.GetFilePointer());
                fst.Save(this.pclass.metaOut, this.pclass.@out);
            }
        }

        private readonly VariableGapTermsIndexWriter pclass;
    }

    public override void Dispose()
    {
        try
        {
            if (metaOut != null)
            {
                metaOut.WriteInt(-1);
                CodecUtil.WriteFooter(metaOut);
            }

            if (@out != null)
            {
                CodecUtil.WriteFooter(@out);
            }
        }
        finally
        {
            try
            {
                IOUtils.Dispose(@out, metaOut);
            }
            finally
            {
                @out = null;
                metaOut = null;
            }
        }
    }
}