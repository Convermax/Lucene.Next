using Lucene.Analysis;
using Lucene.Analysis.Miscellaneous;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// Field that indexes a string value and a weight as a weighted completion against a named
/// suggester. Field is tokenized, not stored and stores documents, frequencies and positions. Field
/// can be used to provide near real time document suggestions.
/// </para>
/// <para>
/// Besides the usual <see cref="Lucene.Analysis.Analyzer"/>s, <see cref="CompletionAnalyzer"/> can
/// be used to tune suggest field only parameters (e.g. preserving token separators, preserving
/// position increments when converting the token stream to an automaton)
/// </para>
/// <para>
/// Example indexing usage:
/// </para>
/// <code>
/// document.add(new SuggestField(name, "suggestion", 4));
/// </code>
/// <para>
/// To perform document suggestions based on the field, use <see cref="SuggestIndexSearcher.Suggest(CompletionQuery, int, bool)"/>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SuggestField : Field
{
    /// <summary>
    /// Default field type for suggest field
    /// </summary>
    public static readonly FieldType DefaultFieldType = new FieldType();

    static SuggestField()
    {
        DefaultFieldType.IsTokenized = true;
        DefaultFieldType.IsStored = false;
        DefaultFieldType.StoreTermVectors = false;
        DefaultFieldType.OmitNorms = false;
        DefaultFieldType.IndexOptions = IndexOptions.DocsAndFreqsAndPositions;
        DefaultFieldType.Freeze();
    }

    internal static readonly byte Type = 0;

    private readonly BytesRef surfaceForm;
    private readonly int weight;

    /// <summary>
    /// Creates a <see cref="SuggestField"/>
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">field value to get suggestions on</param>
    /// <param name="weight">field weight</param>
    /// <exception cref="ArgumentException">if either the name or value is null, if value is an empty
    ///     string, if the weight is negative, if value contains any reserved characters</exception>
    public SuggestField(string name, string value, int weight) : base(name, value, DefaultFieldType)
    {
        if (weight < 0)
        {
            throw new ArgumentException("weight must be >= 0");
        }

        if (value.Length == 0)
        {
            throw new ArgumentException("value must have a length > 0");
        }

        for (int i = 0; i < value.Length; i++)
        {
            if (IsReserved(value.CharAt(i)))
            {
                throw new ArgumentException("Illegal input [" + value + "] UTF-16 codepoint [0x" + Integer.ToHexString((int)value.CharAt(i)) + "] at position " + i + " is a reserved character");
            }
        }

        this.surfaceForm = new BytesRef(value);
        this.weight = weight;
    }

    public override TokenStream GetTokenStream(Analyzer analyzer, TokenStream reuse)
    {
        CompletionTokenStream completionStream = WrapTokenStream(base.GetTokenStream(analyzer, reuse));
        completionStream.SetPayload(BuildSuggestPayload());
        return completionStream;
    }

    /// <summary>
    /// <para>
    /// Wraps a <c>stream</c> with a CompletionTokenStream.
    /// </para>
    /// <para>
    /// Subclasses can override this method to change the indexing pipeline.
    /// </para>
    /// </summary>
    protected virtual CompletionTokenStream WrapTokenStream(TokenStream stream)
    {
        if (stream is CompletionTokenStream)
        {
            return (CompletionTokenStream)stream;
        }
        else
        {
            return new CompletionTokenStream(stream);
        }
    }

    /// <summary>
    /// Returns a byte to denote the type of the field
    /// </summary>
    protected virtual byte GetSuggestType()
    {
        return Type;
    }

    private BytesRef BuildSuggestPayload()
    {
        MemoryStream byteArrayOutputStream = new MemoryStream();
        try
        {
            using (OutputStreamDataOutput output = new OutputStreamDataOutput(byteArrayOutputStream))
            {
                output.WriteVInt(surfaceForm.Length);
                output.WriteBytes(surfaceForm.Bytes, surfaceForm.Offset, surfaceForm.Length);
                output.WriteVInt(weight + 1);
                output.WriteByte(GetSuggestType());
            }
        }
        catch (IOException e)
        {
            throw new Exception(e.Message, e); // not possible, it's a ByteArrayOutputStream!
        }

        return new BytesRef(byteArrayOutputStream.ToArray());
    }

    private bool IsReserved(char c)
    {
        return c == ConcatenateGraphFilter.SepLabel || c == CompletionAnalyzer.HoleCharacter || c == NRTSuggesterBuilder.EndByte;
    }
}
