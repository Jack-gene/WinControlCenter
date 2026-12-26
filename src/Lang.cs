using System.Globalization;
using System.Text.RegularExpressions;

namespace WinControlCenter
{
    /// <summary>Two languages, kept side by side where they are used: Chinese on Chinese systems, English elsewhere.</summary>
    static class Lang
    {
        /// <summary>Follows the Windows display language; "--lang zh|en" overrides it.</summary>
        public static bool Chinese = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";

        public static string T(string zh, string en) { return Chinese ? zh : en; }

        /// <summary>Resolves "[[中文|English]]" markers in the XAML.</summary>
        public static string Resolve(string xaml)
        {
            return Regex.Replace(xaml, @"\[\[(.*?)\|(.*?)\]\]", Chinese ? "$1" : "$2");
        }
    }
}
