namespace Lucene.Analysis.Hunspell;

record Root<T>(T Word, int EntryId) : IComparable<Root<T>>
    where T : IComparable<T>
{
    public override string ToString()
    {
        return Word.ToString();
    }

    public virtual int CompareTo(Root<T> o)
    {
        return Comparator.NaturalOrder<T>().Compare(Word, o.Word);
    }
}
