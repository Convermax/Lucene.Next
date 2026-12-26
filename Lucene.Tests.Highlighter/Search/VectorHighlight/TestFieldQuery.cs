using Lucene.Index;
using Lucene.Util;
using QueryPhraseMap = Lucene.Search.VectorHighlight.FieldQuery.QueryPhraseMap;
using TermInfo = Lucene.Search.VectorHighlight.FieldTermStack.TermInfo;

namespace Lucene.Search.VectorHighlight;

public class TestFieldQuery : AbstractTestCase
{
    private float boost;

    /// <summary>
    /// Set boost to a random value each time it is called.
    /// </summary>
    private void InitBoost()
    {
        boost = Usually() ? 1F : Random().NextFloat() * 10000;
    }

    public virtual void TestFlattenBoolean()
    {
        InitBoost();
        BooleanQuery.Builder booleanQueryB = new BooleanQuery.Builder();
        booleanQueryB.Add(Tq("A"), Occur.Must);
        booleanQueryB.Add(Tq("B"), Occur.Must);
        booleanQueryB.Add(Tq("C"), Occur.Should);

        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(Tq("D"), Occur.Must);
        innerQuery.Add(Tq("E"), Occur.Must);
        booleanQueryB.Add(innerQuery.Build(), Occur.MustNot);

        Query booleanQuery = booleanQueryB.Build();
        booleanQuery = new BoostQuery(booleanQuery, boost);

        FieldQuery fq = new FieldQuery(booleanQuery, true, true);
        HashSet<Query> flatQueries = new HashSet<Query>();
        fq.Flatten(booleanQuery, searcher, flatQueries, 1F);
        AssertCollectionQueries(flatQueries, Tq(boost, "A"), Tq(boost, "B"), Tq(boost, "C"));
    }

    public virtual void TestFlattenDisjunctionMaxQuery()
    {
        InitBoost();
        Query query = Dmq(Tq("A"), Tq("B"), PqF("C", "D"));
        query = new BoostQuery(query, boost);
        FieldQuery fq = new FieldQuery(query, true, true);
        HashSet<Query> flatQueries = new HashSet<Query>();
        fq.Flatten(query, searcher, flatQueries, 1F);
        AssertCollectionQueries(flatQueries, Tq(boost, "A"), Tq(boost, "B"), PqF(boost, "C", "D"));
    }

    public virtual void TestFlattenTermAndPhrase()
    {
        InitBoost();
        BooleanQuery.Builder booleanQueryB = new BooleanQuery.Builder();
        booleanQueryB.Add(Tq("A"), Occur.Must);
        booleanQueryB.Add(PqF("B", "C"), Occur.Must);
        Query booleanQuery = booleanQueryB.Build();
        booleanQuery = new BoostQuery(booleanQuery, boost);

        FieldQuery fq = new FieldQuery(booleanQuery, true, true);
        HashSet<Query> flatQueries = new HashSet<Query>();
        fq.Flatten(booleanQuery, searcher, flatQueries, 1F);
        AssertCollectionQueries(flatQueries, Tq(boost, "A"), PqF(boost, "B", "C"));
    }

