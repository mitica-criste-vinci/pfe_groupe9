using System.Globalization;
using System.Text;

namespace Kineline.Api.Features.Activities;

/// <summary>Adresse lisible d'une activité : « Pilates Reformer » devient « pilates-reformer ».</summary>
public static class ActivitySlug
{
    public static string From(string name)
    {
        var normalized = name.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var slug = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsAsciiLetterOrDigit(character)) slug.Append(character);
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        }
        return slug.ToString().Trim('-');
    }
}
