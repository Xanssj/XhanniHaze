using System.Globalization;
using System.Text;
using XhanniHaze.Model;

namespace XhanniHaze.Services;

/// <summary>Filtrado puro de elementos del escritorio ignorando mayúsculas y tildes/diacríticos.</summary>
internal static class DesktopSearch
{
    public static List<MenuItemModel> Filter(IReadOnlyList<MenuItemModel> items, string? query)
    {
        if (items == null || items.Count == 0)
            return new List<MenuItemModel>();

        if (string.IsNullOrWhiteSpace(query))
            return new List<MenuItemModel>(items);

        string needle = Normalize(query.Trim());
        if (needle.Length == 0)
            return new List<MenuItemModel>(items);

        var result = new List<MenuItemModel>(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            MenuItemModel item = items[i];
            if (string.IsNullOrEmpty(item.Name)) continue;

            string haystack = Normalize(item.Name);
            if (haystack.Contains(needle, StringComparison.Ordinal))
                result.Add(item);
        }

        return result;
    }

    private static string Normalize(string text)
    {
        string decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        for (int i = 0; i < decomposed.Length; i++)
        {
            char c = decomposed[i];
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }
}
