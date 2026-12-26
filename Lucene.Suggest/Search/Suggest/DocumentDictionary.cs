using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Spell;
using Lucene.Util;

namespace Lucene.Search.Suggest;

/// <summary>
/// IDictionary with terms, weights, payload (optional) and contexts (optional) information taken from
/// stored/indexed fields in a Lucene index. <b>NOTE:</b>
///
/// <list type="bullet">
/// <item><description>The term field has to be stored; if it is missing, the document is skipped.</description></item>
/// <item><description>The payload and contexts field are optional and are not required to be stored.</description></item>
/// <item><description>The weight field can be stored or can be a <see cref="NumericDocValues"/>. If the weight field is
///       not defined, the value of the weight is <c>0</c></description></item>
/// </list>
/// </summary>
public class DocumentDictionary : IDictionary
{
    /// <summary>
    /// <see cref="IndexReader"/> to load documents from
    /// </summary>
    protected readonly IndexReader reader;

    /// <summary>
    /// <see cref="StoredFields"/> for this reader
    /// </summary>
    protected readonly StoredFields storedFields;

    /// <summary>
    /// Field to read payload from
    /// </summary>
    protected readonly string payloadField;

    /// <summary>
    /// Field to read contexts from
    /// </summary>
    protected readonly string contextsField;

    private readonly string field;
    private readonly string weightField;

    /// <summary>
    /// Creates a new dictionary with the contents of the fields named <c>field</c> for the terms
    /// and <c>weightField</c> for the weights that will be used for the corresponding terms.
    /// </summary>
    public DocumentDictionary(IndexReader reader, string field, string weightField) : this(reader, field, weightField, null)
    {
    }

    /// <summary>
    /// Creates a new dictionary with the contents of the fields named <c>field</c> for the
    /// terms, <c>weightField</c> for the weights that will be used for the corresponding terms
    /// and <c>payloadField</c> for the corresponding payloads for the entry.
    /// </summary>
    public DocumentDictionary(IndexReader reader, string field, string weightField, string payloadField) : this(reader, field, weightField, payloadField, null)
    {
    }

    /// <summary>
    /// Creates a new dictionary with the contents of the fields named <c>field</c> for the
    /// terms, <c>weightField</c> for the weights that will be used for the corresponding terms,
    /// <c>payloadField</c> for the corresponding payloads for the entry and <c>contextsField</c> for associated contexts.
    /// </summary>
    public DocumentDictionary(IndexReader reader, string field, string weightField, string payloadField, string contextsField)
    {
        this.reader = reader;
        this.storedFields = reader.GetStoredFields();
        this.field = field;
        this.weightField = weightField;
        this.payloadField = payloadField;
        this.contextsField = contextsField;
    }

    public virtual IInputIterator GetEntryIterator() => new DocumentInputIterator(this, payloadField != null, contextsField != null);

    /// <summary>
    /// Implements <see cref="IInputIterator"/> from stored fields.
    /// </summary>
    protected internal class DocumentInputIterator : IInputIterator
    {
        private readonly DocumentDictionary pclass;
        private readonly int docCount;
        private readonly HashSet<string> relevantFields;
        private readonly bool hasPayloads;
        private readonly bool hasContexts;
        private readonly IBits liveDocs;
        private int currentDocId = -1;
        private long currentWeight = 0;
        private BytesRef currentPayload = null;
        private HashSet<BytesRef> currentContexts;
        private readonly NumericDocValues weightValues;
        internal IIndexableField[] currentDocFields = new IIndexableField[0];
        internal int nextFieldsPosition = 0;

        /// <summary>
        /// Creates an iterator over term, weight and payload fields from the lucene index. setting
        /// <c>hasPayloads</c> to false, implies an iterator over only term and weight.
        /// </summary>
        public DocumentInputIterator(DocumentDictionary pclass, bool hasPayloads, bool hasContexts)
        {
            this.pclass = pclass;
            this.hasPayloads = hasPayloads;
            this.hasContexts = hasContexts;
            docCount = pclass.reader.MaxDoc - 1;
            weightValues = (pclass.weightField != null) ? MultiDocValues.GetNumericValues(pclass.reader, pclass.weightField) : null;
            liveDocs = (pclass.reader.Leaves.Count > 0) ? MultiBits.GetLiveDocs(pclass.reader) : null;
            relevantFields = GetRelevantFields(new string[] { pclass.field, pclass.weightField, pclass.payloadField, pclass.contextsField });
        }

        public virtual long Weight()
        {
            return currentWeight;
        }

