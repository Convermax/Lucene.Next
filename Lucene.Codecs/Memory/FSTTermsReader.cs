using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;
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

namespace Lucene.Codecs.Memory;
public class FSTTermsReader : FieldsProducer
{
    private readonly TreeMap<string, TermsReader> fields = new TreeMap<string, TermsReader>();
    private readonly PostingsReaderBase postingsReader;
    private readonly IndexInput fstTermsInput;
    public FSTTermsReader(SegmentReadState state, PostingsReaderBase postingsReader)
    {
        string termsFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, FSTTermsWriter.TERMS_EXTENSION);
        this.postingsReader = postingsReader;
        this.fstTermsInput = state.directory.OpenInput(termsFileName, state.context.WithHints(FileTypeHint.DATA, PreloadHint.INSTANCE));
        IndexInput @in = this.fstTermsInput;
        try
        {
            CodecUtil.CheckIndexHeader(@in, FSTTermsWriter.TERMS_CODEC_NAME, FSTTermsWriter.TERMS_VERSION_START, FSTTermsWriter.TERMS_VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            CodecUtil.ChecksumEntireFile(@in);
            this.postingsReader.Init(@in, state);
            SeekDir(@in);
            FieldInfos fieldInfos = state.fieldInfos;
            int numFields = @in.ReadVInt();
            for (int i = 0; i < numFields; i++)
            {
                int fieldNumber = @in.ReadVInt();
                FieldInfo fieldInfo = fieldInfos.FieldInfo(fieldNumber);
                long numTerms = @in.ReadVLong();
                long sumTotalTermFreq = @in.ReadVLong();
                // if frequencies are omitted, sumTotalTermFreq=sumDocFreq and we only write one value
                long sumDocFreq = fieldInfo.GetIndexOptions() == IndexOptions.DOCS ? sumTotalTermFreq : @in.ReadVLong();
                int docCount = @in.ReadVInt();
                TermsReader current = new TermsReader(fieldInfo, @in, numTerms, sumTotalTermFreq, sumDocFreq, docCount, this);
                TermsReader previous = fields.Put(fieldInfo.name, current);
                CheckFieldSummary(state.segmentInfo, @in, current, previous);
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, @in);
            throw;
        }
    }

    private void SeekDir(IndexInput @in)
    {
        @in.Seek(@in.Length() - CodecUtil.FooterLength() - 8);
        @in.Seek(@in.ReadLong());
    }

    private void CheckFieldSummary(Lucene.Index.SegmentInfo info, IndexInput @in, TermsReader field, TermsReader previous)
    {
        // #docs with field must be <= #docs
        if (field.docCount < 0 || field.docCount > info.MaxDoc())
        {
            throw new Lucene.Index.CorruptIndexException("invalid docCount: " + field.docCount + " maxDoc: " + info.MaxDoc(), @in);
        }

        // #postings must be >= #docs with field
        if (field.sumDocFreq < field.docCount)
        {
            throw new Lucene.Index.CorruptIndexException("invalid sumDocFreq: " + field.sumDocFreq + " docCount: " + field.docCount, @in);
        }

        // #positions must be >= #postings
        if (field.sumTotalTermFreq < field.sumDocFreq)
        {
            throw new Lucene.Index.CorruptIndexException("invalid sumTotalTermFreq: " + field.sumTotalTermFreq + " sumDocFreq: " + field.sumDocFreq, @in);
        }

        if (previous != null)
        {
            throw new Lucene.Index.CorruptIndexException("duplicate fields: " + field.fieldInfo.name, @in);
        }
    }

    public override IEnumerator<string> GetEnumerator()
    {
        return Collections.UnmodifiableSet(fields.KeySet()).GetEnumerator();
    }

    public override Terms Terms(string field)
    {
        if (Asserts.Enabled && !(field != null))
            throw new InvalidOperationException("field!=null");
        return fields.GetValueOrDefault(field);
    }

    public override int Size()
    {
        return fields.Count();
    }

    public override void Dispose()
    {
        try
        {
            IOUtils.Dispose(postingsReader, fstTermsInput);
        }
        finally
        {
            fields.Clear();
        }
    }

