using System;
using System.Collections.Generic;
using System.Linq;

namespace YifyCommon.Resolvers
{
    public static class EnumResolver
    {
        /// <summary>
        /// Get all enum names as strings
        /// </summary>
        /// <typeparam name="TEnum"></typeparam>
        /// <returns></returns>
        public static List<string> GetNames<TEnum>() where TEnum : Enum
        {
            return Enum.GetNames(typeof(TEnum)).ToList();
        }

        /// <summary>
        /// Check if a numeric value exists in the enum
        /// </summary>
        /// <typeparam name="TEnum"></typeparam>
        /// <param name="value"></param>
        /// <returns></returns>
        public static bool ValueExists<TEnum>(int value) where TEnum : Enum
        {
            return Enum.IsDefined(typeof(TEnum), value);
        }

        /// <summary>
        /// Check if a string name exists in the enum
        /// </summary>
        /// <typeparam name="TEnum"></typeparam>
        /// <param name="name"></param>
        /// <returns></returns>
        public static bool NameExists<TEnum>(string name) where TEnum : Enum
        {
            return Enum.TryParse(typeof(TEnum), name, ignoreCase: true, out var result) &&
                   Enum.IsDefined(typeof(TEnum), result);
        }

        /// <summary>
        /// Get enum entries as (Name, int Value)
        /// </summary>
        /// <typeparam name="TEnum"></typeparam>
        /// <returns></returns>
        public static List<(string Name, int Value)> GetNameValuePairs<TEnum>() where TEnum : Enum
        {
            return Enum.GetValues(typeof(TEnum))
                       .Cast<TEnum>()
                       .Select(e => (e.ToString(), Convert.ToInt32(e)))
                       .ToList();
        }

        /// <summary>
        /// Get enum entries as (Name, string Value)
        /// </summary>
        /// <typeparam name="TEnum"></typeparam>
        /// <returns></returns>
        public static List<(string Name, string Value)> GetNameStringPairs<TEnum>() where TEnum : Enum
        {
            return Enum.GetValues(typeof(TEnum))
                       .Cast<TEnum>()
                       .Select(e => (e.ToString(), e.ToString()))
                       .ToList();
        }
    }
}
