using System.Text;
using Toffs = Lucene.Search.VectorHighlight.FieldPhraseList.WeightedPhraseInfo.Toffs;
using WeightedPhraseInfo = Lucene.Search.VectorHighlight.FieldPhraseList.WeightedPhraseInfo;

namespace Lucene.Search.VectorHighlight;

/// <summary>
/// FieldFragList has a list of "frag info" that is used by FragmentsBuilder class to create
/// fragments (snippets).
/// </summary>
public abstract class FieldFragList
{
    private IList<WeightedFragInfo> fragInfos = new List<WeightedFragInfo>();

    /// <summary>
    /// a constructor.
    /// </summary>
    /// <param name="fragCharSize">the length (number of chars) of a fragment</param>
    public FieldFragList(int fragCharSize)
    {
    }

    /// <summary>
    /// convert the list of WeightedPhraseInfo to WeightedFragInfo, then add it to the fragInfos
    /// </summary>
    /// <param name="startOffset">start offset of the fragment</param>
    /// <param name="endOffset">end offset of the fragment</param>
    /// <param name="phraseInfoList">list of WeightedPhraseInfo objects</param>
    public abstract void Add(int startOffset, int endOffset, IList<WeightedPhraseInfo> phraseInfoList);

    /// <summary>
    /// return the list of WeightedFragInfos.
    /// </summary>
    /// <returns>fragInfos.</returns>
    public virtual IList<WeightedFragInfo> FragInfos => fragInfos;

    /// <summary>
    /// List of term offsets + weight for a frag info
    /// </summary>
    public class WeightedFragInfo
    {
        private IList<SubInfo> subInfos;
        private float totalBoost;
        private int startOffset;
        private int endOffset;

        public WeightedFragInfo(int startOffset, int endOffset, IList<SubInfo> subInfos, float totalBoost)
        {
            this.startOffset = startOffset;
            this.endOffset = endOffset;
            this.totalBoost = totalBoost;
            this.subInfos = subInfos;
        }

        public virtual IList<SubInfo> SubInfos => subInfos;

        public virtual float TotalBoost => totalBoost;

        public virtual int StartOffset => startOffset;

        public virtual int EndOffset => endOffset;

        public override string ToString()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("subInfos=(");
            foreach (SubInfo si in subInfos)
                sb.Append(si.ToString());
            sb.Append(")/").Append(JavaText.Format(totalBoost)).Append('(').Append(startOffset).Append(',').Append(endOffset).Append(')');
            return sb.ToString();
        }

        /// <summary>
        /// Represents the list of term offsets for some text
        /// </summary>
        /// <param name="Text">unnecessary member, just exists for debugging purpose</param>
        /// <param name="TermsOffsets">usually termsOffsets.size() == 1, but if position-gap &gt; 1 and slop &gt; 0
        ///     then size() could be greater than 1</param>
        /// <param name="Boost">used for scoring split WeightedPhraseInfos.</param>
        public record SubInfo(string Text, IList<Toffs> TermsOffsets, int Seqnum, float Boost)
        {
            // Java's record compares the lists by what is in them
            public virtual bool Equals(SubInfo other) =>
                other != null && Text == other.Text && Objects.Equals(TermsOffsets, other.TermsOffsets) && Seqnum == other.Seqnum && Boost.Equals(other.Boost);

            public override int GetHashCode() => HashCode.Combine(Text, TermsOffsets.Count, Seqnum, Boost);

            public override string ToString()
            {
                StringBuilder sb = new StringBuilder();
                sb.Append(Text).Append('(');
                foreach (Toffs to in TermsOffsets)
                    sb.Append(to.ToString());
                sb.Append(')');
                return sb.ToString();
            }
        }
    }
}
