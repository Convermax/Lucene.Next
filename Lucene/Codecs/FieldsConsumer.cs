using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// Abstract API that consumes terms, doc, freq, prox, offset and payloads postings. Concrete
/// implementations of this actually do "something" with the postings (write it into the index in a
/// specific format).
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
    /// <para>
    /// Write all fields, terms and postings. This the "pull" API, allowing you to iterate more than
    /// once over the postings, somewhat analogous to using a DOM API to traverse an XML tree.
    /// </para>
    /// <para>
    /// <b>Notes</b>:
    /// </para>
    /// <list type="bullet">
    /// <item><description>You must compute index statistics, including each Term's docFreq and totalTermFreq, as
    ///       well as the summary sumTotalTermFreq, sumTotalDocFreq and docCount.</description></item>
    /// <item><description>You must skip terms that have no docs and fields that have no terms, even though the
    ///       provided Fields API will expose them; this typically requires lazily writing the field or
    ///       term until you've actually seen the first term or document.</description></item>
    /// <item><description>The provided Fields instance is limited: you cannot call any methods that return
    ///       statistics/counts; you cannot pass a non-null live docs when pulling docs/positions
    ///       enums.</description></item>
    /// </list>
    /// </summary>
    public abstract void Write(Fields fields, NormsProducer norms);
    /// <summary>
    /// Merges in the fields from the readers in <c>mergeState</c>. The default implementation
    /// skips and maps around deleted documents, and calls <see cref="Write(Fields, NormsProducer)"/>.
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
