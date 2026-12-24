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

namespace Lucene.Queryparser.Flexible.Core.Config;

public interface FieldConfigListener
{
    /// <summary>
    /// This method is called ever time a field configuration is requested.
    /// </summary>
    /// <param name = "fieldConfig">the field configuration requested, should never be null</param>
    void BuildFieldConfig(FieldConfig fieldConfig);
}
