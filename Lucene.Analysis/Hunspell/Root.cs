using J2N;

namespace Lucene.Analysis.Hunspell;

record Root<T>(T word, int entryId) : IComparable<Root<T>>
    where T : IComparable<T>
{
    public override string ToString()
    {
        return word.ToString();
    }

    public virtual int CompareTo(Root<T> o)
    {
        return Comparator.NaturalOrder<T>().Compare(word, o.word);
    }
}
