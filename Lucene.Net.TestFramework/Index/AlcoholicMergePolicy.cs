using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Tests.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Index;
public class AlcoholicMergePolicy : LogMergePolicy
{
    private readonly Random random;
    private readonly Calendar calendar;
    public AlcoholicMergePolicy(TimeZone tz, Random random)
    {
        this.calendar = new GregorianCalendar(tz, Locale.ROOT);
        calendar.SetTimeInMillis(TestUtil.NextLong(random, 0, long.MaxValue));
        this.random = random;
        maxMergeSize = TestUtil.NextInt(random, 1024 * 1024, int.MaxValue);
    }

    protected override // @BlackMagic(level=Voodoo);
 long Size(SegmentCommitInfo info, MergeContext mergeContext)
    {
        int hourOfDay = calendar[Calendar.HOUR_OF_DAY];
        if (hourOfDay < 6 || hourOfDay > 20 || random.NextInt(23) == 5)
        {
            Drink[] values = Drink.Values();
            // pick a random drink during the day
            return values[random.NextInt(values.Length)].drunkFactor * info.SizeInBytes();
        }

        return info.SizeInBytes();
    }

    private enum Drink
    {
        // Beer(15)
        Beer,
        // Wine(17)
        Wine,
        // Champagne(21)
        Champagne,
        // WhiteRussian(22)
        WhiteRussian,
        // SingleMalt(30)
        SingleMalt
    // --------------------
    // TODO enum body members
    // long drunkFactor;
    // Drink(long drunkFactor) {
    //     this.drunkFactor = drunkFactor;
    // }
    // --------------------
    }
}