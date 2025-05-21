using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Document;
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