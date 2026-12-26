using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search.UHighlight;

/// <summary>
/// A filtered LeafReader that only includes the terms that are also in a provided set of terms.
/// Certain methods may be unimplemented or cause large operations on the underlying reader and be
/// slow.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
internal sealed class TermVectorFilteredLeafReader : FilterLeafReader
{
    // NOTE: super ("in") is baseLeafReader
    private readonly Terms filterTerms;
    private readonly string fieldFilter;

    /// <summary>
    /// <para>
    /// Construct a FilterLeafReader based on the specified base reader.
    /// </para>
    /// <para>
    /// Note that base reader is closed if this FilterLeafReader is closed.
    /// </para>
    /// </summary>
    /// <param name="baseLeafReader">full/original reader.</param>
    /// <param name="filterTerms">set of terms to filter by -- probably from a TermVector or MemoryIndex.</param>
    /// <param name="fieldFilter">the field to do this on</param>
    internal TermVectorFilteredLeafReader(LeafReader baseLeafReader, Terms filterTerms, string fieldFilter) : base(baseLeafReader)
    {
        this.filterTerms = filterTerms;
        this.fieldFilter = fieldFilter;
    }

    public override Terms GetTerms(string field)
    {
        if (!field.Equals(fieldFilter))
        {
            return base.GetTerms(field); // proceed like normal for fields we're not interested in
        }

        Terms terms = @in.GetTerms(field);
        return terms == null ? null : new TermsFilteredTerms(terms, filterTerms);
    }

    private sealed class TermsFilteredTerms : FilterLeafReader.FilterTerms
    {
        // NOTE: super ("in") is the baseTerms
        private readonly Terms filterTerms;

        internal TermsFilteredTerms(Terms baseTerms, Terms filterTerms) : base(baseTerms)
        {
            this.filterTerms = filterTerms;
        }

        // TODO delegate size() ?

        // TODO delegate getMin, getMax to filterTerms
        public override TermsEnum GetIterator()
        {
            return new TermVectorFilteredTermsEnum(@in.GetIterator(), filterTerms.GetIterator());
        }

        public override TermsEnum Intersect(CompiledAutomaton compiled, BytesRef startTerm)
        {
            return new TermVectorFilteredTermsEnum(@in.GetIterator(), filterTerms.Intersect(compiled, startTerm));
        }
    }

    private sealed class TermVectorFilteredTermsEnum : FilterLeafReader.FilterTermsEnum
    {
        // NOTE: super ("in") is the filteredTermsEnum. This is different than wrappers above because we
        //    navigate the terms using the filter.

        // TODO: track the last term state from the term state method and do some potential
        // optimizations
        private readonly TermsEnum baseTermsEnum;

        internal TermVectorFilteredTermsEnum(TermsEnum baseTermsEnum, TermsEnum filteredTermsEnum) : base(filteredTermsEnum)
        {
            this.baseTermsEnum = baseTermsEnum;
        }

        // TODO delegate docFreq & ttf (moveToCurrentTerm() then call on full?
        public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
        {
            MoveToCurrentTerm();
            return baseTermsEnum.GetPostings(reuse, flags);
        }

        internal void MoveToCurrentTerm()
        {
            BytesRef currentTerm = @in.Term; // from filteredTermsEnum
            bool termInBothTermsEnum = baseTermsEnum.SeekExact(currentTerm);

            if (!termInBothTermsEnum)
            {
                throw new InvalidOperationException("Term vector term '" + currentTerm.Utf8ToString() + "' does not appear in full index.");
            }
        }
    }

    public override ICacheHelper CoreCacheHelper => null;

    public override ICacheHelper ReaderCacheHelper => null;
}
