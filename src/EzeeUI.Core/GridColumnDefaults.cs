using System;
using System.Text.RegularExpressions;
namespace EzeeUI.Core
{
    /// <summary>Display defaults only, not an authorization mechanism. Pass data transfer objects permitted for display.</summary>
    public static class GridColumnDefaults
    {
        private static readonly Regex SensitiveLike = new Regex("password|passphrase|secret|accesstoken|refreshtoken|apikey|authorization|privatekey|credential", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        public static bool ShouldInfer(string key, Type type)
        {
            if (string.IsNullOrWhiteSpace(key) || key.Length > 128 || type == null) return false;
            var normalized = Regex.Replace(key, "[^a-zA-Z0-9]", "").ToLowerInvariant();
            if (normalized == "token" || normalized == "pwd" || key == "__proto__" || key == "constructor" || key == "prototype" || SensitiveLike.IsMatch(normalized)) return false;
            var underlying = Nullable.GetUnderlyingType(type) ?? type;
            return underlying.IsEnum || underlying.IsPrimitive && underlying != typeof(IntPtr) && underlying != typeof(UIntPtr)
                || underlying == typeof(string) || underlying == typeof(decimal) || underlying == typeof(Guid)
                || underlying == typeof(DateTime) || underlying == typeof(DateTimeOffset) || underlying == typeof(TimeSpan);
        }
        public static string Humanize(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            var words = Regex.Replace(key, "([A-Z]+)([A-Z][a-z])", "$1 $2");
            words = Regex.Replace(words, "([a-z0-9])([A-Z])", "$1 $2");
            words = Regex.Replace(words, "[_-]+", " ").Trim();
            return words.Length == 0 ? key : char.ToUpperInvariant(words[0]) + words.Substring(1);
        }
    }
}
