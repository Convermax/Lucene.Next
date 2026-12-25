using Lucene.Analysis;
using Lucene.Documents;
using static Lucene.Documents.DateTools;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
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

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processors process <see cref="TermRangeQueryNode"/>s. It reads the lower and upper bounds value
/// from the <see cref="TermRangeQueryNode"/> object and try to parse their values using a <c>DateFormat</c>. If the values cannot be parsed to a date value, it will only create the <see cref="TermRangeQueryNode"/> using the non-parsed values. <br/>
/// <br/>
/// If a <c>ConfigurationKeys.LOCALE</c> is defined in the <see cref="QueryConfigHandler"/> it will be
/// used to parse the date, otherwise <c>Locale.GetDefault()</c> will be used. <br/>
/// <br/>
/// If a <c>ConfigurationKeys.DATE_RESOLUTION</c> is defined and the <see cref="Resolution"/> is not
/// <c>null</c> it will also be used to parse the date value.
/// </summary>
/// <remarks>
/// <para>See <c>ConfigurationKeys.DATE_RESOLUTION</c></para>
/// <para>See <c>ConfigurationKeys.LOCALE</c></para>
/// </remarks>
/// <seealso cref="TermRangeQueryNode"/>
public class TermRangeQueryNodeProcessor : QueryNodeProcessorImpl
{
    public TermRangeQueryNodeProcessor()
    {
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is TermRangeQueryNode termRangeNode)
        {
            FieldQueryNode upper = termRangeNode.GetUpperBound();
            FieldQueryNode lower = termRangeNode.GetLowerBound();
            DateTools.Resolution dateRes = null;
            bool inclusive = false;
            Locale locale = GetQueryConfigHandler()[ConfigurationKeys.LOCALE];
            if (locale == null)
            {
                locale = Locale.GetDefault();
            }

            TimeZone timeZone = GetQueryConfigHandler()[ConfigurationKeys.TIMEZONE];
            if (timeZone == null)
            {
                timeZone = TimeZone.GetDefault();
            }

            ICharSequence field = termRangeNode.GetField();
            string fieldStr = null;
            if (field != null)
            {
                fieldStr = field.ToString();
            }

            FieldConfig fieldConfig = GetQueryConfigHandler().GetFieldConfig(fieldStr);
            if (fieldConfig != null)
            {
                dateRes = fieldConfig[ConfigurationKeys.DATE_RESOLUTION];
            }

            if (termRangeNode.IsUpperInclusive())
            {
                inclusive = true;
            }

            string part1 = lower.GetTextAsString();
            string part2 = upper.GetTextAsString();
            try
            {
                DateFormat df = DateFormat.GetDateInstance(DateFormat.SHORT, locale);
                df.SetLenient(true);
                if (part1.Length() > 0)
                {
                    Date d1 = df.Parse(part1);
                    part1 = DateTools.DateToString(d1, dateRes);
                    lower.SetText(part1);
                }

                if (part2.Length() > 0)
                {
                    Date d2 = df.Parse(part2);
                    if (inclusive)
                    {
                        // The user can only specify the date, not the time, so make sure
                        // the time is set to the latest possible time of that date to
                        // really
                        // include all documents:
                        Calendar cal = Calendar.GetInstance(timeZone, locale);
                        cal.SetTime(d2);
                        cal[Calendar.HOUR_OF_DAY] = 23;
                        cal[Calendar.MINUTE] = 59;
                        cal[Calendar.SECOND] = 59;
                        cal[Calendar.MILLISECOND] = 999;
                        d2 = cal.GetTime();
                    }

                    part2 = DateTools.DateToString(d2, dateRes);
                    upper.SetText(part2);
                }
            }
            catch (Exception e)
            {
                // not a date
                Analyzer analyzer = GetQueryConfigHandler()[ConfigurationKeys.ANALYZER];
                if (analyzer != null)
                {
                    // because we call utf8ToString, this will only work with the default
                    // TermToBytesRefAttribute
                    part1 = analyzer.Normalize(lower.GetFieldAsString(), part1).Utf8ToString();
                    part2 = analyzer.Normalize(lower.GetFieldAsString(), part2).Utf8ToString();
                    lower.SetText(part1);
                    upper.SetText(part2);
                }
            }
        }

        return node;
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
