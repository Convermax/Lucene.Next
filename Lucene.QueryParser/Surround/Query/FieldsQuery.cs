using Lucene.Search;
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

namespace Lucene.Queryparser.Surround.Query;
public class FieldsQuery : SrndQuery
{
    /* mostly untested */
    private SrndQuery q;
    private IList<string> fieldNames;
    private readonly char fieldOp;
    private static readonly string OR_OPERATOR_NAME = "OR";
    public FieldsQuery(SrndQuery q, IList<string> fieldNames, char fieldOp)
    {
        this.q = q;
        this.fieldNames = fieldNames;
        this.fieldOp = fieldOp;
    }

    public FieldsQuery(SrndQuery q, string fieldName, char fieldOp)
    {
        this.q = q;
        fieldNames = new List<string>();
        fieldNames.Add(fieldName);
        this.fieldOp = fieldOp;
    }

    public override bool IsFieldsSubQueryAcceptable()
    {
        return false;
    }

    public virtual Lucene.Search.Query MakeLuceneQueryNoBoost(BasicQueryFactory qf)
    {
        if (fieldNames.Count == 1)
        {
            /* single field name: no new queries needed */
            return q.MakeLuceneQueryFieldNoBoost(fieldNames[0], qf);
        }
        else
        {
            /* OR query over the fields */
            IList<SrndQuery> queries = new List<SrndQuery>();
            IEnumerator<string> fni = GetFieldNames().GetEnumerator();
            SrndQuery qc;
            while (fni.MoveNext())
            {
                qc = q.Clone();
                queries.Add(new FieldsQuery(qc, fni.Current, fieldOp));
            }

            OrQuery oq = new OrQuery(queries, true, OR_OPERATOR_NAME);
            // System.out.println(getClass().toString() + ", fields expanded: " + oq.toString()); /* needs
            // testing */
            return oq.MakeLuceneQueryField(null, qf);
        }
    }

    public override Lucene.Search.Query MakeLuceneQueryFieldNoBoost(string fieldName, BasicQueryFactory qf)
    {
        return MakeLuceneQueryNoBoost(qf); /* use this.fieldNames instead of fieldName */
    }

    public virtual IList<string> GetFieldNames()
    {
        return fieldNames;
    }

    public virtual char GetFieldOperator()
    {
        return fieldOp;
    }

    public override string ToString()
    {
        StringBuilder r = new StringBuilder();
        r.Append("(");
        FieldNamesToString(r);
        r.Append(q.ToString());
        r.Append(")");
        return r.ToString();
    }

    protected virtual void FieldNamesToString(StringBuilder r)
    {
        IEnumerator<string> fni = GetFieldNames().GetEnumerator();
        while (fni.MoveNext())
        {
            r.Append(fni.Current);
            r.Append(GetFieldOperator());
        }
    }
}