using Lucene.Util;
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

namespace Lucene.Queryparser.Flexible.Messages;
public class NLS
{
    private static readonly Dictionary<string, Type> bundles = new Dictionary(0);
    protected NLS()
    {
    }

    public static string GetLocalizedMessage(string key)
    {
        return GetLocalizedMessage(key, Locale.GetDefault());
    }

    public static string GetLocalizedMessage(string key, Locale locale)
    {
        object message = GetResourceBundleObject(key, locale);
        if (message == null)
        {
            return "Message with key:" + key + " and locale: " + locale + " not found.";
        }

        return message.ToString();
    }

    public static string GetLocalizedMessage(string key, Locale locale, params object[] args)
    {
        string str = GetLocalizedMessage(key, locale);
        if (args.Length > 0)
        {
            str = new MessageFormat(str, Locale.ROOT).Format(args);
        }

        return str;
    }

    public static string GetLocalizedMessage(string key, params object[] args)
    {
        return GetLocalizedMessage(key, Locale.GetDefault(), args);
    }

    /// <summary>
    /// Initialize a given class with the message bundle Keys Should be called from a class that
    /// extends NLS in a static block at class load time.
    /// </summary>
    /// <param name = "bundleName">Property file with that contains the message bundle</param>
    /// <param name = "clazz">where constants will reside</param>
    protected static void InitializeMessages(string bundleName, Type clazz)
    {
        try
        {
            Load(clazz);
            bundles.PutIfAbsent(bundleName, clazz);
        }
        catch (Exception e)
        {
        }
    }

    private static object GetResourceBundleObject(string messageKey, Locale locale)
    {
        // slow resource checking
        // need to loop thru all registered resource bundles
        foreach (Type clazz in bundles.Values())
        {
            ResourceBundle resourceBundle = ResourceBundle.GetBundle(clazz.GetName(), locale);
            if (resourceBundle != null)
            {
                try
                {
                    object obj = resourceBundle.GetObject(messageKey);
                    if (obj != null)
                        return obj;
                }
                catch (MissingResourceException e)
                {
                }
            }
        }

        // if resource is not found
        return null;
    }

    private static void Load(Type clazz)
    {
        Lucene.Document.Field[] fieldArray = clazz.GetDeclaredFields();
        // build a map of field names to Field objects
        int len = fieldArray.Length;
        Dictionary<string, Lucene.Document.Field> fields = CollectionUtil.NewHashMap(len);
        foreach (Lucene.Document.Field field in fieldArray)
        {
            fields.Put(field.GetName(), field);
            LoadfieldValue(field, clazz);
        }
    }

    private static void LoadfieldValue(Lucene.Document.Field field, Type clazz)
    {
        int MOD_EXPECTED = Modifier.PUBLIC | Modifier.STATIC;
        int MOD_MASK = MOD_EXPECTED | Modifier.FINAL;
        if ((field.GetModifiers() & MOD_MASK) != MOD_EXPECTED)
            return;
        // Set a value for this empty field.
        try
        {
            field[null ] = field.GetName();
            ValidateMessage(field.GetName(), clazz);
        }
        catch (ArgumentException e)
        {
        }
        catch (IllegalAccessException e)
        {
        }
    }

    /// <summary>
    /// </summary>
    /// <param name = "key">- Message Key</param>
    private static void ValidateMessage(string key, Type clazz)
    {
        // Test if the message is present in the resource bundle
        try
        {
            ResourceBundle resourceBundle = ResourceBundle.GetBundle(clazz.GetName(), Locale.GetDefault());
            if (resourceBundle != null)
            {
                resourceBundle.GetObject(key);
            }
        }
        catch (MissingResourceException e)
        {
        }
        catch (Exception e)
        {
        }
    }
}