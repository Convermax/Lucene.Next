using Lucene.Index;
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

namespace Lucene.Codecs;
public abstract class NormsConsumer : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected NormsConsumer()
    {
    }

    /// <summary>
    /// Writes normalization values for a field.
    /// </summary>
    /// <param name = "field">field information</param>
    /// <param name = "normsProducer">NormsProducer of the numeric norm values</param>
    /// <exception cref = "IOException">if an I/O error occurred.</exception>
    public abstract void AddNormsField(FieldInfo field, NormsProducer normsProducer);
    /// <summary>
    /// Merges in the fields from the readers in <code>mergeState</code>. The default implementation
    /// calls {@link #mergeNormsField} for each field, filling segments with missing norms for the
    /// field with zeros. Implementations can override this method for more sophisticated merging
    /// (bulk-byte copying, etc).
    /// </summary>
    public virtual void Merge(MergeState mergeState)
    {
        foreach (NormsProducer normsProducer in mergeState.normsProducers)
        {
            if (normsProducer != null)
            {
                mergeState.CheckAborted();
                normsProducer.CheckIntegrity(mergeState.oneMerge);
            }
        }

        foreach (FieldInfo mergeFieldInfo in mergeState.mergeFieldInfos)
        {
            if (mergeFieldInfo.HasNorms())
            {
                MergeNormsField(mergeFieldInfo, mergeState);
            }
        }
    }

    /// <summary>
    /// Tracks state of one numeric sub-reader that we are merging
    /// </summary>
    private class NumericDocValuesSub : DocIDMerger<NumericDocValuesSub>.Sub
    {
        internal readonly NumericDocValues values;
        public NumericDocValuesSub(MergeState.DocMap docMap, NumericDocValues values) : base(docMap)
        {
            this.values = values;
            if (Asserts.Enabled && !(values.DocID() == -1))
                throw new InvalidOperationException("values.DocID()==-1");
        }

        public override int NextDoc()
        {
            return values.NextDoc();
        }
    }

    /// <summary>
    /// Merges the norms from <code>toMerge</code>.
    /// 
    /// <p>The default implementation calls {@link #addNormsField}, passing an Iterable that merges and
    /// filters deleted documents on the fly.
    /// </summary>
    public virtual void MergeNormsField(FieldInfo mergeFieldInfo, MergeState mergeState)
    {
        // TODO: try to share code with default merge of DVConsumer by passing MatchAllBits ?
        AddNormsField(mergeFieldInfo, new AnonymousNormsProducer(mergeFieldInfo, mergeState));
    }

    public abstract void Dispose();

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        private int docID = -1;
        private NumericDocValuesSub current;
        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            current = docIDMerger.Next();
            if (current == null)
            {
                docID = NO_MORE_DOCS;
            }
            else
            {
                docID = current.mappedDocID;
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            return 0;
        }

        public override long LongValue()
        {
            return current.values.LongValue();
        }

        private readonly DocIDMerger<NumericDocValuesSub> docIDMerger;
        public AnonymousNumericDocValues(DocIDMerger<NumericDocValuesSub> docIDMerger)
        {
            this.docIDMerger = docIDMerger;
        }
    }

    private sealed class AnonymousNormsProducer : NormsProducer
    {
        private readonly FieldInfo mergeFieldInfo;
        private readonly MergeState mergeState;

        public AnonymousNormsProducer(FieldInfo mergeFieldInfo, MergeState mergeState)
        {
            this.mergeFieldInfo = mergeFieldInfo;
            this.mergeState = mergeState;
        }

        public override NumericDocValues GetNorms(FieldInfo fieldInfo)
        {
            if (fieldInfo != mergeFieldInfo)
            {
                throw new ArgumentException("wrong fieldInfo");
            }

            IList<NumericDocValuesSub> subs = new List<NumericDocValuesSub>();
            if (Asserts.Enabled && !(mergeState.docMaps.Length == mergeState.docValuesProducers.Length))
                throw new InvalidOperationException("mergeState.docMaps.length==mergeState.docValuesProducers.length");
            for (int i = 0; i < mergeState.docValuesProducers.Length; i++)
            {
                NumericDocValues norms = null;
                NormsProducer normsProducer = mergeState.normsProducers[i];
                if (normsProducer != null)
                {
                    FieldInfo readerFieldInfo = mergeState.fieldInfos[i].FieldInfo(mergeFieldInfo.name);
                    if (readerFieldInfo != null && readerFieldInfo.HasNorms())
                    {
                        norms = normsProducer.GetNorms(readerFieldInfo);
                    }
                }

                if (norms != null)
                {
                    subs.Add(new NumericDocValuesSub(mergeState.docMaps[i], norms));
                }
            }

            DocIDMerger<NumericDocValuesSub> docIDMerger = DocIDMerger<NumericDocValuesSub>.Of(subs, mergeState.needsIndexSort);
            return new AnonymousNumericDocValues(docIDMerger);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override void Dispose()
        {
        }
    }
}