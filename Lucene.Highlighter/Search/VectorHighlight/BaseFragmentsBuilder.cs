using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Highlight;
using SubInfo = Lucene.Search.VectorHighlight.FieldFragList.WeightedFragInfo.SubInfo;
using Toffs = Lucene.Search.VectorHighlight.FieldPhraseList.WeightedPhraseInfo.Toffs;
using WeightedFragInfo = Lucene.Search.VectorHighlight.FieldFragList.WeightedFragInfo;

namespace Lucene.Search.VectorHighlight;

/// <summary>
/// <para>
/// Base FragmentsBuilder implementation that supports colored pre/post tags and multivalued fields.
/// </para>
/// <para>
/// Uses <see cref="IBoundaryScanner"/> to determine fragments.
/// </para>
/// </summary>
public abstract class BaseFragmentsBuilder : IFragmentsBuilder
{
    protected string[] preTags, postTags;
    public static readonly string[] ColoredPreTags = new string[] { "<b style=\"background:yellow\">", "<b style=\"background:lawngreen\">", "<b style=\"background:aquamarine\">", "<b style=\"background:magenta\">", "<b style=\"background:palegreen\">", "<b style=\"background:coral\">", "<b style=\"background:wheat\">", "<b style=\"background:khaki\">", "<b style=\"background:lime\">", "<b style=\"background:deepskyblue\">", "<b style=\"background:deeppink\">", "<b style=\"background:salmon\">", "<b style=\"background:peachpuff\">", "<b style=\"background:violet\">", "<b style=\"background:mediumpurple\">", "<b style=\"background:palegoldenrod\">", "<b style=\"background:darkkhaki\">", "<b style=\"background:springgreen\">", "<b style=\"background:turquoise\">", "<b style=\"background:powderblue\">" };
    public static readonly string[] ColoredPostTags = new string[] { "</b>" };
    private char multiValuedSeparator = ' ';
    private readonly IBoundaryScanner boundaryScanner;
    private bool discreteMultiValueHighlighting = false;

    protected BaseFragmentsBuilder() : this(new string[] { "<b>" }, new string[] { "</b>" })
    {
    }

    protected BaseFragmentsBuilder(string[] preTags, string[] postTags) : this(preTags, postTags, new SimpleBoundaryScanner())
    {
    }

    protected BaseFragmentsBuilder(IBoundaryScanner boundaryScanner) : this(new string[] { "<b>" }, new string[] { "</b>" }, boundaryScanner)
    {
    }

    protected BaseFragmentsBuilder(string[] preTags, string[] postTags, IBoundaryScanner boundaryScanner)
    {
        this.preTags = preTags;
        this.postTags = postTags;
        this.boundaryScanner = boundaryScanner;
    }

    internal static object CheckTagsArgument(object tags)
    {
        if (tags is string)
        {
            return tags;
        }
        else if (tags is string[])
        {
            return tags;
        }

        throw new ArgumentException("type of preTags/postTags must be a String or String[]");
    }

    public abstract IList<WeightedFragInfo> GetWeightedFragInfoList(IList<WeightedFragInfo> src);

    private static readonly IEncoder NullEncoder = new DefaultEncoder();

    public virtual string CreateFragment(IndexReader reader, int docId, string fieldName, FieldFragList fieldFragList)
    {
        return CreateFragment(reader, docId, fieldName, fieldFragList, preTags, postTags, NullEncoder);
    }

    public virtual string[] CreateFragments(IndexReader reader, int docId, string fieldName, FieldFragList fieldFragList, int maxNumFragments)
    {
        return CreateFragments(reader, docId, fieldName, fieldFragList, maxNumFragments, preTags, postTags, NullEncoder);
    }

    public virtual string CreateFragment(IndexReader reader, int docId, string fieldName, FieldFragList fieldFragList, string[] preTags, string[] postTags, IEncoder encoder)
    {
        string[] fragments = CreateFragments(reader, docId, fieldName, fieldFragList, 1, preTags, postTags, encoder);
        if (fragments == null || fragments.Length == 0)
            return null;
        return fragments[0];
    }

    public virtual string[] CreateFragments(IndexReader reader, int docId, string fieldName, FieldFragList fieldFragList, int maxNumFragments, string[] preTags, string[] postTags, IEncoder encoder)
    {
        if (maxNumFragments < 0)
        {
            throw new ArgumentException("maxNumFragments(" + maxNumFragments + ") must be positive number.");
        }

        IList<WeightedFragInfo> fragInfos = fieldFragList.FragInfos;
        Field[] values = GetFields(reader, docId, fieldName);
        if (values.Length == 0)
        {
            return null;
        }

        if (discreteMultiValueHighlighting && values.Length > 1)
        {
            fragInfos = DiscreteMultiValueHighlighting(fragInfos, values);
        }

        fragInfos = GetWeightedFragInfoList(fragInfos);
        int limitFragments = maxNumFragments < fragInfos.Count ? maxNumFragments : fragInfos.Count;
        IList<string> fragments = new List<string>(limitFragments);

        StringBuilder buffer = new StringBuilder();
        int[] nextValueIndex = new int[] { 0 };
        for (int n = 0; n < limitFragments; n++)
        {
            WeightedFragInfo fragInfo = fragInfos[n];
            fragments.Add(MakeFragment(buffer, nextValueIndex, values, fragInfo, preTags, postTags, encoder));
        }

        return fragments.ToArray();
    }

