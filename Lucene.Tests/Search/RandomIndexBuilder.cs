using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Builds a random Lucene index whose doc counts bracket the thresholds that gate bulk-scorer
/// specializations: the 4096-doc windows of the doc-values skip index, {@code
/// DenseConjunctionBulkScorer} and {@code BooleanScorer}, and the 1/32 density cutoff.
/// </summary>
internal class RandomIndexBuilder
{
    internal static readonly int[] interestingDocCounts = InterestingDocCounts();

    private static int[] InterestingDocCounts()
    {
        int w = DenseConjunctionBulkScorer.WindowSize;
        // BooleanScorer's window and the DV skip-index interval (Lucene90DocValuesFormat, private)
        // are the same size today; if this trips, add their boundaries separately.
        if (Asserts.Enabled && !(BooleanScorer.Size == w))
            throw new InvalidOperationException(Convert.ToString(BooleanScorer.Size));
        return new int[] { 0, 1, w / 8, w / 4, w / 2 - 1, w / 2, w / 2 + 1, w - 1, w, w + 1, 2 * w, 2 * w + 1 };
    }

    private readonly Random random;

    /// <summary>
    /// CYCLIC spreads the whole value domain through every skipper block (mostly MAYBE); CLUSTERED
    /// gives blocks tight ranges (YES/NO, long runs); RANDOM sits in between.
    /// </summary>
    private enum ValueLayout
    {
        Cyclic, Clustered, Random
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

    internal virtual IList<FieldSpec> Build(Directory dir)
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
                Document doc = new Document();
                doc.Add(new StringField("id", Convert.ToString(i), Field.Store.No));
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
                    Document doc = new Document();
                    doc.Add(new StringField("id", Convert.ToString(id), Field.Store.No));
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
            return interestingDocCounts[random.NextInt(interestingDocCounts.Length)];
        }

        return TestUtil.NextInt(random, 1, interestingDocCounts[interestingDocCounts.Length - 1]);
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
        specs.Add(FieldSpec.Keyword("f_kw", FieldSpec.FieldKind.IndexedKeyword, MakeTerms("kw", lowCard)));
        specs.Add(FieldSpec.Keyword("f_dv_kw", FieldSpec.FieldKind.DvKeyword, MakeTerms("dv", lowCard)));
        specs.Add(FieldSpec.Numeric("f_dv_num", FieldSpec.FieldKind.DvNumeric, 0L, highCard - 1L));
        specs.Add(FieldSpec.Numeric("f_pt", FieldSpec.FieldKind.PointLong, 0L, highCard - 1L));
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
            ValueLayout.Cyclic => docId % n,
            ValueLayout.Clustered => (int)((long)docId * n / numDocs),
            ValueLayout.Random => random.NextInt(n),
            _ => throw new InvalidOperationException()
        };
    }

    private void AddFieldValue(Document doc, FieldSpec spec, int docId)
    {
        switch (spec.Kind)
        {
            case FieldSpec.FieldKind.IndexedKeyword:
                {
                    BytesRef term = spec.Terms[OrdinalFor(docId, spec.Terms.Count)];
                    doc.Add(new StringField(spec.Name, term.Utf8ToString(), Field.Store.No));
                }

                break;
            case FieldSpec.FieldKind.DvKeyword:
                {
                    BytesRef term = spec.Terms[OrdinalFor(docId, spec.Terms.Count)];
                    if (Present(dvKeywordMissingOneIn))
                    {
                        doc.Add(SortedSetDocValuesField.IndexedField(spec.Name, term));
                    }
                }

                break;
            case FieldSpec.FieldKind.DvNumeric:
                {
                    long val = spec.MinValue + OrdinalFor(docId, (int)(spec.MaxValue - spec.MinValue + 1));
                    if (Present(dvNumericMissingOneIn))
                    {
                        // POINT_LONG's DV field below stays plain, covering the no-skipper variant
                        doc.Add(SortedNumericDocValuesField.IndexedField(spec.Name, val));
                    }
                }

                break;
            case FieldSpec.FieldKind.PointLong:
                {
                    long val = spec.MinValue + OrdinalFor(docId, (int)(spec.MaxValue - spec.MinValue + 1));
                    doc.Add(new LongPoint(spec.Name + "_point", val));
                    doc.Add(new SortedNumericDocValuesField(spec.Name + "_dv", val));
                }

                break;
        }
    }
}