    public virtual void TestFlattenTermAndPhrase2gram()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(F, "AA")), Occur.Must);
        query.Add(ToPhraseQuery(Analyze("BCD", F, analyzerB), F), Occur.Must);
        query.Add(ToPhraseQuery(Analyze("EFGH", F, analyzerB), F), Occur.Should);

        FieldQuery fq = new FieldQuery(query.Build(), true, true);
        HashSet<Query> flatQueries = new HashSet<Query>();
        fq.Flatten(query.Build(), searcher, flatQueries, 1F);
        AssertCollectionQueries(flatQueries, Tq("AA"), PqF("BC", "CD"), PqF("EF", "FG", "GH"));
    }

    public virtual void TestFlatten1TermPhrase()
    {
        Query query = PqF("A");
        FieldQuery fq = new FieldQuery(query, true, true);
        HashSet<Query> flatQueries = new HashSet<Query>();
        fq.Flatten(query, searcher, flatQueries, 1F);
        AssertCollectionQueries(flatQueries, Tq("A"));
    }

    public virtual void TestExpand()
    {
        Query dummy = PqF("DUMMY");
        FieldQuery fq = new FieldQuery(dummy, true, true);

        // "a b","b c" => "a b","b c","a b c"
        HashSet<Query> flatQueries = new HashSet<Query>();
        flatQueries.Add(PqF("a", "b"));
        flatQueries.Add(PqF("b", "c"));
        AssertCollectionQueries(fq.Expand(flatQueries), PqF("a", "b"), PqF("b", "c"), PqF("a", "b", "c"));

        // "a b","b c d" => "a b","b c d","a b c d"
        flatQueries = new HashSet<Query>();
        flatQueries.Add(PqF("a", "b"));
        flatQueries.Add(PqF("b", "c", "d"));
        AssertCollectionQueries(fq.Expand(flatQueries), PqF("a", "b"), PqF("b", "c", "d"), PqF("a", "b", "c", "d"));

        // "a b c","b c d" => "a b c","b c d","a b c d"
        flatQueries = new HashSet<Query>();
        flatQueries.Add(PqF("a", "b", "c"));
        flatQueries.Add(PqF("b", "c", "d"));
        AssertCollectionQueries(fq.Expand(flatQueries), PqF("a", "b", "c"), PqF("b", "c", "d"), PqF("a", "b", "c", "d"));

        // "a b c","c d e" => "a b c","c d e","a b c d e"
        flatQueries = new HashSet<Query>();
        flatQueries.Add(PqF("a", "b", "c"));
        flatQueries.Add(PqF("c", "d", "e"));
        AssertCollectionQueries(fq.Expand(flatQueries), PqF("a", "b", "c"), PqF("c", "d", "e"), PqF("a", "b", "c", "d", "e"));

        // "a b c d","b c" => "a b c d","b c"
        flatQueries = new HashSet<Query>();
        flatQueries.Add(PqF("a", "b", "c", "d"));
        flatQueries.Add(PqF("b", "c"));
        AssertCollectionQueries(fq.Expand(flatQueries), PqF("a", "b", "c", "d"), PqF("b", "c"));

        // "a b b","b c" => "a b b","b c","a b b c"
        flatQueries = new HashSet<Query>();
        flatQueries.Add(PqF("a", "b", "b"));
        flatQueries.Add(PqF("b", "c"));
        AssertCollectionQueries(fq.Expand(flatQueries), PqF("a", "b", "b"), PqF("b", "c"), PqF("a", "b", "b", "c"));

        // "a b","b a" => "a b","b a","a b a", "b a b"
        flatQueries = new HashSet<Query>();
        flatQueries.Add(PqF("a", "b"));
        flatQueries.Add(PqF("b", "a"));
        AssertCollectionQueries(fq.Expand(flatQueries), PqF("a", "b"), PqF("b", "a"), PqF("a", "b", "a"), PqF("b", "a", "b"));

        // "a b","a b c" => "a b","a b c"
        flatQueries = new HashSet<Query>();
        flatQueries.Add(PqF("a", "b"));
        flatQueries.Add(PqF("a", "b", "c"));
        AssertCollectionQueries(fq.Expand(flatQueries), PqF("a", "b"), PqF("a", "b", "c"));
    }

    public virtual void TestNoExpand()
    {
        Query dummy = PqF("DUMMY");
        FieldQuery fq = new FieldQuery(dummy, true, true);

        // "a b","c d" => "a b","c d"
        HashSet<Query> flatQueries = new HashSet<Query>();
        flatQueries.Add(PqF("a", "b"));
        flatQueries.Add(PqF("c", "d"));
        AssertCollectionQueries(fq.Expand(flatQueries), PqF("a", "b"), PqF("c", "d"));

        // "a","a b" => "a", "a b"
        flatQueries = new HashSet<Query>();
        flatQueries.Add(Tq("a"));
        flatQueries.Add(PqF("a", "b"));
        AssertCollectionQueries(fq.Expand(flatQueries), Tq("a"), PqF("a", "b"));

        // "a b","b" => "a b", "b"
        flatQueries = new HashSet<Query>();
        flatQueries.Add(PqF("a", "b"));
        flatQueries.Add(Tq("b"));
        AssertCollectionQueries(fq.Expand(flatQueries), PqF("a", "b"), Tq("b"));

        // "a b c","b c" => "a b c","b c"
        flatQueries = new HashSet<Query>();
        flatQueries.Add(PqF("a", "b", "c"));
        flatQueries.Add(PqF("b", "c"));
        AssertCollectionQueries(fq.Expand(flatQueries), PqF("a", "b", "c"), PqF("b", "c"));

        // "a b","a b c" => "a b","a b c"
        flatQueries = new HashSet<Query>();
        flatQueries.Add(PqF("a", "b"));
        flatQueries.Add(PqF("a", "b", "c"));
        AssertCollectionQueries(fq.Expand(flatQueries), PqF("a", "b"), PqF("a", "b", "c"));

        // "a b c","b d e" => "a b c","b d e"
        flatQueries = new HashSet<Query>();
        flatQueries.Add(PqF("a", "b", "c"));
        flatQueries.Add(PqF("b", "d", "e"));
        AssertCollectionQueries(fq.Expand(flatQueries), PqF("a", "b", "c"), PqF("b", "d", "e"));
    }

    public virtual void TestExpandNotFieldMatch()
    {
        Query dummy = PqF("DUMMY");
        FieldQuery fq = new FieldQuery(dummy, true, false);

        // f1:"a b",f2:"b c" => f1:"a b",f2:"b c",f1:"a b c"
        HashSet<Query> flatQueries = new HashSet<Query>();
        flatQueries.Add(Pq(F1, "a", "b"));
        flatQueries.Add(Pq(F2, "b", "c"));
        AssertCollectionQueries(fq.Expand(flatQueries), Pq(F1, "a", "b"), Pq(F2, "b", "c"), Pq(F1, "a", "b", "c"));
    }

    public virtual void TestGetFieldTermMap()
    {
        Query query = Tq("a");
        FieldQuery fq = new FieldQuery(query, true, true);

        QueryPhraseMap pqm = fq.GetFieldTermMap(F, "a");
        AssertNotNull(pqm);
        AssertTrue(pqm.IsTerminal);

        pqm = fq.GetFieldTermMap(F, "b");
        AssertNull(pqm);

        pqm = fq.GetFieldTermMap(F1, "a");
        AssertNull(pqm);
    }

    public virtual void TestGetRootMap()
    {
        Query dummy = PqF("DUMMY");
        FieldQuery fq = new FieldQuery(dummy, true, true);

        QueryPhraseMap rootMap1 = fq.GetRootMap(Tq("a"));
        QueryPhraseMap rootMap2 = fq.GetRootMap(Tq("a"));
        AssertTrue(rootMap1 == rootMap2);
        QueryPhraseMap rootMap3 = fq.GetRootMap(Tq("b"));
        AssertTrue(rootMap1 == rootMap3);
        QueryPhraseMap rootMap4 = fq.GetRootMap(Tq(F1, "b"));
        AssertFalse(rootMap4 == rootMap3);
    }

    public virtual void TestGetRootMapNotFieldMatch()
    {
        Query dummy = PqF("DUMMY");
        FieldQuery fq = new FieldQuery(dummy, true, false);

        QueryPhraseMap rootMap1 = fq.GetRootMap(Tq("a"));
        QueryPhraseMap rootMap2 = fq.GetRootMap(Tq("a"));
        AssertTrue(rootMap1 == rootMap2);
        QueryPhraseMap rootMap3 = fq.GetRootMap(Tq("b"));
        AssertTrue(rootMap1 == rootMap3);
        QueryPhraseMap rootMap4 = fq.GetRootMap(Tq(F1, "b"));
        AssertTrue(rootMap4 == rootMap3);
    }

    public virtual void TestGetTermSet()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(F, "A")), Occur.Must);
        query.Add(new TermQuery(new Term(F, "B")), Occur.Must);
        query.Add(new TermQuery(new Term("x", "C")), Occur.Should);

        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(F, "D")), Occur.Must);
        innerQuery.Add(new TermQuery(new Term(F, "E")), Occur.Must);
        query.Add(innerQuery.Build(), Occur.MustNot);

        FieldQuery fq = new FieldQuery(query.Build(), true, true);
        AssertEquals(2, fq.termSetMap.Count);
        HashSet<string> termSet = fq.GetTermSet(F);
        AssertEquals(2, termSet.Count);
        AssertTrue(termSet.Contains("A"));
        AssertTrue(termSet.Contains("B"));
        termSet = fq.GetTermSet("x");
        AssertEquals(1, termSet.Count);
        AssertTrue(termSet.Contains("C"));
        termSet = fq.GetTermSet("y");
        AssertNull(termSet);
    }

    public virtual void TestQueryPhraseMap1Term()
    {
        Query query = Tq("a");

        // phraseHighlight = true, fieldMatch = true
        FieldQuery fq = new FieldQuery(query, true, true);
        FieldQuery.NullableKeyMap<QueryPhraseMap> map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(null));
        AssertNotNull(map.GetValueOrDefault(F));
        QueryPhraseMap qpm = map.GetValueOrDefault(F);
        AssertEquals(1, qpm.subMap.Count);
        AssertTrue(qpm.subMap.GetValueOrDefault("a") != null);
        AssertTrue(qpm.subMap.GetValueOrDefault("a").terminal);
        AssertEquals(1F, qpm.subMap.GetValueOrDefault("a").boost, 0);

        // phraseHighlight = true, fieldMatch = false
        fq = new FieldQuery(query, true, false);
        map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(F));
        AssertNotNull(map.GetValueOrDefault(null));
        qpm = map.GetValueOrDefault(null);
        AssertEquals(1, qpm.subMap.Count);
        AssertTrue(qpm.subMap.GetValueOrDefault("a") != null);
        AssertTrue(qpm.subMap.GetValueOrDefault("a").terminal);
        AssertEquals(1F, qpm.subMap.GetValueOrDefault("a").boost, 0);

        // phraseHighlight = false, fieldMatch = true
        fq = new FieldQuery(query, false, true);
        map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(null));
        AssertNotNull(map.GetValueOrDefault(F));
        qpm = map.GetValueOrDefault(F);
        AssertEquals(1, qpm.subMap.Count);
        AssertTrue(qpm.subMap.GetValueOrDefault("a") != null);
        AssertTrue(qpm.subMap.GetValueOrDefault("a").terminal);
        AssertEquals(1F, qpm.subMap.GetValueOrDefault("a").boost, 0);

        // phraseHighlight = false, fieldMatch = false
        fq = new FieldQuery(query, false, false);
        map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(F));
        AssertNotNull(map.GetValueOrDefault(null));
        qpm = map.GetValueOrDefault(null);
        AssertEquals(1, qpm.subMap.Count);
        AssertTrue(qpm.subMap.GetValueOrDefault("a") != null);
        AssertTrue(qpm.subMap.GetValueOrDefault("a").terminal);
        AssertEquals(1F, qpm.subMap.GetValueOrDefault("a").boost, 0);

        // boost != 1
        query = Tq(2, "a");
        fq = new FieldQuery(query, true, true);
        map = fq.rootMaps;
        qpm = map.GetValueOrDefault(F);
        AssertEquals(2F, qpm.subMap.GetValueOrDefault("a").boost, 0);
    }

    public virtual void TestQueryPhraseMap1Phrase()
    {
        Query query = PqF("a", "b");

        // phraseHighlight = true, fieldMatch = true
        FieldQuery fq = new FieldQuery(query, true, true);
        FieldQuery.NullableKeyMap<QueryPhraseMap> map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(null));
        AssertNotNull(map.GetValueOrDefault(F));
        QueryPhraseMap qpm = map.GetValueOrDefault(F);
        AssertEquals(1, qpm.subMap.Count);
        AssertNotNull(qpm.subMap.GetValueOrDefault("a"));
        QueryPhraseMap qpm2 = qpm.subMap.GetValueOrDefault("a");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("b"));
        QueryPhraseMap qpm3 = qpm2.subMap.GetValueOrDefault("b");
        AssertTrue(qpm3.terminal);
        AssertEquals(1F, qpm3.boost, 0);

        // phraseHighlight = true, fieldMatch = false
        fq = new FieldQuery(query, true, false);
        map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(F));
        AssertNotNull(map.GetValueOrDefault(null));
        qpm = map.GetValueOrDefault(null);
        AssertEquals(1, qpm.subMap.Count);
        AssertNotNull(qpm.subMap.GetValueOrDefault("a"));
        qpm2 = qpm.subMap.GetValueOrDefault("a");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("b"));
        qpm3 = qpm2.subMap.GetValueOrDefault("b");
        AssertTrue(qpm3.terminal);
        AssertEquals(1F, qpm3.boost, 0);

        // phraseHighlight = false, fieldMatch = true
        fq = new FieldQuery(query, false, true);
        map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(null));
        AssertNotNull(map.GetValueOrDefault(F));
        qpm = map.GetValueOrDefault(F);
        AssertEquals(2, qpm.subMap.Count);
        AssertNotNull(qpm.subMap.GetValueOrDefault("a"));
        qpm2 = qpm.subMap.GetValueOrDefault("a");
        AssertTrue(qpm2.terminal);
        AssertEquals(1F, qpm2.boost, 0);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("b"));
        qpm3 = qpm2.subMap.GetValueOrDefault("b");
        AssertTrue(qpm3.terminal);
        AssertEquals(1F, qpm3.boost, 0);

        AssertNotNull(qpm.subMap.GetValueOrDefault("b"));
        qpm2 = qpm.subMap.GetValueOrDefault("b");
        AssertTrue(qpm2.terminal);
        AssertEquals(1F, qpm2.boost, 0);

        // phraseHighlight = false, fieldMatch = false
        fq = new FieldQuery(query, false, false);
        map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(F));
        AssertNotNull(map.GetValueOrDefault(null));
        qpm = map.GetValueOrDefault(null);
        AssertEquals(2, qpm.subMap.Count);
        AssertNotNull(qpm.subMap.GetValueOrDefault("a"));
        qpm2 = qpm.subMap.GetValueOrDefault("a");
        AssertTrue(qpm2.terminal);
        AssertEquals(1F, qpm2.boost, 0);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("b"));
        qpm3 = qpm2.subMap.GetValueOrDefault("b");
        AssertTrue(qpm3.terminal);
        AssertEquals(1F, qpm3.boost, 0);

        AssertNotNull(qpm.subMap.GetValueOrDefault("b"));
        qpm2 = qpm.subMap.GetValueOrDefault("b");
        AssertTrue(qpm2.terminal);
        AssertEquals(1F, qpm2.boost, 0);

        // boost != 1
        query = PqF(2, "a", "b");
        // phraseHighlight = false, fieldMatch = false
        fq = new FieldQuery(query, false, false);
        map = fq.rootMaps;
        qpm = map.GetValueOrDefault(null);
        qpm2 = qpm.subMap.GetValueOrDefault("a");
        AssertEquals(2F, qpm2.boost, 0);
        qpm3 = qpm2.subMap.GetValueOrDefault("b");
        AssertEquals(2F, qpm3.boost, 0);
        qpm2 = qpm.subMap.GetValueOrDefault("b");
        AssertEquals(2F, qpm2.boost, 0);
    }

    public virtual void TestQueryPhraseMap1PhraseAnother()
    {
        Query query = PqF("search", "engines");

        // phraseHighlight = true, fieldMatch = true
        FieldQuery fq = new FieldQuery(query, true, true);
        FieldQuery.NullableKeyMap<QueryPhraseMap> map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(null));
        AssertNotNull(map.GetValueOrDefault(F));
        QueryPhraseMap qpm = map.GetValueOrDefault(F);
        AssertEquals(1, qpm.subMap.Count);
        AssertNotNull(qpm.subMap.GetValueOrDefault("search"));
        QueryPhraseMap qpm2 = qpm.subMap.GetValueOrDefault("search");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("engines"));
        QueryPhraseMap qpm3 = qpm2.subMap.GetValueOrDefault("engines");
        AssertTrue(qpm3.terminal);
        AssertEquals(1F, qpm3.boost, 0);
    }

    public virtual void TestQueryPhraseMap2Phrases()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(PqF("a", "b"), Occur.Should);
        query.Add(PqF(2, "c", "d"), Occur.Should);

        // phraseHighlight = true, fieldMatch = true
        FieldQuery fq = new FieldQuery(query.Build(), true, true);
        FieldQuery.NullableKeyMap<QueryPhraseMap> map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(null));
        AssertNotNull(map.GetValueOrDefault(F));
        QueryPhraseMap qpm = map.GetValueOrDefault(F);
        AssertEquals(2, qpm.subMap.Count);

        // "a b"
        AssertNotNull(qpm.subMap.GetValueOrDefault("a"));
        QueryPhraseMap qpm2 = qpm.subMap.GetValueOrDefault("a");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("b"));
        QueryPhraseMap qpm3 = qpm2.subMap.GetValueOrDefault("b");
        AssertTrue(qpm3.terminal);
        AssertEquals(1F, qpm3.boost, 0);

        // "c d"^2
        AssertNotNull(qpm.subMap.GetValueOrDefault("c"));
        qpm2 = qpm.subMap.GetValueOrDefault("c");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("d"));
        qpm3 = qpm2.subMap.GetValueOrDefault("d");
        AssertTrue(qpm3.terminal);
        AssertEquals(2F, qpm3.boost, 0);
    }

    public virtual void TestQueryPhraseMap2PhrasesFields()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(Pq(F1, "a", "b"), Occur.Should);
        query.Add(Pq(2F, F2, "c", "d"), Occur.Should);

        // phraseHighlight = true, fieldMatch = true
        FieldQuery fq = new FieldQuery(query.Build(), true, true);
        FieldQuery.NullableKeyMap<QueryPhraseMap> map = fq.rootMaps;
        AssertEquals(2, map.Count);
        AssertNull(map.GetValueOrDefault(null));

        // "a b"
        AssertNotNull(map.GetValueOrDefault(F1));
        QueryPhraseMap qpm = map.GetValueOrDefault(F1);
        AssertEquals(1, qpm.subMap.Count);
        AssertNotNull(qpm.subMap.GetValueOrDefault("a"));
        QueryPhraseMap qpm2 = qpm.subMap.GetValueOrDefault("a");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("b"));
        QueryPhraseMap qpm3 = qpm2.subMap.GetValueOrDefault("b");
        AssertTrue(qpm3.terminal);
        AssertEquals(1F, qpm3.boost, 0);

        // "c d"^2
        AssertNotNull(map.GetValueOrDefault(F2));
        qpm = map.GetValueOrDefault(F2);
        AssertEquals(1, qpm.subMap.Count);
        AssertNotNull(qpm.subMap.GetValueOrDefault("c"));
        qpm2 = qpm.subMap.GetValueOrDefault("c");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("d"));
        qpm3 = qpm2.subMap.GetValueOrDefault("d");
        AssertTrue(qpm3.terminal);
        AssertEquals(2F, qpm3.boost, 0);

        // phraseHighlight = true, fieldMatch = false
        fq = new FieldQuery(query.Build(), true, false);
        map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(F1));
        AssertNull(map.GetValueOrDefault(F2));
        AssertNotNull(map.GetValueOrDefault(null));
        qpm = map.GetValueOrDefault(null);
        AssertEquals(2, qpm.subMap.Count);

        // "a b"
        AssertNotNull(qpm.subMap.GetValueOrDefault("a"));
        qpm2 = qpm.subMap.GetValueOrDefault("a");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("b"));
        qpm3 = qpm2.subMap.GetValueOrDefault("b");
        AssertTrue(qpm3.terminal);
        AssertEquals(1F, qpm3.boost, 0);

        // "c d"^2
        AssertNotNull(qpm.subMap.GetValueOrDefault("c"));
        qpm2 = qpm.subMap.GetValueOrDefault("c");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("d"));
        qpm3 = qpm2.subMap.GetValueOrDefault("d");
        AssertTrue(qpm3.terminal);
        AssertEquals(2F, qpm3.boost, 0);
    }

    /*
    * <t>...terminal
    *
    * a-b-c-<t>
    *     +-d-<t>
    * b-c-d-<t>
    * +-d-<t>
    */
    public virtual void TestQueryPhraseMapOverlapPhrases()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(PqF("a", "b", "c"), Occur.Should);
        query.Add(PqF(2, "b", "c", "d"), Occur.Should);
        query.Add(PqF(3, "b", "d"), Occur.Should);

        // phraseHighlight = true, fieldMatch = true
        FieldQuery fq = new FieldQuery(query.Build(), true, true);
        FieldQuery.NullableKeyMap<QueryPhraseMap> map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(null));
        AssertNotNull(map.GetValueOrDefault(F));
        QueryPhraseMap qpm = map.GetValueOrDefault(F);
        AssertEquals(2, qpm.subMap.Count);

        // "a b c"
        AssertNotNull(qpm.subMap.GetValueOrDefault("a"));
        QueryPhraseMap qpm2 = qpm.subMap.GetValueOrDefault("a");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("b"));
        QueryPhraseMap qpm3 = qpm2.subMap.GetValueOrDefault("b");
        AssertFalse(qpm3.terminal);
        AssertEquals(1, qpm3.subMap.Count);
        AssertNotNull(qpm3.subMap.GetValueOrDefault("c"));
        QueryPhraseMap qpm4 = qpm3.subMap.GetValueOrDefault("c");
        AssertTrue(qpm4.terminal);
        AssertEquals(1F, qpm4.boost, 0);
        AssertNotNull(qpm4.subMap.GetValueOrDefault("d"));
        QueryPhraseMap qpm5 = qpm4.subMap.GetValueOrDefault("d");
        AssertTrue(qpm5.terminal);
        AssertEquals(1F, qpm5.boost, 0);

        // "b c d"^2, "b d"^3
        AssertNotNull(qpm.subMap.GetValueOrDefault("b"));
        qpm2 = qpm.subMap.GetValueOrDefault("b");
        AssertFalse(qpm2.terminal);
        AssertEquals(2, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("c"));
        qpm3 = qpm2.subMap.GetValueOrDefault("c");
        AssertFalse(qpm3.terminal);
        AssertEquals(1, qpm3.subMap.Count);
        AssertNotNull(qpm3.subMap.GetValueOrDefault("d"));
        qpm4 = qpm3.subMap.GetValueOrDefault("d");
        AssertTrue(qpm4.terminal);
        AssertEquals(2F, qpm4.boost, 0);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("d"));
        qpm3 = qpm2.subMap.GetValueOrDefault("d");
        AssertTrue(qpm3.terminal);
        AssertEquals(3F, qpm3.boost, 0);
    }

    /*
    * <t>...terminal
    *
    * a-b-<t>
    *   +-c-<t>
    */
    public virtual void TestQueryPhraseMapOverlapPhrases2()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(PqF("a", "b"), Occur.Should);
        query.Add(PqF(2, "a", "b", "c"), Occur.Should);

        // phraseHighlight = true, fieldMatch = true
        FieldQuery fq = new FieldQuery(query.Build(), true, true);
        FieldQuery.NullableKeyMap<QueryPhraseMap> map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(null));
        AssertNotNull(map.GetValueOrDefault(F));
        QueryPhraseMap qpm = map.GetValueOrDefault(F);
        AssertEquals(1, qpm.subMap.Count);

        // "a b"
        AssertNotNull(qpm.subMap.GetValueOrDefault("a"));
        QueryPhraseMap qpm2 = qpm.subMap.GetValueOrDefault("a");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("b"));
        QueryPhraseMap qpm3 = qpm2.subMap.GetValueOrDefault("b");
        AssertTrue(qpm3.terminal);
        AssertEquals(1F, qpm3.boost, 0);

        // "a b c"^2
        AssertEquals(1, qpm3.subMap.Count);
        AssertNotNull(qpm3.subMap.GetValueOrDefault("c"));
        QueryPhraseMap qpm4 = qpm3.subMap.GetValueOrDefault("c");
        AssertTrue(qpm4.terminal);
        AssertEquals(2F, qpm4.boost, 0);
    }

    /*
    * <t>...terminal
    *
    * a-a-a-<t>
    *     +-a-<t>
    *       +-a-<t>
    *         +-a-<t>
    */
    public virtual void TestQueryPhraseMapOverlapPhrases3()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(PqF("a", "a", "a", "a"), Occur.Should);
        query.Add(PqF(2, "a", "a", "a"), Occur.Should);

        // phraseHighlight = true, fieldMatch = true
        FieldQuery fq = new FieldQuery(query.Build(), true, true);
        FieldQuery.NullableKeyMap<QueryPhraseMap> map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(null));
        AssertNotNull(map.GetValueOrDefault(F));
        QueryPhraseMap qpm = map.GetValueOrDefault(F);
        AssertEquals(1, qpm.subMap.Count);

        // "a a a"
        AssertNotNull(qpm.subMap.GetValueOrDefault("a"));
        QueryPhraseMap qpm2 = qpm.subMap.GetValueOrDefault("a");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("a"));
        QueryPhraseMap qpm3 = qpm2.subMap.GetValueOrDefault("a");
        AssertFalse(qpm3.terminal);
        AssertEquals(1, qpm3.subMap.Count);
        AssertNotNull(qpm3.subMap.GetValueOrDefault("a"));
        QueryPhraseMap qpm4 = qpm3.subMap.GetValueOrDefault("a");
        AssertTrue(qpm4.terminal);

        // "a a a a"
        AssertEquals(1, qpm4.subMap.Count);
        AssertNotNull(qpm4.subMap.GetValueOrDefault("a"));
        QueryPhraseMap qpm5 = qpm4.subMap.GetValueOrDefault("a");
        AssertTrue(qpm5.terminal);

        // "a a a a a"
        AssertEquals(1, qpm5.subMap.Count);
        AssertNotNull(qpm5.subMap.GetValueOrDefault("a"));
        QueryPhraseMap qpm6 = qpm5.subMap.GetValueOrDefault("a");
        AssertTrue(qpm6.terminal);

        // "a a a a a a"
        AssertEquals(1, qpm6.subMap.Count);
        AssertNotNull(qpm6.subMap.GetValueOrDefault("a"));
        QueryPhraseMap qpm7 = qpm6.subMap.GetValueOrDefault("a");
        AssertTrue(qpm7.terminal);
    }

    public virtual void TestQueryPhraseMapOverlap2gram()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(ToPhraseQuery(Analyze("abc", F, analyzerB), F), Occur.Must);
        query.Add(ToPhraseQuery(Analyze("bcd", F, analyzerB), F), Occur.Must);

        // phraseHighlight = true, fieldMatch = true
        FieldQuery fq = new FieldQuery(query.Build(), true, true);
        FieldQuery.NullableKeyMap<QueryPhraseMap> map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(null));
        AssertNotNull(map.GetValueOrDefault(F));
        QueryPhraseMap qpm = map.GetValueOrDefault(F);
        AssertEquals(2, qpm.subMap.Count);

        // "ab bc"
        AssertNotNull(qpm.subMap.GetValueOrDefault("ab"));
        QueryPhraseMap qpm2 = qpm.subMap.GetValueOrDefault("ab");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("bc"));
        QueryPhraseMap qpm3 = qpm2.subMap.GetValueOrDefault("bc");
        AssertTrue(qpm3.terminal);
        AssertEquals(1F, qpm3.boost, 0);

        // "ab bc cd"
        AssertEquals(1, qpm3.subMap.Count);
        AssertNotNull(qpm3.subMap.GetValueOrDefault("cd"));
        QueryPhraseMap qpm4 = qpm3.subMap.GetValueOrDefault("cd");
        AssertTrue(qpm4.terminal);
        AssertEquals(1F, qpm4.boost, 0);

        // "bc cd"
        AssertNotNull(qpm.subMap.GetValueOrDefault("bc"));
        qpm2 = qpm.subMap.GetValueOrDefault("bc");
        AssertFalse(qpm2.terminal);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("cd"));
        qpm3 = qpm2.subMap.GetValueOrDefault("cd");
        AssertTrue(qpm3.terminal);
        AssertEquals(1F, qpm3.boost, 0);

        // phraseHighlight = false, fieldMatch = true
        fq = new FieldQuery(query.Build(), false, true);
        map = fq.rootMaps;
        AssertEquals(1, map.Count);
        AssertNull(map.GetValueOrDefault(null));
        AssertNotNull(map.GetValueOrDefault(F));
        qpm = map.GetValueOrDefault(F);
        AssertEquals(3, qpm.subMap.Count);

        // "ab bc"
        AssertNotNull(qpm.subMap.GetValueOrDefault("ab"));
        qpm2 = qpm.subMap.GetValueOrDefault("ab");
        AssertTrue(qpm2.terminal);
        AssertEquals(1F, qpm2.boost, 0);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("bc"));
        qpm3 = qpm2.subMap.GetValueOrDefault("bc");
        AssertTrue(qpm3.terminal);
        AssertEquals(1F, qpm3.boost, 0);

        // "ab bc cd"
        AssertEquals(1, qpm3.subMap.Count);
        AssertNotNull(qpm3.subMap.GetValueOrDefault("cd"));
        qpm4 = qpm3.subMap.GetValueOrDefault("cd");
        AssertTrue(qpm4.terminal);
        AssertEquals(1F, qpm4.boost, 0);

        // "bc cd"
        AssertNotNull(qpm.subMap.GetValueOrDefault("bc"));
        qpm2 = qpm.subMap.GetValueOrDefault("bc");
        AssertTrue(qpm2.terminal);
        AssertEquals(1F, qpm2.boost, 0);
        AssertEquals(1, qpm2.subMap.Count);
        AssertNotNull(qpm2.subMap.GetValueOrDefault("cd"));
        qpm3 = qpm2.subMap.GetValueOrDefault("cd");
        AssertTrue(qpm3.terminal);
        AssertEquals(1F, qpm3.boost, 0);

        // "cd"
        AssertNotNull(qpm.subMap.GetValueOrDefault("cd"));
        qpm2 = qpm.subMap.GetValueOrDefault("cd");
        AssertTrue(qpm2.terminal);
        AssertEquals(1F, qpm2.boost, 0);
        AssertEquals(0, qpm2.subMap.Count);
    }

    public virtual void TestQueryPhraseMapDuplicate()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        Query bq = ToPhraseQuery(Analyze("a b c", F, analyzerB), F);
        bq = new BoostQuery(bq, 100);
        query.Add(bq, Occur.Should);

        bq = ToPhraseQuery(Analyze("a b", F, analyzerB), F);
        bq = new BoostQuery(bq, 20);
        query.Add(bq, Occur.Should);

        bq = ToPhraseQuery(Analyze("b c", F, analyzerB), F);
        bq = new BoostQuery(bq, 50);
        query.Add(bq, Occur.Should);

        bq = query.Build();
        FieldQuery fq = new FieldQuery(bq, true, true);
        HashSet<Query> flatQueries = new LinkedHashSet<Query>();
        fq.Flatten(bq, searcher, flatQueries, 1F);

        AssertCollectionQueries(fq.Expand(flatQueries), PqF(100, "a", "b", "c"), PqF(20, "a", "b"), /* "a b c": 1 -> expanded from "a b" + "b c" */ new BoostQuery(PqF(1F, "a", "b", "c"), 1F), PqF(50, "b", "c"));

        FieldQuery.NullableKeyMap<QueryPhraseMap> map = fq.rootMaps;
        QueryPhraseMap a_qpm = map.GetValueOrDefault("f").subMap.GetValueOrDefault("a");
        AssertEquals(0, a_qpm.boost, 0.0);
        QueryPhraseMap b_qpm = a_qpm.subMap.GetValueOrDefault("b");
        AssertEquals(20, b_qpm.boost, 0.0);
        QueryPhraseMap c_qpm = b_qpm.subMap.GetValueOrDefault("c");
        // make sure final boost is from the query and not the expanded boost 1
        AssertEquals(100, c_qpm.boost, 0.0);

        b_qpm = map.GetValueOrDefault("f").subMap.GetValueOrDefault("b");
        AssertEquals(0, b_qpm.boost, 0.0);
        c_qpm = b_qpm.subMap.GetValueOrDefault("c");
        AssertEquals(50, c_qpm.boost, 0.0);
    }

    public virtual void TestSearchPhrase()
    {
        Query query = PqF("a", "b", "c");

        // phraseHighlight = true, fieldMatch = true
        FieldQuery fq = new FieldQuery(query, true, true);

        // "a"
        IList<TermInfo> phraseCandidate = new List<TermInfo>();
        phraseCandidate.Add(new TermInfo("a", 0, 1, 0, 1));
        AssertNull(fq.SearchPhrase(F, phraseCandidate));
        // "a b"
        phraseCandidate.Add(new TermInfo("b", 2, 3, 1, 1));
        AssertNull(fq.SearchPhrase(F, phraseCandidate));
        // "a b c"
        phraseCandidate.Add(new TermInfo("c", 4, 5, 2, 1));
        AssertNotNull(fq.SearchPhrase(F, phraseCandidate));
        AssertNull(fq.SearchPhrase("x", phraseCandidate));

        // phraseHighlight = true, fieldMatch = false
        fq = new FieldQuery(query, true, false);

        // "a b c"
        AssertNotNull(fq.SearchPhrase(F, phraseCandidate));
        AssertNotNull(fq.SearchPhrase("x", phraseCandidate));

        // phraseHighlight = false, fieldMatch = true
        fq = new FieldQuery(query, false, true);

        // "a"
        phraseCandidate.Clear();
        phraseCandidate.Add(new TermInfo("a", 0, 1, 0, 1));
        AssertNotNull(fq.SearchPhrase(F, phraseCandidate));
        // "a b"
        phraseCandidate.Add(new TermInfo("b", 2, 3, 1, 1));
        AssertNull(fq.SearchPhrase(F, phraseCandidate));
        // "a b c"
        phraseCandidate.Add(new TermInfo("c", 4, 5, 2, 1));
        AssertNotNull(fq.SearchPhrase(F, phraseCandidate));
        AssertNull(fq.SearchPhrase("x", phraseCandidate));
    }

    public virtual void TestSearchPhraseSlop()
    {
        // "a b c"~0
        Query query = PqF("a", "b", "c");

        // phraseHighlight = true, fieldMatch = true
        FieldQuery fq = new FieldQuery(query, true, true);

        // "a b c" w/ position-gap = 2
        IList<TermInfo> phraseCandidate = new List<TermInfo>();
        phraseCandidate.Add(new TermInfo("a", 0, 1, 0, 1));
        phraseCandidate.Add(new TermInfo("b", 2, 3, 2, 1));
        phraseCandidate.Add(new TermInfo("c", 4, 5, 4, 1));
        AssertNull(fq.SearchPhrase(F, phraseCandidate));

        // "a b c"~1
        query = PqF(1F, 1, "a", "b", "c");

        // phraseHighlight = true, fieldMatch = true
        fq = new FieldQuery(query, true, true);

        // "a b c" w/ position-gap = 2
        AssertNotNull(fq.SearchPhrase(F, phraseCandidate));

        // "a b c" w/ position-gap = 3
        phraseCandidate.Clear();
        phraseCandidate.Add(new TermInfo("a", 0, 1, 0, 1));
        phraseCandidate.Add(new TermInfo("b", 2, 3, 3, 1));
        phraseCandidate.Add(new TermInfo("c", 4, 5, 6, 1));
        AssertNull(fq.SearchPhrase(F, phraseCandidate));
    }

    public virtual void TestHighlightQuery()
    {
        MakeIndexStrMV();
        DefgMultiTermQueryTest(new WildcardQuery(new Term(F, "d*g")));
    }

    public virtual void TestPrefixQuery()
    {
        MakeIndexStrMV();
        DefgMultiTermQueryTest(new PrefixQuery(new Term(F, "de")));
    }

    public virtual void TestRegexpQuery()
    {
        MakeIndexStrMV();
        Term term = new Term(F, "d[a-z].g");
        DefgMultiTermQueryTest(new RegexpQuery(term));
    }

    public virtual void TestRangeQuery()
    {
        MakeIndexStrMV();
        DefgMultiTermQueryTest(new TermRangeQuery(F, new BytesRef("d"), new BytesRef("e"), true, true));
    }

    private void DefgMultiTermQueryTest(Query query)
    {
        FieldQuery fq = new FieldQuery(query, reader, true, true);
        QueryPhraseMap qpm = fq.GetFieldTermMap(F, "defg");
        AssertNotNull(qpm);
        AssertNull(fq.GetFieldTermMap(F, "dog"));
        IList<TermInfo> phraseCandidate = new List<TermInfo>();
        phraseCandidate.Add(new TermInfo("defg", 0, 12, 0, 1));
        AssertNotNull(fq.SearchPhrase(F, phraseCandidate));
    }

    public virtual void TestStopRewrite()
    {
        Query q = new AnonymousQuery();
        Make1d1fIndex("a");
        AssertNotNull(reader);
        new FieldQuery(q, reader, true, true);
    }

    private sealed class AnonymousQuery() : Query
    {
        public override string ToString(string field)
        {
            return "DummyQuery";
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override bool Equals(Query o)
        {
            throw new InvalidOperationException();
        }

        public override int GetHashCode()
        {
            throw new InvalidOperationException();
        }
    }

    public virtual void TestFlattenConstantScoreQuery()
    {
        InitBoost();
        Query query = new ConstantScoreQuery(PqF("A"));
        query = new BoostQuery(query, boost);
        FieldQuery fq = new FieldQuery(query, true, true);
        HashSet<Query> flatQueries = new HashSet<Query>();
        fq.Flatten(query, searcher, flatQueries, 1F);
        AssertCollectionQueries(flatQueries, Tq(boost, "A"));
    }
}
