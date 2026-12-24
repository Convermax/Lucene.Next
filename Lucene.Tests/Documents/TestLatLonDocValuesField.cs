using Lucene.Tests.Util;

namespace Lucene.Documents;

public class TestLatLonDocValuesField : LuceneTestCase
{
    public virtual void TestToString()
    {
        // looks crazy due to lossiness
        AssertEquals("LatLonDocValuesField <field:18.313693958334625,-65.22744401358068>", (new LatLonDocValuesField("field", 18.313694, -65.227444)).ToString());
        // sort field
        AssertEquals("<distance:\"field\" latitude=18.0 longitude=19.0>", LatLonDocValuesField.NewDistanceSort("field", 18.0, 19.0).ToString());
    }
}
