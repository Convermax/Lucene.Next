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

namespace Org.Apache.Lucene.Index;
public enum DocValuesSkipIndexType
{
    /// <summary>
    /// No skip index should be created.
    /// </summary>
     // /**
    //  * No skip index should be created.
    //  */
    // NONE {
    // 
    //     @Override
    //     boolean isCompatibleWith(DocValuesType dvType) {
    //         return true;
    //     }
    // }
    // 
    NONE,
    /// <summary>
    /// Record range of values. This is suitable for {@link DocValuesType#NUMERIC}, {@link
    /// DocValuesType#SORTED_NUMERIC}, {@link DocValuesType#SORTED} and {@link
    /// DocValuesType#SORTED_SET} doc values, and will record the min/max values per range of doc IDs.
    /// </summary>
     // /**
    //  * Record range of values. This is suitable for {@link DocValuesType#NUMERIC}, {@link
    //  * DocValuesType#SORTED_NUMERIC}, {@link DocValuesType#SORTED} and {@link
    //  * DocValuesType#SORTED_SET} doc values, and will record the min/max values per range of doc IDs.
    //  */
    // RANGE {
    // 
    //     @Override
    //     boolean isCompatibleWith(DocValuesType dvType) {
    //         return dvType == DocValuesType.NUMERIC || dvType == DocValuesType.SORTED_NUMERIC || dvType == DocValuesType.SORTED || dvType == DocValuesType.SORTED_SET;
    //     }
    // }
    // 
    RANGE
// --------------------
// TODO enum body members
// // TODO: add support for pre-aggregated integer/float/double
// abstract boolean isCompatibleWith(DocValuesType dvType);
// --------------------
}