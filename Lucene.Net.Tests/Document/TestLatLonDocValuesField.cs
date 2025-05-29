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