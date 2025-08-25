using Lucene.Analysis;
using Lucene.Document;
using static Lucene.Document.DateTools;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Processors;
using static Lucene.Queryparser.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.Queryparser.Flexible.Standard.Nodes;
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

namespace Lucene.Queryparser.Flexible.Standard.Processors;
public class TermRangeQueryNodeProcessor : QueryNodeProcessorImpl
{
    public TermRangeQueryNodeProcessor()
    {
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        if (node is TermRangeQueryNode)
        {
            TermRangeQueryNode termRangeNode = (TermRangeQueryNode)(node);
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

            CharSequence field = termRangeNode.GetField();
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

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        return node;
    }

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}