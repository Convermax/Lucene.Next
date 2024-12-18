using Lucene.Index;
using Lucene.Tests.Util;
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
using System.Globalization;

namespace Lucene.Tests.Index;
public class AlcoholicMergePolicy : LogMergePolicy
{
    private readonly Random random;
    private readonly DateTime calendar;

    public AlcoholicMergePolicy(TimeZoneInfo timeZone, Random random)
    {
        // LUCENENET NOTE: All we care about here is that we have a random distribution of "Hour", picking any valid
        // date at random achives this. We have no actual need to create a Calendar object in .NET.
        var randomTime = new DateTime(TestUtil.NextLong(random, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks));
        this.calendar = TimeZoneInfo.ConvertTime(randomTime, TimeZoneInfo.Local, timeZone);
        this.random = random;
        maxMergeSize = TestUtil.NextInt(random, 1024 * 1024, int.MaxValue);
    }


    public override // @BlackMagic(level=Voodoo);
 long Size(SegmentCommitInfo info, MergeContext mergeContext)
    {
        int hourOfDay = calendar.Hour;
        if (hourOfDay < 6 || hourOfDay > 20 || random.NextInt(23) == 5)
        {
            Drink[] values = Enum.GetValues<Drink>();
            // pick a random drink during the day
            return ((int)values[random.NextInt(values.Length)]) * info.SizeInBytes();
        }

        return info.SizeInBytes();
    }

    private enum Drink
    {
        // Beer(15)
        Beer = 15,
        // Wine(17)
        Wine = 17,
        // Champagne(21)
        Champagne = 21,
        // WhiteRussian(22)
        WhiteRussian = 22,
        // SingleMalt(30)
        SingleMalt = 30
    // --------------------
    // TODO enum body members
    // long drunkFactor;
    // Drink(long drunkFactor) {
    //     this.drunkFactor = drunkFactor;
    // }
    // --------------------
    }
}