    internal sealed class TermsReader : Terms
    {
        internal readonly FieldInfo fieldInfo;
        internal readonly long numTerms;
        internal readonly long sumTotalTermFreq;
        internal readonly long sumDocFreq;
        internal readonly int docCount;
        internal readonly FST<FSTTermOutputs.TermData> dict;
        internal TermsReader(FieldInfo fieldInfo, IndexInput @in, long numTerms, long sumTotalTermFreq, long sumDocFreq, int docCount, FSTTermsReader pclass)
        {
            this.pclass = pclass;
            this.fieldInfo = fieldInfo;
            this.numTerms = numTerms;
            this.sumTotalTermFreq = sumTotalTermFreq;
            this.sumDocFreq = sumDocFreq;
            this.docCount = docCount;
            FSTTermOutputs outputs = new FSTTermOutputs(fieldInfo);
            var fstMetadata = FST<FSTTermOutputs.TermData>.ReadMetadata(@in, outputs);
            OffHeapFSTStore<FSTTermOutputs.TermData> offHeapFSTStore = new OffHeapFSTStore<FSTTermOutputs.TermData>(@in, @in.GetFilePointer(), fstMetadata);
            this.dict = FST.FromFSTReader(fstMetadata, offHeapFSTStore);
            @in.SkipBytes(offHeapFSTStore.Size());
        }

        public override string ToString()
        {
            return "FSTTerms(terms=" + numTerms + ",postings=" + sumDocFreq + ",positions=" + sumTotalTermFreq + ",docs=" + docCount + ")";
        }

        public override bool HasFreqs()
        {
            return fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS);
        }

        public override bool HasOffsets()
        {
            return fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        }

        public override bool HasPositions()
        {
            return fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        }

        public override bool HasPayloads()
        {
            return fieldInfo.HasPayloads();
        }

        public override long Size()
        {
            return numTerms;
        }

        public override long GetSumTotalTermFreq()
        {
            return sumTotalTermFreq;
        }

        public override long GetSumDocFreq()
        {
            return sumDocFreq;
        }

        public override int GetDocCount()
        {
            return docCount;
        }

        public override Lucene.Index.TermsEnum GetEnumerator()
        {
            return new SegmentTermsEnum(this);
        }

        public override Lucene.Index.TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
        {
            if (compiled.type != CompiledAutomaton.AUTOMATON_TYPE.NORMAL)
            {
                throw new ArgumentException("please use CompiledAutomaton.getTermsEnum instead");
            }

            return new IntersectTermsEnum(compiled, startTerm, this);
        }

        // Only wraps common operations for PBF interact
        internal abstract class BaseTermsEnum : Index.BaseTermsEnum
        {
            /* Current term stats + decoded metadata (customized by PBF) */
            internal readonly BlockTermState state;
            /* Current term stats + undecoded metadata (long[] & byte[]) */
            internal FSTTermOutputs.TermData meta;
            internal ByteArrayDataInput bytesReader;
            /// <summary>
            /// Decodes metadata into customized term state
            /// </summary>
            internal abstract void DecodeMetaData();
            internal BaseTermsEnum(TermsReader pclass)
            {
                this.pclass = pclass;
                this.state = this.pclass.pclass.postingsReader.NewTermState();
                this.bytesReader = new ByteArrayDataInput(); // NOTE: metadata will only be initialized in child class
            }

            public override TermState TermState()
            {
                DecodeMetaData();
                return state.Clone();
            }

            public override int DocFreq()
            {
                return state.docFreq;
            }

            public override long TotalTermFreq()
            {
                return state.totalTermFreq == -1 ? state.docFreq : state.totalTermFreq;
            }

            public override PostingsEnum Postings(PostingsEnum reuse, int flags)
            {
                DecodeMetaData();
                return this.pclass.pclass.postingsReader.Postings(this.pclass.fieldInfo, state, reuse, flags);
            }