        public virtual BytesRef Next()
        {
            while (true)
            {
                if (nextFieldsPosition < currentDocFields.Length)
                {
                    // Still values left from the document
                    IIndexableField nextFieldValue = currentDocFields[nextFieldsPosition++];
                    if (nextFieldValue.BinaryValue != null)
                    {
                        return nextFieldValue.BinaryValue;
                    }
                    else if (nextFieldValue.StringValue != null)
                    {
                        return new BytesRef(nextFieldValue.StringValue);
                    }
                    else
                    {
                        continue;
                    }
                }

                if (currentDocId == docCount)
                {
                    // Iterated over all the documents.
                    break;
                }

                currentDocId++;
                if (liveDocs != null && !liveDocs.Get(currentDocId))
                {
                    continue;
                }

                Document doc = pclass.storedFields.GetDocument(currentDocId, relevantFields);

                BytesRef tempPayload = null;
                if (hasPayloads)
                {
                    IIndexableField payload = doc.GetField(pclass.payloadField);
                    if (payload != null)
                    {
                        if (payload.BinaryValue != null)
                        {
                            tempPayload = payload.BinaryValue;
                        }
                        else if (payload.StringValue != null)
                        {
                            tempPayload = new BytesRef(payload.StringValue);
                        }
                    }
                    // in case that the iterator has payloads configured, use empty values
                    // instead of null for payload
                    if (tempPayload == null)
                    {
                        tempPayload = new BytesRef();
                    }
                }

                HashSet<BytesRef> tempContexts;
                if (hasContexts)
                {
                    tempContexts = new HashSet<BytesRef>();
                    IIndexableField[] contextFields = doc.GetFields(pclass.contextsField);
                    foreach (IIndexableField contextField in contextFields)
                    {
                        if (contextField.BinaryValue != null)
                        {
                            tempContexts.Add(contextField.BinaryValue);
                        }
                        else if (contextField.StringValue != null)
                        {
                            tempContexts.Add(new BytesRef(contextField.StringValue));
                        }
                        else
                        {
                            continue;
                        }
                    }
                }
                else
                {
                    tempContexts = new HashSet<BytesRef>();
                }

                currentDocFields = doc.GetFields(pclass.field);
                nextFieldsPosition = 0;
                if (currentDocFields.Length == 0)
                { // no values in this document
                    continue;
                }

                IIndexableField fieldValue = currentDocFields[nextFieldsPosition++];
                BytesRef tempTerm;
                if (fieldValue.BinaryValue != null)
                {
                    tempTerm = fieldValue.BinaryValue;
                }
                else if (fieldValue.StringValue != null)
                {
                    tempTerm = new BytesRef(fieldValue.StringValue);
                }
                else
                {
                    continue;
                }

                currentPayload = tempPayload;
                currentContexts = tempContexts;
                currentWeight = GetWeight(doc, currentDocId);

                return tempTerm;
            }

            return null;
        }

        public virtual BytesRef Payload()
        {
            return currentPayload;
        }

        public virtual bool HasPayloads()
        {
            return hasPayloads;
        }

        /// <summary>
        /// Returns the value of the <c>weightField</c> for the current document. Retrieves the
        /// value for the <c>weightField</c> if it's stored (using <c>doc</c>) or if it's
        /// indexed as <see cref="NumericDocValues"/> (using <c>docId</c>) for the document. If no value
        /// is found, then the weight is 0.
        /// </summary>
        protected virtual long GetWeight(Document doc, int docId)
        {
            IIndexableField weight = doc.GetField(pclass.weightField);
            if (weight != null)
            { // found weight as stored
                return (weight.NumericValue != null) ? weight.NumericValue.LongValue : 0;
            }
            else if (weightValues != null)
            { // found weight as NumericDocValue
                if (weightValues.DocID < docId)
                {
                    weightValues.Advance(docId);
                }

                if (weightValues.DocID == docId)
                {
                    return weightValues.LongValue;
                }
                else
                {
                    // missing
                    return 0;
                }
            }
            else
            { // fall back
                return 0;
            }
        }

        private HashSet<string> GetRelevantFields(params string[] fields)
        {
            HashSet<string> relevantFields = new HashSet<string>();
            foreach (string relevantField in fields)
            {
                if (relevantField != null)
                {
                    relevantFields.Add(relevantField);
                }
            }

            return relevantFields;
        }

        public virtual HashSet<BytesRef> Contexts()
        {
            if (hasContexts)
            {
                return currentContexts;
            }

            return null;
        }

        public virtual bool HasContexts()
        {
            return hasContexts;
        }
    }
}
