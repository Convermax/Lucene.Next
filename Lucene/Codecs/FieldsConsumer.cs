using Lucene.Index;

namespace Lucene.Codecs;

public abstract class FieldsConsumer : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected FieldsConsumer()
    {
    }

    // TODO: can we somehow compute stats for you...?
    // TODO: maybe we should factor out "limited" (only
    // iterables, no counts/stats) base classes from
    // Fields/Terms/Docs/AndPositions?
    /// <summary>
    /// Write all fields, terms and postings. This the "pull" API, allowing you to iterate more than
    /// once over the postings, somewhat analogous to using a DOM API to traverse an XML tree.
    ///
    /// <p><b>Notes</b>:
    ///
    /// <ul>
    ///   <li>You must compute index statistics, including each Term's docFreq and totalTermFreq, as
    ///       well as the summary sumTotalTermFreq, sumTotalDocFreq and docCount.
    ///   <li>You must skip terms that have no docs and fields that have no terms, even though the
    ///       provided Fields API will expose them; this typically requires lazily writing the field or
    ///       term until you've actually seen the first term or document.
    ///   <li>The provided Fields instance is limited: you cannot call any methods that return
    ///       statistics/counts; you cannot pass a non-null live docs when pulling docs/positions
    ///       enums.
    /// </ul>
    /// </summary>
    public abstract void Write(Fields fields, NormsProducer norms);
    /// <summary>
    /// Merges in the fields from the readers in <code>mergeState</code>. The default implementation
    /// skips and maps around deleted documents, and calls {@link #write(Fields,NormsProducer)}.
    /// Implementations can override this method for more sophisticated merging (bulk-byte copying,
    /// etc).
    /// </summary>
    public virtual void Merge(MergeState mergeState, NormsProducer norms)
    {
        IList<Fields> fields = new List<Fields>();
        IList<ReaderSlice> slices = new List<ReaderSlice>();
        int docBase = 0;
        for (int readerIndex = 0; readerIndex < mergeState.fieldsProducers.Length; readerIndex++)
        {
            FieldsProducer f = mergeState.fieldsProducers[readerIndex];
            int maxDoc = mergeState.maxDocs[readerIndex];
            if (f != null)
            {
                mergeState.CheckAborted();
                f.CheckIntegrity(mergeState.oneMerge);
                slices.Add(new ReaderSlice(docBase, maxDoc, readerIndex));
                fields.Add(f);
            }

            docBase += maxDoc;
        }

        Fields mergedFields = new MappedMultiFields(mergeState, new MultiFields(fields.ToArray(), slices.ToArray()));
        Write(mergedFields, norms);
    }

    // NOTE: strange but necessary so javadocs linting is happy:
    public abstract void Dispose();
}