            public override ImpactsEnum Impacts(int flags)
            {
                DecodeMetaData();
                return this.pclass.pclass.postingsReader.Impacts(this.pclass.fieldInfo, state, flags);
            }

            public override void SeekExact(long ord)
            {
                throw new NotSupportedException();
            }

            public override long Ord()
            {
                throw new NotSupportedException();
            }

            private readonly TermsReader pclass;
        }

        // Iterates through all terms in this field
        private sealed class SegmentTermsEnum : BaseTermsEnum
        {
            /* Current term, null when enum ends or unpositioned */
            internal BytesRef term;
            internal readonly BytesRefFSTEnum<FSTTermOutputs.TermData> fstEnum;
            /* True when current term's metadata is decoded */
            internal bool decoded;
            /* True when current enum is 'positioned' by seekExact(TermState) */
            internal bool seekPending;
            internal SegmentTermsEnum(TermsReader pclass) : base(pclass)
            {
                this.pclass = pclass;
                this.fstEnum = new BytesRefFSTEnum<FSTTermOutputs.TermData>(this.pclass.dict);
                this.decoded = false;
                this.seekPending = false;
                this.meta = null;
            }

            public override BytesRef Term()
            {
                return term;
            }

            // Let PBF decode metadata from long[] and byte[]
            internal override void DecodeMetaData()
            {
                if (!decoded && !seekPending)
                {
                    if (meta.bytes != null)
                    {
                        bytesReader.Reset(meta.bytes, 0, meta.bytes.Length);
                    }

                    this.pclass.pclass.postingsReader.DecodeTerm(bytesReader, this.pclass.fieldInfo, state, true);
                    decoded = true;
                }
            }

            // Update current enum according to FSTEnum
            internal void UpdateEnum(Util.Fst.BytesRefFSTEnum<FSTTermOutputs.TermData>.InputOutput<FSTTermOutputs.TermData> pair)
            {
                if (pair == null)
                {
                    term = null;
                }
                else
                {
                    term = pair.input;
                    meta = pair.output;
                    state.docFreq = meta.docFreq;
                    state.totalTermFreq = meta.totalTermFreq;
                }

                decoded = false;
                seekPending = false;
            }

            public override BytesRef Next()
            {
                if (seekPending)
                {
                    // previously positioned, but termOutputs not fetched
                    seekPending = false;
                    Lucene.Index.TermsEnum.SeekStatus status = SeekCeil(term);
                    // must positioned on valid term
                    if (Asserts.Enabled && !(status == SeekStatus.FOUND))
                        throw new InvalidOperationException("status==SeekStatus.FOUND");
                }

                UpdateEnum(fstEnum.Next());
                return term;
            }

            public override bool SeekExact(BytesRef target)
            {
                UpdateEnum(fstEnum.SeekExact(target));
                return term != null;
            }

            public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef target)
            {
                UpdateEnum(fstEnum.SeekCeil(target));
                if (term == null)
                {
                    return SeekStatus.END;
                }
                else
                {
                    return term.Equals(target) ? SeekStatus.FOUND : SeekStatus.NOT_FOUND;
                }
            }

