using System;
using System.Collections.Generic;
using System.Globalization;

namespace Qwiq.Client.Rest
{
    /// <summary>
    /// Names and attribute readers for the resource relations of a work item.
    /// </summary>
    internal static class RelationTypes
    {
        internal const int MinimumSqlYear = 1753;
        private const int NoEndYear = 9999;

        internal const string AttachedFile = "AttachedFile";
        internal const string ArtifactLink = "ArtifactLink";
        internal const string Hyperlink = "Hyperlink";

        internal const string CommentAttribute = "comment";
        internal const string NameAttribute = "name";

        internal static bool Is(string? rel, string relationType)
        {
            return string.Equals(rel, relationType, StringComparison.OrdinalIgnoreCase);
        }

        internal static string? GetString(IDictionary<string, object>? attributes, string name)
        {
            if (attributes == null || !attributes.TryGetValue(name, out var value)) return null;
            return value?.ToString();
        }

        internal static long GetInt64(IDictionary<string, object>? attributes, string name)
        {
            if (attributes == null || !attributes.TryGetValue(name, out var value) || value == null) return 0;
            return Convert.ToInt64(value, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Returns a value that indicates if a date has no value yet. The server then uses the minimum date of SQL Server,
        /// for example for a date that it sets when it saves the work item.
        /// </summary>
        internal static bool IsEmptyDate(object? value) => value is DateTime date && date.Year <= MinimumSqlYear;

        /// <summary>Converts the date in a field to local time, as the SOAP client does. The dates of an attachment stay in UTC.</summary>
        /// <remarks>The first and the last date mean "no date", so they do not change.</remarks>
        internal static DateTime ToLocal(DateTime value)
        {
            return value == DateTime.MinValue || value.Year == NoEndYear ? value : value.ToLocalTime();
        }

        internal static DateTime GetUtcDateTime(IDictionary<string, object>? attributes, string name)
        {
            if (attributes == null || !attributes.TryGetValue(name, out var value) || value == null)
            {
                return DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc);
            }

            return value is DateTime dateTime
                       ? dateTime.Kind == DateTimeKind.Local ? dateTime.ToUniversalTime() : DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)
                       : DateTime.Parse(
                           value.ToString()!,
                           CultureInfo.InvariantCulture,
                           DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
        }
    }
}
