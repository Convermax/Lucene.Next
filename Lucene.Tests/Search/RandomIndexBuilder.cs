using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Util;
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

namespace Lucene.Search;
/// <summary>
/// Builds a random Lucene index whose doc counts bracket the thresholds that gate bulk-scorer
/// specializations: the 4096-doc windows of the doc-values skip index, {@code
/// DenseConjunctionBulkScorer} and {@code BooleanScorer}, and the 1/32 density cutoff.
/// </summary>
internal class RandomIndexBuilder
{
    internal static readonly int[] INTERESTING_DOC_COUNTS = InterestingDocCounts();

    private static int[] InterestingDocCounts()
    {
        int w = DenseConjunctionBulkScorer.WINDOW_SIZE;
        // BooleanScorer's window and the DV skip-index interval (Lucene90DocValuesFormat, private)
        // are the same size today; if this trips, add their boundaries separately.
        if (Asserts.Enabled && !(BooleanScorer.SIZE == w))
            throw new InvalidOperationException(Convert.ToString(BooleanScorer.SIZE));
        return new int[] { 0, 1, w / 8, w / 4, w / 2 - 1, w / 2, w / 2 + 1, w - 1, w, w + 1, 2 * w, 2 * w + 1 };
    }

    private readonly Random random;

    /// <summary>
    /// CYCLIC spreads the whole value domain through every skipper block (mostly MAYBE); CLUSTERED
    /// gives blocks tight ranges (YES/NO, long runs); RANDOM sits in between.
    /// </summary>
    private enum ValueLayout
    {
        CYCLIC, CLUSTERED, RANDOM
    }

    internal RandomIndexBuilder(Random random)
    {
        this.random = random;
    }

    private ValueLayout layout;
    private int numDocs;
    // one missing value in N docs; 0 = fully populated (count==maxDoc shortcuts, YES blocks)
    private int dvKeywordMissingOneIn;
    private int dvNumericMissingOneIn;

    internal virtual IList<FieldSpec> Build(Lucene.Store.Directory dir)
    {
        numDocs = ChooseDocCount();
        layout = RandomPicks.RandomFrom(random, Enum.GetValues<ValueLayout>());
        dvKeywordMissingOneIn = PickMissingOneIn();
        dvNumericMissingOneIn = PickMissingOneIn();
        // cardinality 1 = constant field (all blocks YES)
        int lowCard = TestUtil.NextInt(random, 1, 7);
        int highCard = Math.Max(lowCard + 1, numDocs / 4);
        IList<FieldSpec> specs = BuildSpecs(lowCard, highCard);

        using (RandomIndexWriter w = new RandomIndexWriter(random, dir))
        {
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
                foreach (FieldSpec spec in specs)
                {
                    AddFieldValue(doc, spec, i);
                }

                w.AddDocument(doc);
            }

            if (random.NextBoolean() && numDocs > 1)
            {
                int toDelete = TestUtil.NextInt(random, 1, Math.Min(numDocs, 10));
                for (int i = 0; i < toDelete; i++)
                {
                    w.DeleteDocuments(new Term("id", Convert.ToString(random.NextInt(numDocs))));
                }
            }

            if (random.NextBoolean() && numDocs > 1)
            {
                // updates re-add docs at the end, decorrelating doc order from value patterns
                int toUpdate = TestUtil.NextInt(random, 1, Math.Min(numDocs, 10));
                for (int i = 0; i < toUpdate; i++)
                {
                    int id = random.NextInt(numDocs);
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new StringField("id", Convert.ToString(id), Field.Store.NO));
                    foreach (FieldSpec spec in specs)
                    {
                        AddFieldValue(doc, spec, id);
                    }

                    w.UpdateDocument(new Term("id", Convert.ToString(id)), doc);
                }
            }

            if (random.NextBoolean())
            {
                w.ForceMerge(1);
            }
        }

        return specs;
    }

    private int ChooseDocCount()
    {
        if (random.NextInt(3) == 0)
        {
            return INTERESTING_DOC_COUNTS[random.NextInt(INTERESTING_DOC_COUNTS.Length)];
        }

        return TestUtil.NextInt(random, 1, INTERESTING_DOC_COUNTS[INTERESTING_DOC_COUNTS.Length - 1]);
    }

    private int PickMissingOneIn()
    {
        return random.NextInt(3) switch
        {
            0 => 0, // present in every doc
            1 => 5, // occasional gaps
            _ => 2, // half missing
        };
    }

    private bool Present(int missingOneIn)
    {
        return missingOneIn == 0 || random.NextInt(missingOneIn) != 0;
    }

    private IList<FieldSpec> BuildSpecs(int lowCard, int highCard)
    {
        IList<FieldSpec> specs = new List<FieldSpec>();
        specs.Add(FieldSpec.Keyword("f_kw", FieldSpec.FieldKind.INDEXED_KEYWORD, MakeTerms("kw", lowCard)));
        specs.Add(FieldSpec.Keyword("f_dv_kw", FieldSpec.FieldKind.DV_KEYWORD, MakeTerms("dv", lowCard)));
        specs.Add(FieldSpec.Numeric("f_dv_num", FieldSpec.FieldKind.DV_NUMERIC, 0L, highCard - 1L));
        specs.Add(FieldSpec.Numeric("f_pt", FieldSpec.FieldKind.POINT_LONG, 0L, highCard - 1L));
        return specs;
    }

    private IList<BytesRef> MakeTerms(string prefix, int n)
    {
        IList<BytesRef> terms = new List<BytesRef>(n);
        for (int i = 0; i < n; i++)
        {
            terms.Add(new BytesRef(prefix + "_" + i));
        }

        return terms;
    }

    private int OrdinalFor(int docId, int n)
    {
        return layout switch
        {
            ValueLayout.CYCLIC => docId % n,
            ValueLayout.CLUSTERED => (int)((long)docId * n / numDocs),
            ValueLayout.RANDOM => random.NextInt(n),
            _ => throw new InvalidOperationException()
        };
    }

    private void AddFieldValue(Lucene.Document.Document doc, FieldSpec spec, int docId)
    {
        switch (spec.kind)
        {
            case FieldSpec.FieldKind.INDEXED_KEYWORD:
                {
                    BytesRef term = spec.terms[OrdinalFor(docId, spec.terms.Count)];
                    doc.Add(new StringField(spec.name, term.Utf8ToString(), Field.Store.NO));
                }

                break;
            case FieldSpec.FieldKind.DV_KEYWORD:
                {
                    BytesRef term = spec.terms[OrdinalFor(docId, spec.terms.Count)];
                    if (Present(dvKeywordMissingOneIn))
                    {
                        doc.Add(SortedSetDocValuesField.IndexedField(spec.name, term));
                    }
                }

                break;
            case FieldSpec.FieldKind.DV_NUMERIC:
                {
                    long val = spec.minValue + OrdinalFor(docId, (int)(spec.maxValue - spec.minValue + 1));
                    if (Present(dvNumericMissingOneIn))
                    {
                        // POINT_LONG's DV field below stays plain, covering the no-skipper variant
                        doc.Add(SortedNumericDocValuesField.IndexedField(spec.name, val));
                    }
                }

                break;
            case FieldSpec.FieldKind.POINT_LONG:
                {
                    long val = spec.minValue + OrdinalFor(docId, (int)(spec.maxValue - spec.minValue + 1));
                    doc.Add(new LongPoint(spec.name + "_point", val));
                    doc.Add(new SortedNumericDocValuesField(spec.name + "_dv", val));
                }

                break;
        }
    }
}
