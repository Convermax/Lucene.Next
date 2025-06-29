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
using CultureInfo = System.Globalization.CultureInfo;

namespace Lucene.Document;
public class TestDateTools : LuceneTestCase
{
    public virtual void TestStringToDate()
    {
        DateTime d = DateTools.StringToDate("2004");
        AssertEquals("2004-01-01 00:00:00:000", IsoFormat(d));
        d = DateTools.StringToDate("20040705");
        AssertEquals("2004-07-05 00:00:00:000", IsoFormat(d));
        d = DateTools.StringToDate("200407050910");
        AssertEquals("2004-07-05 09:10:00:000", IsoFormat(d));
        d = DateTools.StringToDate("20040705091055990");
        AssertEquals("2004-07-05 09:10:55:990", IsoFormat(d));
        ExpectThrows<ParseException>(typeof(ParseException), (() =>
        {
            // no date
            DateTools.StringToDate("97");
        }));
        ExpectThrows<ParseException>(typeof(ParseException), (() =>
        {
            // no date
            DateTools.StringToDate("200401011235009999");
        }));
        ExpectThrows<ParseException>(typeof(ParseException), (() =>
        {
            // no date
            DateTools.StringToDate("aaaa");
        }));
    }

    public virtual void TestStringtoTime()
    {
        long time = DateTools.StringToTime("197001010000");
        // we use default locale since LuceneTestCase randomizes it
        Calendar cal = new J2N.GregorianCalendar(CultureInfo.GetCultureInfo("GMT"), Locale.GetDefault());
        cal.Clear();
        cal.Set(1970, 0, 1, 0, 0, 0); // hour, minute, second
        cal[Calendar.MILLISECOND] = 0;
        AssertEquals(cal.GetTime().GetTime(), time);
        cal.Set(1980, 1, 2, 11, 5, 0); // hour, minute, second
        cal[Calendar.MILLISECOND] = 0;
        time = DateTools.StringToTime("198002021105");
        AssertEquals(cal.GetTime().GetTime(), time);
    }

    public virtual void TestDateAndTimetoString()
    {
        // we use default locale since LuceneTestCase randomizes it
        Calendar cal = new GregorianCalendar(CultureInfo.GetCultureInfo("GMT"), Locale.GetDefault());
        cal.Clear();
        cal.Set(2004, 1, 3, 22, 8, 56); // hour, minute, second
        cal[Calendar.MILLISECOND] = 333;
        string dateString;
        dateString = DateTools.DateToString(cal.GetTime(), DateTools.Resolution.YEAR);
        AssertEquals("2004", dateString);
        AssertEquals("2004-01-01 00:00:00:000", IsoFormat(DateTools.StringToDate(dateString)));
        dateString = DateTools.DateToString(cal.GetTime(), DateTools.Resolution.MONTH);
        AssertEquals("200402", dateString);
        AssertEquals("2004-02-01 00:00:00:000", IsoFormat(DateTools.StringToDate(dateString)));
        dateString = DateTools.DateToString(cal.GetTime(), DateTools.Resolution.DAY);
        AssertEquals("20040203", dateString);
        AssertEquals("2004-02-03 00:00:00:000", IsoFormat(DateTools.StringToDate(dateString)));
        dateString = DateTools.DateToString(cal.GetTime(), DateTools.Resolution.HOUR);
        AssertEquals("2004020322", dateString);
        AssertEquals("2004-02-03 22:00:00:000", IsoFormat(DateTools.StringToDate(dateString)));
        dateString = DateTools.DateToString(cal.GetTime(), DateTools.Resolution.MINUTE);
        AssertEquals("200402032208", dateString);
        AssertEquals("2004-02-03 22:08:00:000", IsoFormat(DateTools.StringToDate(dateString)));
        dateString = DateTools.DateToString(cal.GetTime(), DateTools.Resolution.SECOND);
        AssertEquals("20040203220856", dateString);
        AssertEquals("2004-02-03 22:08:56:000", IsoFormat(DateTools.StringToDate(dateString)));
        dateString = DateTools.DateToString(cal.GetTime(), DateTools.Resolution.MILLISECOND);
        AssertEquals("20040203220856333", dateString);
        AssertEquals("2004-02-03 22:08:56:333", IsoFormat(DateTools.StringToDate(dateString)));
        // date before 1970:
        cal.Set(1961, 2, 5, 23, 9, 51); // hour, minute, second
        cal[Calendar.MILLISECOND] = 444;
        dateString = DateTools.DateToString(cal.GetTime(), DateTools.Resolution.MILLISECOND);
        AssertEquals("19610305230951444", dateString);
        AssertEquals("1961-03-05 23:09:51:444", IsoFormat(DateTools.StringToDate(dateString)));
        dateString = DateTools.DateToString(cal.GetTime(), DateTools.Resolution.HOUR);
        AssertEquals("1961030523", dateString);
        AssertEquals("1961-03-05 23:00:00:000", IsoFormat(DateTools.StringToDate(dateString)));
        // timeToString:
        cal.Set(1970, 0, 1, 0, 0, 0); // hour, minute, second
        cal[Calendar.MILLISECOND] = 0;
        dateString = DateTools.TimeToString(cal.GetTime().GetTime(), DateTools.Resolution.MILLISECOND);
        AssertEquals("19700101000000000", dateString);
        cal.Set(1970, 0, 1, 1, 2, 3); // hour, minute, second
        cal[Calendar.MILLISECOND] = 0;
        dateString = DateTools.TimeToString(cal.GetTime().GetTime(), DateTools.Resolution.MILLISECOND);
        AssertEquals("19700101010203000", dateString);
    }