    protected virtual Field[] GetFields(IndexReader reader, int docId, string fieldName)
    {
        // according to javadoc, doc.getFields(fieldName) cannot be used with lazy loaded field???
        IList<Field> fields = new List<Field>();
        reader.GetStoredFields().VisitDocument(docId, new AnonymousStoredFieldVisitor(fields, fieldName));
        return fields.ToArray();
    }

    private sealed class AnonymousStoredFieldVisitor(IList<Field> fields, string fieldName) : StoredFieldVisitor
    {
        public override void StringField(FieldInfo fieldInfo, string value)
        {
            Objects.RequireNonNull(value, "String value should not be null");
            FieldType ft = new FieldType(TextField.TypeStored);
            ft.StoreTermVectors = fieldInfo.HasTermVectors;
            fields.Add(new Field(fieldInfo.Name, value, ft));
        }

        public override Status NeedsField(FieldInfo fieldInfo)
        {
            return fieldInfo.Name.Equals(fieldName) ? Status.Yes : Status.No;
        }
    }

    protected virtual string MakeFragment(StringBuilder buffer, int[] index, Field[] values, WeightedFragInfo fragInfo, string[] preTags, string[] postTags, IEncoder encoder)
    {
        StringBuilder fragment = new StringBuilder();
        int s = fragInfo.StartOffset;
        int[] modifiedStartOffset = new int[] { s };
        string src = GetFragmentSourceMSO(buffer, index, values, s, fragInfo.EndOffset, modifiedStartOffset);
        int srcIndex = 0;
        foreach (SubInfo subInfo in fragInfo.SubInfos)
        {
            foreach (Toffs to in subInfo.TermsOffsets)
            {
                fragment.Append(encoder.EncodeText(src.SubstringFromTo(srcIndex, to.StartOffset - modifiedStartOffset[0]))).Append(GetPreTag(preTags, subInfo.Seqnum)).Append(encoder.EncodeText(src.SubstringFromTo(to.StartOffset - modifiedStartOffset[0], to.EndOffset - modifiedStartOffset[0]))).Append(GetPostTag(postTags, subInfo.Seqnum));
                srcIndex = to.EndOffset - modifiedStartOffset[0];
            }
        }

        fragment.Append(encoder.EncodeText(src.Substring(srcIndex)));
        return fragment.ToString();
    }

    protected virtual string GetFragmentSourceMSO(StringBuilder buffer, int[] index, Field[] values, int startOffset, int endOffset, int[] modifiedStartOffset)
    {
        while (buffer.Length < endOffset && index[0] < values.Length)
        {
            buffer.Append(values[index[0]++].StringValue);
            buffer.Append(MultiValuedSeparator);
        }

        int bufferLength = buffer.Length;
        // we added the multi value char to the last buffer, ignore it
        if (values[index[0] - 1].FieldType.IsTokenized)
        {
            bufferLength--;
        }

        int eo = bufferLength < endOffset ? bufferLength : boundaryScanner.FindEndOffset(buffer, endOffset);
        modifiedStartOffset[0] = boundaryScanner.FindStartOffset(buffer, startOffset);
        return buffer.Substring(modifiedStartOffset[0], eo);
    }

    protected virtual string GetFragmentSource(StringBuilder buffer, int[] index, Field[] values, int startOffset, int endOffset)
    {
        while (buffer.Length < endOffset && index[0] < values.Length)
        {
            buffer.Append(values[index[0]].StringValue);
            buffer.Append(multiValuedSeparator);
            index[0]++;
        }

        int eo = buffer.Length < endOffset ? buffer.Length : endOffset;
        return buffer.ToString(startOffset, eo - startOffset);
    }