            public override void SeekExact(BytesRef target, TermState otherState)
            {
                if (!target.Equals(term))
                {
                    state.CopyFrom(otherState);
                    term = BytesRef.DeepCopyOf(target);
                    seekPending = true;
                }
            }
            private readonly TermsReader pclass;
        }

        // Iterates intersect result with automaton (cannot seek!)
        private sealed class IntersectTermsEnum : BaseTermsEnum
        {
            /* Current term, null when enum ends or unpositioned */
            internal BytesRefBuilder term;
            /* True when current term's metadata is decoded */
            internal bool decoded;
            /* True when there is pending term when calling next() */
            internal bool pending;
            /* stack to record how current term is constructed,
             * used to accumulate metadata or rewind term:
             *   level == term.length + 1,
             *         == 0 when term is null */
            internal Frame[] stack;
            internal int level;
            /* to which level the metadata is accumulated
             * so that we can accumulate metadata lazily */
            internal int metaUpto;
            /* term dict fst */
            internal readonly FST<FSTTermOutputs.TermData> fst;
            internal readonly FST.BytesReader fstReader;
            internal readonly Outputs<FSTTermOutputs.TermData> fstOutputs;
            /* query automaton to intersect with */
            internal readonly ByteRunnable fsa;
            internal sealed class Frame
            {
                /* fst stats */
                internal FST<FSTTermOutputs.TermData>.Arc<FSTTermOutputs.TermData> fstArc;
                internal FSTTermOutputs.TermData output;
                /* automaton stats */
                internal int fsaState;
                internal Frame()
                {
                    this.fstArc = new FST<FSTTermOutputs.TermData>.Arc<FSTTermOutputs.TermData>();
                    this.fsaState = -1;
                }

                public override string ToString()
                {
                    return "arc=" + fstArc + " state=" + fsaState;
                }
            }

            internal IntersectTermsEnum(CompiledAutomaton compiled, BytesRef startTerm, TermsReader pclass) : base(pclass)
            {
                this.pclass = pclass;
                // if (TEST) System.out.println("Enum init, startTerm=" + startTerm);
                this.fst = this.pclass.dict;
                this.fstReader = fst.GetBytesReader();
                this.fstOutputs = this.pclass.dict.outputs;
                this.fsa = compiled.GetByteRunnable();
                this.level = -1;
                this.stack = new Frame[16];
                for (int i = 0; i < stack.Length; i++)
                {
                    this.stack[i] = new Frame();
                }

                LoadVirtualFrame(NewFrame());
                this.level++;
                PushFrame(LoadFirstFrame(NewFrame()));
                this.meta = null;
                this.metaUpto = 1;
                this.decoded = false;
                this.pending = false;
                if (startTerm == null)
                {
                    pending = IsAccept(TopFrame());
                }
                else
                {
                    DoSeekCeil(startTerm);
                    pending = (term == null || !startTerm.Equals(term.Get())) && IsValid(TopFrame()) && IsAccept(TopFrame());
                }
            }

            public override BytesRef Term()
            {
                return term == null ? null : term.Get();
            }

            internal override void DecodeMetaData()
            {
                if (Asserts.Enabled && !(term != null))
                    throw new InvalidOperationException("term!=null");
                if (!decoded)
                {
                    if (meta.bytes != null)
                    {
                        bytesReader.Reset(meta.bytes, 0, meta.bytes.Length);
                    }

                    this.pclass.pclass.postingsReader.DecodeTerm(bytesReader, this.pclass.fieldInfo, state, true);
                    decoded = true;
                }
            }

            /// <summary>
            /// Lazily accumulate meta data, when we got a accepted term
            /// </summary>
            internal void LoadMetaData()
            {
                Frame last, next;
                last = stack[metaUpto];
                while (metaUpto != level)
                {
                    metaUpto++;
                    next = stack[metaUpto];
                    next.output = fstOutputs.Add(next.output, last.output);
                    last = next;
                }

                if (last.fstArc.IsFinal())
                {
                    meta = fstOutputs.Add(last.output, last.fstArc.NextFinalOutput());
                }
                else
                {
                    meta = last.output;
                }

                state.docFreq = meta.docFreq;
                state.totalTermFreq = meta.totalTermFreq;
            }

            public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef target)
            {
                decoded = false;
                DoSeekCeil(target);
                LoadMetaData();
                if (term == null)
                {
                    return SeekStatus.END;
                }
                else
                {
                    return term.Get().Equals(target) ? SeekStatus.FOUND : SeekStatus.NOT_FOUND;
                }
            }

            public override BytesRef Next()
            {
                // if (TEST) System.out.println("Enum next()");
                if (pending)
                {
                    pending = false;
                    LoadMetaData();
                    return Term();
                }

                decoded = false;
                    while (level > 0)
                    {
                        Frame frame = NewFrame();
                        if (LoadExpandFrame(TopFrame(), frame) != null)
                        {
                            // has valid target
                            PushFrame(frame);
                            if (IsAccept(frame))
                            {
                                // gotcha
                                break;
                            }

                            // check next target
                            continue;
                        }

                        frame = PopFrame();
                        while (level > 0)
                        {
                            if (LoadNextFrame(TopFrame(), frame) != null)
                            {
                                // has valid sibling
                                PushFrame(frame);
                                if (IsAccept(frame))
                                {
                                    // gotcha
                                    goto breakDFS;
                                }

                                // check next target
                                goto continueDFS;
                            }

                            frame = PopFrame();
                        }

                        return null;
                    continueDFS:;
                    }
                breakDFS:

                LoadMetaData();
                return Term();
            }

            private BytesRef DoSeekCeil(BytesRef target)
            {
                // if (TEST) System.out.println("Enum doSeekCeil()");
                Frame frame = null;
                int label, upto = 0, limit = target.length;
                while (upto < limit)
                {
                    // to target prefix, or ceil label (rewind prefix)
                    frame = NewFrame();
                    label = target.bytes[target.offset + upto] & 0xff;
                    frame = LoadCeilFrame(label, TopFrame(), frame);
                    if (frame == null || frame.fstArc.Label() != label)
                    {
                        break;
                    }

                    // target must be fetched from automaton
                    if (Asserts.Enabled && !(IsValid(frame)))
                        throw new InvalidOperationException("IsValid(frame)");
                    PushFrame(frame);
                    upto++;
                }

                if (upto == limit)
                {
                    // got target
                    return Term();
                }

                if (frame != null)
                {
                    // got larger term('s prefix)
                    PushFrame(frame);
                    return IsAccept(frame) ? Term() : Next();
                }

                while (level > 0)
                {
                    // got target's prefix, advance to larger term
                    frame = PopFrame();
                    while (level > 0 && !CanRewind(frame))
                    {
                        frame = PopFrame();
                    }

                    if (LoadNextFrame(TopFrame(), frame) != null)
                    {
                        PushFrame(frame);
                        return IsAccept(frame) ? Term() : Next();
                    }
                }

                return null;
            }

            /// <summary>
            /// Virtual frame, never pop
            /// </summary>
            internal Frame LoadVirtualFrame(Frame frame)
            {
                frame.output = fstOutputs.GetNoOutput();
                frame.fsaState = -1;
                return frame;
            }

            /// <summary>
            /// Load frame for start arc(node) on fst
            /// </summary>
            internal Frame LoadFirstFrame(Frame frame)
            {
                frame.fstArc = fst.GetFirstArc(frame.fstArc);
                frame.output = frame.fstArc.Output();
                frame.fsaState = 0;
                return frame;
            }

            /// <summary>
            /// Load frame for target arc(node) on fst
            /// </summary>
            internal Frame LoadExpandFrame(Frame top, Frame frame)
            {
                if (!CanGrow(top))
                {
                    return null;
                }

                frame.fstArc = fst.ReadFirstRealTargetArc(top.fstArc.Target(), frame.fstArc, fstReader);
                frame.fsaState = fsa.Step(top.fsaState, frame.fstArc.Label());
                // if (TEST) System.out.println(" loadExpand frame="+frame);
                if (frame.fsaState == -1)
                {
                    return LoadNextFrame(top, frame);
                }

                frame.output = frame.fstArc.Output();
                return frame;
            }

            /// <summary>
            /// Load frame for sibling arc(node) on fst
            /// </summary>
            internal Frame LoadNextFrame(Frame top, Frame frame)
            {
                if (!CanRewind(frame))
                {
                    return null;
                }

                while (!frame.fstArc.IsLast())
                {
                    frame.fstArc = fst.ReadNextRealArc(frame.fstArc, fstReader);
                    frame.fsaState = fsa.Step(top.fsaState, frame.fstArc.Label());
                    if (frame.fsaState != -1)
                    {
                        break;
                    }
                }

                // if (TEST) System.out.println(" loadNext frame="+frame);
                if (frame.fsaState == -1)
                {
                    return null;
                }

                frame.output = frame.fstArc.Output();
                return frame;
            }

            /// <summary>
            /// Load frame for target arc(node) on fst, so that arc.label &gt;= label and
            /// !fsa.reject(arc.label)
            /// </summary>
            internal Frame LoadCeilFrame(int label, Frame top, Frame frame)
            {
                FST<FSTTermOutputs.TermData>.Arc<FSTTermOutputs.TermData> arc = frame.fstArc;
                arc = Util.Fst.Util.ReadCeilArc(label, fst, top.fstArc, arc, fstReader);
                if (arc == null)
                {
                    return null;
                }

                frame.fsaState = fsa.Step(top.fsaState, arc.Label());
                // if (TEST) System.out.println(" loadCeil frame="+frame);
                if (frame.fsaState == -1)
                {
                    return LoadNextFrame(top, frame);
                }

                frame.output = frame.fstArc.Output();
                return frame;
            }

            internal bool IsAccept(Frame frame)
            {
                // reach a term both fst&fsa accepts
                return fsa.IsAccept(frame.fsaState) && frame.fstArc.IsFinal();
            }

            internal bool IsValid(Frame frame)
            {
                // reach a prefix both fst&fsa won't reject
                return frame.fsaState != -1;
            }

            internal bool CanGrow(Frame frame)
            {
                // can walk forward on both fst&fsa
                return frame.fsaState != -1 && FST<FSTTermOutputs.TermData>.TargetHasArcs(frame.fstArc);
            }

            internal bool CanRewind(Frame frame)
            {
                // can jump to sibling
                return !frame.fstArc.IsLast();
            }

            internal void PushFrame(Frame frame)
            {
                term = Grow(frame.fstArc.Label());
                level++; // if (TEST) System.out.println("  term=" + term + " level=" + level);
            }

            internal Frame PopFrame()
            {
                term = Shrink();
                level--;
                metaUpto = metaUpto > level ? level : metaUpto;
                // if (TEST) System.out.println("  term=" + term + " level=" + level);
                return stack[level + 1];
            }

            internal Frame NewFrame()
            {
                if (level + 1 == stack.Length)
                {
                    Frame[] temp = new Frame[ArrayUtil.Oversize(level + 2, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
                    Array.Copy(stack, 0, temp, 0, stack.Length);
                    for (int i = stack.Length; i < temp.Length; i++)
                    {
                        temp[i] = new Frame();
                    }

                    stack = temp;
                }

                return stack[level + 1];
            }

            internal Frame TopFrame()
            {
                return stack[level];
            }

            internal BytesRefBuilder Grow(int label)
            {
                if (term == null)
                {
                    term = new BytesRefBuilder();
                }
                else
                {
                    term.Append((byte)(label));
                }

                return term;
            }

            internal BytesRefBuilder Shrink()
            {
                if (term.Length() == 0)
                {
                    term = null;
                }
                else
                {
                    term.SetLength(term.Length() - 1);
                }

                return term;
            }

            private readonly TermsReader pclass;
        }

        private readonly FSTTermsReader pclass;
    }

    internal static void Walk<T>(FST<T> fst)
        where T: class
    {
        List<FST.Arc<T>> queue = new List<FST.Arc<T>>();
        System.BitSet seen = new System.BitSet();
        FST.BytesReader reader = fst.GetBytesReader();
        FST.Arc<T> startArc = fst.GetFirstArc(new FST.Arc<T>());
        queue.Add(startArc);
        while (!queue.IsEmpty())
        {
            FST.Arc<T> arc = queue.Remove(0);
            long node = arc.Target();
            // System.out.println(arc);
            if (FST<T>.TargetHasArcs(arc) && !seen[(int)(node)])
            {
                seen.Set((int)(node));
                fst.ReadFirstRealTargetArc(node, arc, reader);
                while (true)
                {
                    queue.Add(new FST.Arc<T>().CopyFrom(arc));
                    if (arc.IsLast())
                    {
                        break;
                    }
                    else
                    {
                        fst.ReadNextRealArc(arc, reader);
                    }
                }
            }
        }
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(fields=" + fields.Count + ",delegate=" + postingsReader + ")";
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        postingsReader.CheckIntegrity(merge);
    }
}
