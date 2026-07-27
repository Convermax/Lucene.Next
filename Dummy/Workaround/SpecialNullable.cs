using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

//public struct SpecialNullable<T>: IEquatable<SpecialNullable<T>>
//{
//    static bool isClass = typeof(T).IsClass;
//    static EqualityComparer<T> comparer = EqualityComparer<T>.Default;
//    T? value = default;
//    bool wasSet = false;

//    public static SpecialNullable<T> Null => new SpecialNullable<T>(default, false);

//    public SpecialNullable(T value, bool wasSet)
//    {
//        this.value = value;
//        this.wasSet = wasSet;
//    }
//    public static bool operator ==(SpecialNullable<T> left, T right)
//    {
//        if (isClass)
//        {
//            return Object.ReferenceEquals(left.value, right);
//        }
//        else if(!left.wasSet)
//        {
//            return false;
//        }
//        else
//        {
//            return comparer.Equals(left.value, right);
//        }
//    }
//    public static bool operator !=(SpecialNullable<T> left, T right)
//    {
//        return !(left == right);
//    }
//    public static bool operator ==(SpecialNullable<T> left, SpecialNullable<T> right)
//    {
//        return left.Equals(right);
//    }
//    public static bool operator !=(SpecialNullable<T> left, SpecialNullable<T> right)
//    {
//        return !(left == right);
//    }
//    public static bool operator ==(SpecialNullable<T> left, object right)
//    {
//        return left.Equals(right);
//    }
//    public static bool operator !=(SpecialNullable<T> left, object right)
//    {
//        return !left.Equals(right);
//    }

//    public override bool Equals(object obj)
//    {
//        if(obj is null && !wasSet && !isClass)
//        {
//            return true;
//        }
//        else if (obj is null && !wasSet && isClass)
//        {
//            return true;
//        }
//        else if (obj is null && wasSet && !isClass)
//        {
//            return false;
//        }
//        else if (obj is null && wasSet && isClass)
//        {
//            return value is null;
//        }
//        else if(obj is SpecialNullable<T> iVal)
//        {
//            return this.Equals(iVal);
//        }
//        else if(obj is not T tVal)
//        {
//            return false;
//        }
//        else if (isClass)
//        {
//            return Object.ReferenceEquals(this.value, tVal);
//        }
//        else
//        {
//            return comparer.Equals(this.value, tVal);
//        }

//    }

//    public override int GetHashCode()
//    {
//        if (isClass)
//        {
//            return value?.GetHashCode() ?? 0;
//        }
//        else if(!wasSet)
//        {
//            return -1;
//        }
//        else
//        {
//            return value.GetHashCode();    
//        }
//    }

//    public static implicit operator T(SpecialNullable<T> val)
//    {
//        if (isClass)
//        {
//            return val.value;
//        }
//        else if (!val.wasSet)
//        {
//            throw new NotSupportedException();
//        }
//        else
//        {
//            return val.value;
//        }
//    }

//    public static implicit operator SpecialNullable<T>(T val)
//    {
//        if (SpecialNullable<T>.comparer.Equals(val, default(T)) && !SpecialNullable<T>.isClass)
//            throw new NotImplementedException();
//        return new SpecialNullable<T>(val, true);
//    }

//    public static SpecialNullable<T> From(T val)
//    {
//        return new SpecialNullable<T>(val, true);
//    }

//    public override string ToString()
//    {
//        if (isClass)
//        {
//            return value is null ? throw new NotImplementedException() : value.ToString();
//        }
//        else
//        {
//            return wasSet ? value.ToString() : throw new NotImplementedException();

//        }
//    }

//    public bool Equals(SpecialNullable<T> other)
//    {
//        if (isClass)
//        {
//            return Object.ReferenceEquals(this.value, other.value);
//        }
//        else if(wasSet != other.wasSet)
//        {
//            return false;
//        }
//        else
//        {
//            return comparer.Equals(value, other.value);
//        }
//    }
//}

public class SpecialNullable<T>
    where T: struct
{
    static EqualityComparer<T> comparer = EqualityComparer<T>.Default;
    public readonly T Value = default;


    public static implicit operator T(SpecialNullable<T> v) => v.Value;

    public SpecialNullable(T value)
    {
        this.Value = value;
    }
  
}
