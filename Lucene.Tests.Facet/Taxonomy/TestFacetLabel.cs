using System.Globalization;
using Lucene.Facet.SortedSet;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy;

public class TestFacetLabel : FacetTestCase
{
    public virtual void TestBasic()
    {
        AssertEquals(0, new FacetLabel().Length);
        AssertEquals(1, new FacetLabel("hello").Length);
        AssertEquals(2, new FacetLabel("hello", "world").Length);
    }

    public virtual void TestToString()
    {
        // When the category is empty, we expect an empty string
        AssertEquals("FacetLabel: []", new FacetLabel().ToString());
        // one category
        AssertEquals("FacetLabel: [hello]", new FacetLabel("hello").ToString());
        // more than one category
        AssertEquals("FacetLabel: [hello, world]", new FacetLabel("hello", "world").ToString());
    }

    public virtual void TestGetComponent()
    {
        string[] components = new string[AtLeast(10)];
        for (int i = 0; i < components.Length; i++)
        {
            components[i] = JavaText.Format(i);
        }

        FacetLabel cp = new FacetLabel(components);
        for (int i = 0; i < components.Length; i++)
        {
            AssertEquals(i, int.Parse(cp.Components[i], CultureInfo.InvariantCulture));
        }
    }

    public virtual void TestDefaultConstructor()
    {
        // test that the default constructor (no parameters) currently
        // defaults to creating an object with a 0 initial capacity.
        // If we change this default later, we also need to change this
        // test.
        FacetLabel p = new FacetLabel();
        AssertEquals(0, p.Length);
        AssertEquals("FacetLabel: []", p.ToString());
    }

    public virtual void TestSubPath()
    {
        FacetLabel p = new FacetLabel("hi", "there", "man");
        AssertEquals(p.Length, 3);

        FacetLabel p1 = p.Subpath(2);
        AssertEquals(2, p1.Length);
        AssertEquals("FacetLabel: [hi, there]", p1.ToString());

        p1 = p.Subpath(1);
        AssertEquals(1, p1.Length);
        AssertEquals("FacetLabel: [hi]", p1.ToString());

        p1 = p.Subpath(0);
        AssertEquals(0, p1.Length);
        AssertEquals("FacetLabel: []", p1.ToString());

        // with all the following lengths, the prefix should be the whole path
        int[] lengths = new int[] { 3, -1, 4 };
        for (int i = 0; i < lengths.Length; i++)
        {
            p1 = p.Subpath(lengths[i]);
            AssertEquals(3, p1.Length);
            AssertEquals("FacetLabel: [hi, there, man]", p1.ToString());
            AssertEquals(p, p1);
        }
    }

    public virtual void TestEquals()
    {
        AssertEquals(new FacetLabel(), new FacetLabel());
        AssertFalse(new FacetLabel().Equals(new FacetLabel("hi")));
        AssertFalse(new FacetLabel().Equals(3));
        AssertEquals(new FacetLabel("hello", "world"), new FacetLabel("hello", "world"));
    }

    public virtual void TestHashCode()
    {
        AssertEquals(new FacetLabel().GetHashCode(), new FacetLabel().GetHashCode());
        AssertFalse(new FacetLabel().GetHashCode() == new FacetLabel("hi").GetHashCode());
        AssertEquals(new FacetLabel("hello", "world").GetHashCode(), new FacetLabel("hello", "world").GetHashCode());
    }

    public virtual void TestLongHashCode()
    {
        AssertEquals(new FacetLabel().LongHashCode(), new FacetLabel().LongHashCode());
        AssertFalse(new FacetLabel().LongHashCode() == new FacetLabel("hi").LongHashCode());
        AssertEquals(new FacetLabel("hello", "world").LongHashCode(), new FacetLabel("hello", "world").LongHashCode());
    }

    public virtual void TestArrayConstructor()
    {
        FacetLabel p = new FacetLabel("hello", "world", "yo");
        AssertEquals(3, p.Length);
        AssertEquals("FacetLabel: [hello, world, yo]", p.ToString());
    }

    public virtual void TestCompareTo()
    {
        FacetLabel p = new FacetLabel("a", "b", "c", "d");
        FacetLabel pother = new FacetLabel("a", "b", "c", "d");
        AssertEquals(0, pother.CompareTo(p));
        AssertEquals(0, p.CompareTo(pother));
        pother = new FacetLabel();
        AssertTrue(pother.CompareTo(p) < 0);
        AssertTrue(p.CompareTo(pother) > 0);
        pother = new FacetLabel("a", "b_", "c", "d");
        AssertTrue(pother.CompareTo(p) > 0);
        AssertTrue(p.CompareTo(pother) < 0);
        pother = new FacetLabel("a", "b", "c");
        AssertTrue(pother.CompareTo(p) < 0);
        AssertTrue(p.CompareTo(pother) > 0);
        pother = new FacetLabel("a", "b", "c", "e");
        AssertTrue(pother.CompareTo(p) > 0);
        AssertTrue(p.CompareTo(pother) < 0);
    }

    public virtual void TestEmptyNullComponents()
    {
        // LUCENE-4724: CategoryPath should not allow empty or null components
        string[][] components_tests = new string[][] { new string[] { "", "test" }, /* empty in the beginning */ new string[] { "test", "" }, /* empty in the end */ new string[] { "test", "", "foo" }, /* empty in the middle */ new string[] { null, "test" }, /* null at the beginning */ new string[] { "test", null }, /* null in the end */ new string[] { "test", null, "foo" }, /* null in the middle */ };

        // empty or null components should not be allowed.
        foreach (string[] components in components_tests)
        {
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new FacetLabel(components));
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new FacetField("dim", components));
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new AssociationFacetField(new BytesRef(), "dim", components));
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new IntAssociationFacetField(17, "dim", components));
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new FloatAssociationFacetField(17.0F, "dim", components));
        }

        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new FacetField(null, new string[] { "abc" }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new FacetField("", "abc"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new IntAssociationFacetField(17, null, new string[] { "abc" }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new IntAssociationFacetField(17, "", new string[] { "abc" }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new FloatAssociationFacetField(17.0F, null, new string[] { "abc" }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new FloatAssociationFacetField(17.0F, "", new string[] { "abc" }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new AssociationFacetField(new BytesRef(), null, "abc"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new AssociationFacetField(new BytesRef(), "", new string[] { "abc" }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new SortedSetDocValuesFacetField(null, "abc"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new SortedSetDocValuesFacetField("", "abc"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new SortedSetDocValuesFacetField("dim", ""));
    }

    public virtual void TestLongPath()
    {
        string bigComp = null;
        while (true)
        {
            int len = FacetLabel.MaxCategoryPathLength;
            bigComp = TestUtil.RandomSimpleString(Random(), len, len);
            if (bigComp.IndexOf('\u001f') != -1)
            {
                continue;
            }

            break;
        }

        // long paths should not be allowed
        string longPath = bigComp;
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new FacetLabel("dim", longPath));
    }
}
