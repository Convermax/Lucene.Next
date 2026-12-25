using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Tests.Index;

public class AlcoholicMergePolicy : LogMergePolicy
{
    private readonly Random random;
    private readonly DateTime calendar;

    public AlcoholicMergePolicy(TimeZoneInfo timeZone, Random random)
    {
        var randomTime = new DateTime(TestUtil.NextLong(random, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks));
        this.calendar = TimeZoneInfo.ConvertTime(randomTime, TimeZoneInfo.Local, timeZone);
        this.random = random;
        maxMergeSize = TestUtil.NextInt(random, 1024 * 1024, int.MaxValue);
    }

    protected internal override long GetSize(SegmentCommitInfo info, IMergeContext mergeContext)
    {
        int hourOfDay = calendar.Hour;
        if (hourOfDay < 6 || hourOfDay > 20 || random.NextInt(23) == 5)
        {
            Drink[] values = Enum.GetValues<Drink>();
            // pick a random drink during the day
            return ((int)values[random.NextInt(values.Length)]) * info.SizeInBytes;
        }

        return info.SizeInBytes;
    }

    private enum Drink
    {
        Beer = 15,
        Wine = 17,
        Champagne = 21,
        WhiteRussian = 22,
        SingleMalt = 30
    }
}
