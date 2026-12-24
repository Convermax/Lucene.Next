using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// <para>
/// Abstract API that consumes normalization values. Concrete implementations of this actually do
/// "something" with the norms (write it into the index in a specific format).
/// </para>
/// <para>
/// The lifecycle is:
/// </para>
/// <list type="number">
/// <item><description>NormsConsumer is created by <see cref="NormsFormat.NormsConsumer(SegmentWriteState)"/>.</description></item>
/// <item><description><c>AddNormsField</c> is called for each field with normalization values. The API is a
///       "pull" rather than "push", and the implementation is free to iterate over the values
///       multiple times (<c>IEnumerable.GetEnumerator()</c>).</description></item>
/// <item><description>After all fields are added, the consumer is <c>Dispose</c>d.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
    /// Merges in the fields from the readers in <c>mergeState</c>. The default implementation
    /// calls <see cref="MergeNormsField"/> for each field, filling segments with missing norms for the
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
    /// <para>
    /// Merges the norms from <c>toMerge</c>.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="AddNormsField"/>, passing an Iterable that merges and
    /// filters deleted documents on the fly.
    /// </para>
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
