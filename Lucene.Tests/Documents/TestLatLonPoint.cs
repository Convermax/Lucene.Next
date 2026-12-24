using Lucene.Tests.Util;

namespace Lucene.Documents;

public class TestLatLonPoint : LuceneTestCase
{
    public virtual void TestToString()
    {
        // looks crazy due to lossiness
        AssertEquals("LatLonPoint <field:18.313693958334625,-65.22744401358068>", (new LatLonPoint("field", 18.313694, -65.227444)).ToString());
        // looks crazy due to lossiness
        AssertEquals("field:[18.000000016763806 TO 18.999999999068677],[-65.9999999217689 TO -65.00000006519258]", LatLonPoint.NewBoxQuery("field", 18, 19, -66, -65).ToString());
        // distance query does not quantize inputs
        AssertEquals("field:18.0,19.0 +/- 25.0 meters", LatLonPoint.NewDistanceQuery("field", 18, 19, 25).ToString());
    }
}