    protected virtual IList<WeightedFragInfo> DiscreteMultiValueHighlighting(IList<WeightedFragInfo> fragInfos, Field[] fields)
    {
        Dictionary<string, IList<WeightedFragInfo>> fieldNameToFragInfos = new Dictionary<string, IList<WeightedFragInfo>>();
        foreach (Field field in fields)
        {
            fieldNameToFragInfos.Put(field.Name, new List<WeightedFragInfo>());
        }

        foreach (WeightedFragInfo fragInfo in fragInfos)
        {
            int fieldStart;
            int fieldEnd = 0;
            foreach (Field field in fields)
            {
                if (field.StringValue.IsEmpty())
                {
                    fieldEnd++;
                    continue;
                }

                fieldStart = fieldEnd;
                fieldEnd += field.StringValue.Length + 1; // + 1 for going to next field with same name.

                if (fragInfo.StartOffset >= fieldStart && fragInfo.EndOffset >= fieldStart && fragInfo.StartOffset <= fieldEnd && fragInfo.EndOffset <= fieldEnd)
                {
                    fieldNameToFragInfos.GetValueOrDefault(field.Name).Add(fragInfo);
                    break;
                }

                if (fragInfo.SubInfos.IsEmpty())
                {
                    break;
                }

                Toffs firstToffs = fragInfo.SubInfos[0].TermsOffsets[0];
                if (fragInfo.StartOffset >= fieldEnd || firstToffs.StartOffset >= fieldEnd)
                {
                    continue;
                }

                int fragStart = fieldStart;
                if (fragInfo.StartOffset > fieldStart && fragInfo.StartOffset < fieldEnd)
                {
                    fragStart = fragInfo.StartOffset;
                }

                int fragEnd = fieldEnd;
                if (fragInfo.EndOffset > fieldStart && fragInfo.EndOffset < fieldEnd)
                {
                    fragEnd = fragInfo.EndOffset;
                }

                IList<SubInfo> subInfos = new List<SubInfo>();
                //  The boost of the new info will be the sum of the boosts of its SubInfos
                float boost = 0.0F;
                for (int si = 0; si < fragInfo.SubInfos.Count;)
                {
                    SubInfo subInfo = fragInfo.SubInfos[si];
                    IList<Toffs> toffsList = new List<Toffs>();
                    for (int ti = 0; ti < subInfo.TermsOffsets.Count;)
                    {
                        Toffs toffs = subInfo.TermsOffsets[ti];
                        if (toffs.StartOffset >= fieldEnd)
                        {
                            // We've gone past this value so its not worth iterating any more.
                            break;
                        }

                        bool startsAfterField = toffs.StartOffset >= fieldStart;
                        bool endsBeforeField = toffs.EndOffset < fieldEnd;
                        if (startsAfterField && endsBeforeField)
                        {
                            // The Toff is entirely within this value.
                            toffsList.Add(toffs);
                            subInfo.TermsOffsets.RemoveAt(ti);
                        }
                        else if (startsAfterField)
                        {
                            /*
                            * The Toffs starts within this value but ends after this value
                            * so we clamp the returned Toffs to this value and leave the
                            * Toffs in the iterator for the next value of this field.
                            */
                            toffsList.Add(new Toffs(toffs.StartOffset, fieldEnd - 1));
                            ti++;
                        }
                        else if (endsBeforeField)
                        {
                            /*
                            * The Toffs starts before this value but ends in this value
                            * which means we're really continuing from where we left off
                            * above. Since we use the remainder of the offset we can remove
                            * it from the iterator.
                            */
                            toffsList.Add(new Toffs(fieldStart, toffs.EndOffset));
                            subInfo.TermsOffsets.RemoveAt(ti);
                        }
                        else
                        {
                            /*
                            * The Toffs spans the whole value so we clamp on both sides.
                            * This is basically a combination of both arms of the loop
                            * above.
                            */
                            toffsList.Add(new Toffs(fieldStart, fieldEnd - 1));
                            ti++;
                        }
                    }

                    if (!toffsList.IsEmpty())
                    {
                        subInfos.Add(new SubInfo(subInfo.Text, toffsList, subInfo.Seqnum, subInfo.Boost));
                        boost += subInfo.Boost;
                    }

                    if (subInfo.TermsOffsets.IsEmpty())
                    {
                        fragInfo.SubInfos.RemoveAt(si);
                    }
                    else
                    {
                        si++;
                    }
                }

                WeightedFragInfo weightedFragInfo = new WeightedFragInfo(fragStart, fragEnd, subInfos, boost);
                fieldNameToFragInfos.GetValueOrDefault(field.Name).Add(weightedFragInfo);
            }
        }

        IList<WeightedFragInfo> result = new List<WeightedFragInfo>();
        foreach (IList<WeightedFragInfo> weightedFragInfos in fieldNameToFragInfos.Values())
        {
            result.AddAll(weightedFragInfos);
        }

        result.Sort(Comparer<WeightedFragInfo>.Create((info1, info2) => info1.StartOffset - info2.StartOffset));

        return result;
    }

    public virtual char MultiValuedSeparator
    {
        get => multiValuedSeparator;
        set => multiValuedSeparator = value;
    }

    public virtual bool IsDiscreteMultiValueHighlighting
    {
        get => discreteMultiValueHighlighting;
        set => this.discreteMultiValueHighlighting = value;
    }

    protected virtual string GetPreTag(int num)
    {
        return GetPreTag(preTags, num);
    }

    protected virtual string GetPostTag(int num)
    {
        return GetPostTag(postTags, num);
    }

    protected virtual string GetPreTag(string[] preTags, int num)
    {
        int n = num % preTags.Length;
        return preTags[n];
    }

    protected virtual string GetPostTag(string[] postTags, int num)
    {
        int n = num % postTags.Length;
        return postTags[n];
    }
}
