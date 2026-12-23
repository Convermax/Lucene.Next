using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.Docvalues;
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

namespace Lucene.Queries.Function.Valuesource;
public class EnumFieldSource : FieldCacheSource
{
    internal static readonly int DEFAULT_VALUE = -1;
    internal readonly Dictionary<int, string> enumIntToStringMap;
    internal readonly Dictionary<string, int> enumStringToIntMap;
    public EnumFieldSource(string field, Dictionary<int, string> enumIntToStringMap, Dictionary<string, int> enumStringToIntMap) : base(field)
    {
        this.enumIntToStringMap = enumIntToStringMap;
        this.enumStringToIntMap = enumStringToIntMap;
    }

    private static int? TryParseInt(string valueStr)
    {
        int? intValue = null;
        try
        {
            intValue = int.Parse(valueStr, CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is FormatException or OverflowException)
        {
        }

        return intValue;
    }

    private string IntValueToStringValue(int? intVal)
    {
        if (intVal == null)
        {
            return null;
        }

        string enumString = enumIntToStringMap.GetValueOrDefault(intVal.Value);
        if (enumString != null)
        {
            return enumString;
        }

        // can't find matching enum name - return DEFAULT_VALUE.toString()
        return DEFAULT_VALUE.ToString(CultureInfo.InvariantCulture);
    }

    private int? StringValueToIntValue(string stringVal)
    {
        if (stringVal == null)
        {
            return null;
        }

        int? intValue;
        int? enumInt = enumStringToIntMap.GetValueOrDefaultNullable(stringVal);
        if (enumInt != null)
            return enumInt.Value;
        // enum int not found for string
        intValue = TryParseInt(stringVal);
        if (intValue == null)
            intValue = DEFAULT_VALUE;
        string enumString = enumIntToStringMap.GetValueOrDefault(intValue.Value);
        if (enumString != null)
            return intValue.Value;
        return DEFAULT_VALUE;
    }

    public override string Description()
    {
        return "enum(" + field + ')';
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        NumericDocValues arr = DocValues.GetNumeric(readerContext.Reader(), field);
        return new AnonymousIntDocValues(this, this, arr);
    }

    private sealed class AnonymousValueSourceScorer : ValueSourceScorer
    {
        public override bool Matches(int doc)
        {
            if (!this.aclass.Exists(doc))
                return false;
            int val = this.aclass.IntVal(doc);
            return val >= ll && val <= uu;
        }

        private readonly int ll;
        private readonly int uu;
        private readonly AnonymousIntDocValues aclass;
        public AnonymousValueSourceScorer(Lucene.Index.LeafReaderContext readerContext, AnonymousIntDocValues aclass, int ll, int uu) : base(readerContext, aclass)
        {
            this.aclass = aclass;
            this.ll = ll;
            this.uu = uu;
        }
    }

    private sealed class AnonymousIntDocValues : IntDocValues
    {
        internal int lastDocID;
        public override int IntVal(int doc)
        {
            if (Exists(doc))
            {
                return (int)(arr.LongValue());
            }
            else
            {
                return 0;
            }
        }

        public override string StrVal(int doc)
        {
            int intValue = IntVal(doc);
            return this.pclass.IntValueToStringValue(intValue);
        }

        public override bool Exists(int doc)
        {
            if (doc < lastDocID)
            {
                throw new ArgumentException("docs were sent out-of-order: lastDocID=" + lastDocID + " vs docID=" + doc);
            }

            lastDocID = doc;
            int curDocID = arr.DocID();
            if (doc > curDocID)
            {
                curDocID = arr.Advance(doc);
            }

            return doc == curDocID;
        }

        public override ValueSourceScorer GetRangeScorer(LeafReaderContext readerContext, string lowerVal, string upperVal, bool includeLower, bool includeUpper)
        {
            int? lower = this.pclass.StringValueToIntValue(lowerVal);
            int? upper = this.pclass.StringValueToIntValue(upperVal);
            if (lower == null)
            {
                lower = int.MinValue;
            }
            else
            {
                if (!includeLower && lower < int.MaxValue)
                    lower++;
            }

            if (upper == null)
            {
                upper = int.MaxValue;
            }
            else
            {
                if (!includeUpper && upper > int.MinValue)
                    upper--;
            }

            int ll = lower.Value;
            int uu = upper.Value;
            return new AnonymousValueSourceScorer(readerContext, this, ll, uu);
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly EnumFieldSource pclass;
        private readonly NumericDocValues arr;
        public AnonymousIntDocValues(Lucene.Queries.Function.ValueSource vs, EnumFieldSource pclass, NumericDocValues arr) : base(vs)
        {
            this.pclass = pclass;
            this.arr = arr;
        }
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        if (!base.Equals(o))
            return false;
        EnumFieldSource that = (EnumFieldSource)(o);
        if (!Objects.Equals(enumIntToStringMap, that.enumIntToStringMap))
            return false;
        if (!Objects.Equals(enumStringToIntMap, that.enumStringToIntMap))
            return false;
        return true;
    }

    public override int GetHashCode()
    {
        int result = base.GetHashCode();
        result = 31 * result + Objects.Hash(enumIntToStringMap);
        result = 31 * result + Objects.Hash(enumStringToIntMap);
        return result;
    }
}