using System.Globalization;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
using Calendar = Lucene.Support.Calendar;

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processors process <see cref="TermRangeQueryNode"/>s. It reads the lower and upper bounds value
/// from the <see cref="TermRangeQueryNode"/> object and try to parse their values using a <see cref="DateFormat"/>. If the values cannot be parsed to a date value, it will only create the <see cref="TermRangeQueryNode"/> using the non-parsed values. <br/>
/// <br/>
/// If a <c>ConfigurationKeys.Locale</c> is defined in the <see cref="QueryConfigHandler"/> it will be
/// used to parse the date, otherwise <see cref="CultureInfo.CurrentCulture"/> will be used. <br/>
/// <br/>
/// If a <c>ConfigurationKeys.DateResolution</c> is defined and the <see cref="DateTools.Resolution"/> is not
/// <c>null</c> it will also be used to parse the date value.
/// </summary>
/// <remarks>
/// <para>See <c>ConfigurationKeys.DateResolution</c></para>
/// <para>See <c>ConfigurationKeys.Locale</c></para>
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
            FieldQueryNode upper = termRangeNode.UpperBound;
            FieldQueryNode lower = termRangeNode.LowerBound;
            DateTools.Resolution? dateRes = null;
            bool inclusive = false;
            CultureInfo locale = QueryConfigHandler.Get(ConfigurationKeys.Locale);
            if (locale == null)
            {
                locale = CultureInfo.CurrentCulture;
            }

            TimeZoneInfo timeZone = QueryConfigHandler.Get(ConfigurationKeys.Timezone);
            if (timeZone == null)
            {
                timeZone = TimeZoneInfo.Local;
            }

            string fieldStr = termRangeNode.Field;

            FieldConfig fieldConfig = QueryConfigHandler.GetFieldConfig(fieldStr);
            if (fieldConfig != null)
            {
                dateRes = fieldConfig.Get(ConfigurationKeys.DateResolution);
            }

            if (termRangeNode.IsUpperInclusive)
            {
                inclusive = true;
            }

            string part1 = lower.TextAsString;
            string part2 = upper.TextAsString;
            try
            {
                DateFormat df = DateFormat.GetDateInstance(DateFormat.Short, locale);
                df.SetLenient(true);
                if (part1.Length > 0)
                {
                    if (df.TryParse(part1, out DateTime d1) == false)
                    {
                        SetNormalized();
                        return node;
                    }

                    part1 = DateTools.DateToString(d1, dateRes);
                    lower.Text = part1;
                }

                if (part2.Length > 0)
                {
                    if (df.TryParse(part2, out DateTime d2) == false)
                    {
                        SetNormalized();
                        return node;
                    }

                    if (inclusive)
                    {
                        // The user can only specify the date, not the time, so make sure
                        // the time is set to the latest possible time of that date to
                        // really
                        // include all documents:
                        Calendar cal = Calendar.GetInstance(timeZone, locale);
                        cal.Time = d2;
                        cal[Calendar.HourOfDay] = 23;
                        cal[Calendar.Minute] = 59;
                        cal[Calendar.Second] = 59;
                        cal[Calendar.Millisecond] = 999;
                        d2 = cal.Time;
                    }

                    part2 = DateTools.DateToString(d2, dateRes);
                    upper.Text = part2;
                }
            }
            catch (Exception)
            {
                SetNormalized();
            }

            // not a date
            void SetNormalized()
            {
                Analyzer analyzer = QueryConfigHandler.Get(ConfigurationKeys.Analyzer);
                if (analyzer != null)
                {
                    // because we call utf8ToString, this will only work with the default
                    // TermToBytesRefAttribute
                    part1 = analyzer.Normalize(lower.FieldAsString, part1).Utf8ToString();
                    part2 = analyzer.Normalize(lower.FieldAsString, part2).Utf8ToString();
                    lower.Text = part1;
                    upper.Text = part2;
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
