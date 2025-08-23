using System;

namespace YifyCommon.Extensions
{
    /// <summary>
    /// Extension class for Enum.
    /// </summary>
    public static class EnumExtensions
    {
        /// <summary>
        /// Determines if Enum contains some value.
        /// </summary>
        /// <typeparam name="T">Type of enum</typeparam>
        /// <param name="enumeration">Current enum reference</param>
        /// <param name="enums">Array of enums to check value in</param>
        /// <returns>Returns whether an enum is present or not</returns>
        public static bool IsAny<T>(this T enumeration, params T[] enums) where T : Enum
        {
            return enums.Contains(enumeration);
        }

        /// <summary>
        /// Determines if Enum is some value.
        /// </summary>
        /// <typeparam name="T">Type of enum</typeparam>
        /// <param name="enumeration">Current enum reference</param>
        /// <param name="enum">Value of enum to compare</param>
        /// <returns>Returns whether an enum is equal or not</returns>
        public static bool Is<T>(this T enumeration, T @enum) where T : Enum
        {
            return @enum.Equals(enumeration);
        }

        /// <summary>
        /// Retieves name of the Enum.
        /// </summary>
        /// <typeparam name="T">Type of enum</typeparam>
        /// <param name="enumeration">Current enum reference</param>
        /// <returns>Returns name of the enum in text</returns>
        public static string Name<T>(this T enumeration) where T : Enum
        {
            return Enum.GetName(typeof(T), enumeration) ?? throw new InvalidCastException("The provided enum value is invalid.");
        }

        /// <summary>
        /// Get all enum names as strings.
        /// </summary>
        /// <typeparam name="T">Type of enum</typeparam>
        /// <param name="oldValue">Substring to replace (optional)</param>
        /// <param name="newValue">Replacement substring (optional)</param>
        /// <returns>Return all enum names as strings.</returns>
        public static List<string> GetNames<T>(string? oldValue = null, string? newValue = null) where T : Enum
        {
            return Enum.GetNames(typeof(T))
                .Select(name =>
                   string.IsNullOrWhiteSpace(oldValue) ? name : name.Replace(oldValue, newValue ?? string.Empty))
                .ToList();
        }

        /// <summary>
        /// Check if a numeric value exists in the enum.
        /// </summary>
        /// <typeparam name="T">Type of enum</typeparam>
        /// <param name="value">Value to check</param>
        /// <returns>Return whether a numeric value exists in the enum.</returns>
        public static bool ValueExists<T>(int value) where T : Enum
        {
            return Enum.IsDefined(typeof(T), value);
        }

        /// <summary>
        /// Check if a string name exists in the enum.
        /// </summary>
        /// <typeparam name="T">Type of enum</typeparam>
        /// <param name="name">Name of the enum value</param>
        /// <returns>Return whether a name exists in the enum.</returns>
        public static bool NameExists<T>(string name) where T : Enum
        {
            return Enum.TryParse(typeof(T), name, ignoreCase: true, out var result) &&
                   Enum.IsDefined(typeof(T), result);
        }

        /// <summary>
        /// Get enum entries as (Name, int Value).
        /// </summary>
        /// <typeparam name="T">Type of enum</typeparam>
        /// <param name="oldValue">Substring to replace (optional)</param>
        /// <param name="newValue">Replacement substring (optional)</param>
        /// <returns>Return a list of enums in Name:Value(Int) pair.</returns>
        public static List<(string Name, int Value)> GetNameValuePairs<T>(string? oldValue = null, string? newValue = null) where T : Enum
        {
            return Enum.GetValues(typeof(T))
                       .Cast<T>()
                       .Select(e =>
                       {
                           var rawName = e.ToString();
                           var name = !string.IsNullOrWhiteSpace(oldValue)
                               ? rawName.Replace(oldValue, newValue ?? string.Empty)
                               : rawName;

                           return (name, Convert.ToInt32(e));
                       })
                       .ToList();
        }

        /// <summary>
        /// Get enum entries as (Name, string Value).
        /// </summary>
        /// <typeparam name="T">Type of enum</typeparam>
        /// <param name="oldValue">Substring to replace (optional)</param>
        /// <param name="newValue">Replacement substring (optional)</param>
        /// <returns>Return a list of enums in Name:Value(String) pair.</returns>
        public static List<(string Name, string Value)> GetNameStringPairs<T>(string? oldValue = null, string? newValue = null) where T : Enum
        {
            return Enum.GetValues(typeof(T))
                       .Cast<T>()
                       .Select(e =>
                       {
                           var rawName = e.ToString();
                           var name = !string.IsNullOrWhiteSpace(oldValue)
                               ? rawName.Replace(oldValue, newValue ?? string.Empty)
                               : rawName;

                           return (name, name);
                       })
                       .ToList();
        }
    }
}