    public virtual void TestRound()
    {
        // we use default locale since LuceneTestCase randomizes it
        Calendar cal = new J2N.GregorianCalendar(CultureInfo.GetCultureInfo("GMT"), Locale.GetDefault());
        cal.Clear();
        cal.Set(2004, 1, 3, 22, 8, 56); // hour, minute, second
        cal[Calendar.MILLISECOND] = 333;
        DateTime date = cal.GetTime();
        AssertEquals("2004-02-03 22:08:56:333", IsoFormat(date));
        DateTime dateYear = DateTools.Round(date, DateTools.Resolution.YEAR);
        AssertEquals("2004-01-01 00:00:00:000", IsoFormat(dateYear));
        DateTime dateMonth = DateTools.Round(date, DateTools.Resolution.MONTH);
        AssertEquals("2004-02-01 00:00:00:000", IsoFormat(dateMonth));
        DateTime dateDay = DateTools.Round(date, DateTools.Resolution.DAY);
        AssertEquals("2004-02-03 00:00:00:000", IsoFormat(dateDay));
        DateTime dateHour = DateTools.Round(date, DateTools.Resolution.HOUR);
        AssertEquals("2004-02-03 22:00:00:000", IsoFormat(dateHour));
        DateTime dateMinute = DateTools.Round(date, DateTools.Resolution.MINUTE);
        AssertEquals("2004-02-03 22:08:00:000", IsoFormat(dateMinute));
        DateTime dateSecond = DateTools.Round(date, DateTools.Resolution.SECOND);
        AssertEquals("2004-02-03 22:08:56:000", IsoFormat(dateSecond));
        DateTime dateMillisecond = DateTools.Round(date, DateTools.Resolution.MILLISECOND);
        AssertEquals("2004-02-03 22:08:56:333", IsoFormat(dateMillisecond));
        // long parameter:
        long dateYearLong = DateTools.Round(date.GetTime(), DateTools.Resolution.YEAR);
        AssertEquals("2004-01-01 00:00:00:000", IsoFormat(dateYearLong.AsMsDateTime()));
        long dateMillisecondLong = DateTools.Round(date.GetTime(), DateTools.Resolution.MILLISECOND);
        AssertEquals("2004-02-03 22:08:56:333", IsoFormat(dateMillisecondLong.AsMsDateTime()));
    }

    private string IsoFormat(DateTime date)
    {
        SimpleDateFormat sdf = new SimpleDateFormat("yyyy-MM-dd HH:mm:ss:fff", Locale.ROOT);
        sdf.SetTimeZone(DateTools.GMT);
        return sdf.Format(date);
    }

    public virtual void TestDateToolsUTC()
    {
        // Sun, 30 Oct 2005 00:00:00 +0000 -- the last second of 2005's DST in Europe/London
        long time = 1130630400;
        try
        {
            CultureInfo.CurrentCulture = (CultureInfo.GetCultureInfo("en-GB"));
            string d1 = DateTools.DateToString((time * 1000).AsMsDateTime(), DateTools.Resolution.MINUTE);
            string d2 = DateTools.DateToString(((time + 3600) * 1000).AsMsDateTime(), DateTools.Resolution.MINUTE);
            AssertFalse("different times", d1.Equals(d2));
            AssertEquals("midnight", DateTools.StringToTime(d1), time * 1000);
            AssertEquals("later", DateTools.StringToTime(d2), (time + 3600) * 1000);
        }
        finally
        {
            CultureInfo.CurrentCulture = (CultureInfo.InstalledUICulture);
        }
    }
}