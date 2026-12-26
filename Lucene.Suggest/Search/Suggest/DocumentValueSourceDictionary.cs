using Lucene.Documents;
using Lucene.Index;

namespace Lucene.Search.Suggest;

/// <summary>
/// <para>
/// IDictionary with terms and optionally payload and optionally contexts information taken from
/// stored fields in a Lucene index. Similar to <see cref="DocumentDictionary"/>, except it obtains the
/// weight of the terms in a document based on a <see cref="LongValuesSource"/>. <b>NOTE:</b>
/// </para>
/// <list type="bullet">
/// <item><description>The term field has to be stored; if it is missing, the document is skipped.</description></item>
/// <item><description>The payload and contexts field are optional and are not required to be stored.</description></item>
/// </list>
/// <para>
/// In practice the <see cref="LongValuesSource"/> will likely be obtained using the lucene expression
/// module. The following example shows how to create a <see cref="LongValuesSource"/> from a simple
/// addition of two fields: <c>Expression expression = JavascriptCompiler.compile("f1 + f2"); SimpleBindings bindings = new SimpleBindings(); bindings.add("f1", DoubleValuesSource.fromLongField("f1")); bindings.add("f2", DoubleValuesSource.fromLongField("f2")); LongValuesSource valueSource = expression.getDoubleValuesSource(bindings).toLongValuesSource();</c>
/// </para>
/// </summary>
public class DocumentValueSourceDictionary : DocumentDictionary
{
    private readonly LongValuesSource weightsValueSource;

    /// <summary>
    /// Creates a new dictionary with the contents of the fields named <c>field</c> for the
    /// terms, <c>payload</c> for the corresponding payloads, <c>contexts</c> for the
    /// associated contexts and uses the <c>weightsValueSource</c> supplied to determine the
    /// score.
    /// </summary>
    public DocumentValueSourceDictionary(IndexReader reader, string field, LongValuesSource weightsValueSource, string payload, string contexts) : base(reader, field, null, payload, contexts)
    {
        this.weightsValueSource = weightsValueSource;
    }

    /// <summary>
    /// Creates a new dictionary with the contents of the fields named <c>field</c> for the
    /// terms, <c>payloadField</c> for the corresponding payloads and uses the <c>weightsValueSource</c> supplied to determine the score.
    /// </summary>
    public DocumentValueSourceDictionary(IndexReader reader, string field, LongValuesSource weightsValueSource, string payload) : base(reader, field, null, payload)
    {
        this.weightsValueSource = weightsValueSource;
    }

    /// <summary>
    /// Creates a new dictionary with the contents of the fields named <c>field</c> for the terms
    /// and uses the <c>weightsValueSource</c> supplied to determine the score.
    /// </summary>
    public DocumentValueSourceDictionary(IndexReader reader, string field, LongValuesSource weightsValueSource) : base(reader, field, null, null)
    {
        this.weightsValueSource = weightsValueSource;
    }

    public override IInputIterator GetEntryIterator() => new DocumentValueSourceInputIterator(this, payloadField != null, contextsField != null);

    internal sealed class DocumentValueSourceInputIterator : DocumentDictionary.DocumentInputIterator
    {
        private readonly DocumentValueSourceDictionary pclass;
        private LongValues currentWeightValues;

        /// <summary>
        /// leaves of the reader
        /// </summary>
        private readonly IList<LeafReaderContext> leaves;

        /// <summary>
        /// starting docIds of all the leaves
        /// </summary>
        private readonly int[] starts;

        /// <summary>
        /// current leave index
        /// </summary>
        private int currentLeafIndex = 0;

        public DocumentValueSourceInputIterator(DocumentValueSourceDictionary pclass, bool hasPayloads, bool hasContexts) : base(pclass, hasPayloads, hasContexts)
        {
            this.pclass = pclass;
            leaves = pclass.reader.Leaves;
            starts = new int[leaves.Count + 1];
            for (int i = 0; i < leaves.Count; i++)
            {
                starts[i] = leaves[i].DocBase;
            }

            starts[leaves.Count] = pclass.reader.MaxDoc;
            currentWeightValues = (leaves.Count > 0) ? pclass.weightsValueSource.GetValues(leaves[currentLeafIndex], null) : null;
        }

        /// <summary>
        /// Returns the weight for the current <c>docId</c> as computed by the <c>weightsValueSource</c>
        /// </summary>
        protected override long GetWeight(Document doc, int docId)
        {
            if (currentWeightValues == null)
            {
                return 0;
            }

            int subIndex = ReaderUtil.GetSubIndex(docId, starts);
            if (subIndex != currentLeafIndex)
            {
                currentLeafIndex = subIndex;
                currentWeightValues = pclass.weightsValueSource.GetValues(leaves[currentLeafIndex], null);
            }

            if (currentWeightValues.AdvanceExact(docId - starts[subIndex]))
            {
                return currentWeightValues.LongValue();
            }
            else
            {
                return 0;
            }
        }
    }
}
