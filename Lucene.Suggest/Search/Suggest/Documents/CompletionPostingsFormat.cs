using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util.Fst;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// A <see cref="PostingsFormat"/> which supports document suggestion based on indexed <see cref="SuggestField"/>s. Document suggestion is based on an weighted FST which map analyzed terms of a
/// <see cref="SuggestField"/> to its surface form and document id.
/// </para>
/// <para>
/// Files:
/// </para>
/// <list type="bullet">
/// <item><description><c>.lkp</c>: Completion Dictionary</description></item>
/// <item><description><c>.cmp</c>: Completion Index</description></item>
/// </list>
/// <para>
/// <para><b>Completion Dictionary</b></para>
/// </para>
/// <para>
/// The .lkp file contains an FST for each suggest field
/// </para>
/// <list type="bullet">
/// <item><description>CompletionDict (.lkp) --&gt; Header, FST^NumSuggestFields, Footer</description></item>
/// <item><description>Header --&gt; <see cref="CodecUtil.WriteHeader">CodecHeader</see>
///       &lt;!-- TODO: should the FST output be mentioned at all? --&gt;</description></item>
/// <item><description>FST --&gt; <see cref="FST">FST&lt;Long, BytesRef&gt;</see></description></item>
/// <item><description>Footer --&gt; <see cref="CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
/// Notes:
/// </para>
/// <list type="bullet">
/// <item><description>Header is a <see cref="CodecUtil.WriteHeader">CodecHeader</see> storing the version information for
///       the Completion implementation.</description></item>
/// <item><description>FST maps all analyzed forms to surface forms of a SuggestField</description></item>
/// </list>
/// <para>
/// <para><b>Completion Index</b></para>
/// </para>
/// <para>
/// The .cmp file contains an index into the completion dictionary, so that it can be accessed
/// randomly.
/// </para>
/// <list type="bullet">
/// <item><description>CompletionIndex (.cmp) --&gt; Header, NumSuggestFields, Entry^NumSuggestFields,
///       Footer</description></item>
/// <item><description>Header --&gt; <see cref="CodecUtil.WriteHeader">CodecHeader</see></description></item>
/// <item><description>NumSuggestFields --&gt; <see cref="DataOutput.WriteVInt">Uint32</see></description></item>
/// <item><description>Entry --&gt; FieldNumber, CompletionDictionaryOffset, MinWeight, MaxWeight, Type</description></item>
/// <item><description>FieldNumber --&gt; <see cref="DataOutput.WriteVInt">Uint32</see></description></item>
/// <item><description>CompletionDictionaryOffset --&gt; <see cref="DataOutput.WriteVLong">Uint64</see></description></item>
/// <item><description>MinWeight --&gt; <see cref="DataOutput.WriteVLong">Uint64</see></description></item>
/// <item><description>MaxWeight --&gt; <see cref="DataOutput.WriteVLong">Uint64</see></description></item>
/// <item><description>Type --&gt; <see cref="DataOutput.WriteByte">Byte</see></description></item>
/// <item><description>Footer --&gt; <see cref="CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
/// Notes:
/// </para>
/// <list type="bullet">
/// <item><description>Header is a <see cref="CodecUtil.WriteHeader">CodecHeader</see> storing the version information for
///       the Completion implementation.</description></item>
/// <item><description>NumSuggestFields is the number of suggest fields indexed</description></item>
/// <item><description>FieldNumber is the fields number from <see cref="FieldInfos"/>. (.fnm)</description></item>
/// <item><description>CompletionDictionaryOffset is the file offset of a field's FST in CompletionDictionary
///       (.lkp)</description></item>
/// <item><description>MinWeight and MaxWeight are the global minimum and maximum weight for the field</description></item>
/// <item><description>Type indicates if the suggester has context or not</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class CompletionPostingsFormat : PostingsFormat
{
    internal static readonly int CompletionCodecVersion = 1;
    internal static readonly int CompletionVersionCurrent = CompletionCodecVersion;
    internal static readonly string IndexExtension = "cmp";
    internal static readonly string DictExtension = "lkp";

    /// <summary>
    /// Creates a <see cref="CompletionPostingsFormat"/> with the given name.
    /// </summary>
    public CompletionPostingsFormat(string name) : base(name)
    {
    }

    /// <summary>
    /// Concrete implementation should specify the delegating postings format
    /// </summary>
    protected abstract PostingsFormat DelegatePostingsFormat();

    public override FieldsConsumer GetFieldsConsumer(SegmentWriteState state)
    {
        PostingsFormat delegatePostingsFormat = DelegatePostingsFormat();
        if (delegatePostingsFormat == null)
        {
            throw new NotSupportedException("Error - " + GetType().GetName() + " has been constructed without a choice of PostingsFormat");
        }

        return new CompletionFieldsConsumer(Name, delegatePostingsFormat, state);
    }

    public override FieldsProducer GetFieldsProducer(SegmentReadState state)
    {
        return new CompletionFieldsProducer(Name, state);
    }
}
