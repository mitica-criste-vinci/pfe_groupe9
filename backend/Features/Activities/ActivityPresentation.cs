using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace Kineline.Api.Data.DTOs;

/// <summary>Bloc de la page de présentation : paragraphe, intertitre, liste, citation…</summary>
public sealed class PresentationBlockDto
{
    /// <summary>p, h2, eyebrow (surtitre), lead (phrase d’introduction), list, quote, divider.</summary>
    [Required]
    public string Kind { get; init; } = "";
    public string? Text { get; init; }
    public List<string>? Items { get; init; }
    /// <summary>Listes : « pills » (étiquettes arrondies) ou « bullets » (puces).</summary>
    public string? Style { get; init; }
}

/// <summary>
/// Page de présentation d’une activité, composée librement par le gestionnaire :
/// un titre, une accroche (quelques lignes) et deux colonnes de blocs affichés dans l’ordre.
/// </summary>
public sealed class PresentationDto
{
    public string? Title { get; init; }
    public List<string> Tagline { get; init; } = [];
    public List<PresentationBlockDto> Left { get; init; } = [];
    public List<PresentationBlockDto> Right { get; init; } = [];
}

public static class ActivityPresentation
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> Kinds = ["p", "h2", "eyebrow", "lead", "list", "quote", "divider"];
    private const int MaxBlocks = 60;

    public static string Serialize(PresentationDto presentation) => JsonSerializer.Serialize(Clean(presentation), Json);

    public static PresentationDto? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<PresentationDto>(json, Json); }
        catch (JsonException) { return null; }
    }

    /// <summary>Message d’erreur en français, ou null si la page est valide.</summary>
    public static string? Validate(PresentationDto presentation)
    {
        if (presentation.Title is { Length: > 120 }) return "Le titre ne doit pas dépasser 120 caractères.";
        var tagline = presentation.Tagline.Where(line => !string.IsNullOrWhiteSpace(line)).ToList();
        if (tagline.Count > 4) return "L’accroche compte au maximum 4 lignes.";
        if (tagline.Any(line => line.Length > 200)) return "Chaque ligne d’accroche fait au maximum 200 caractères.";
        var blocks = presentation.Left.Concat(presentation.Right).ToList();
        if (blocks.Count == 0) return "Ajoutez au moins un bloc à la page.";
        if (blocks.Count > MaxBlocks) return $"La page compte au maximum {MaxBlocks} blocs.";
        foreach (var block in blocks)
        {
            if (!Kinds.Contains(block.Kind)) return $"Type de bloc inconnu : « {block.Kind} ».";
            if (block.Kind == "list")
            {
                var items = block.Items?.Where(item => !string.IsNullOrWhiteSpace(item)).ToList() ?? [];
                if (items.Count == 0) return "Une liste doit contenir au moins un élément.";
                if (items.Count > 20 || items.Any(item => item.Length > 300)) return "Une liste compte au maximum 20 éléments de 300 caractères.";
                if (block.Style is not (null or "pills" or "bullets")) return "Style de liste inconnu.";
            }
            else if (block.Kind != "divider")
            {
                if (string.IsNullOrWhiteSpace(block.Text)) return "Un bloc de texte ne peut pas être vide.";
                if (block.Text.Length > 2000) return "Un bloc de texte fait au maximum 2000 caractères.";
            }
        }
        return null;
    }

    /// <summary>Retire les espaces superflus et les champs inutiles selon le type de bloc.</summary>
    private static PresentationDto Clean(PresentationDto presentation) => new()
    {
        Title = string.IsNullOrWhiteSpace(presentation.Title) ? null : presentation.Title.Trim(),
        Tagline = presentation.Tagline.Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Trim()).ToList(),
        Left = presentation.Left.Select(CleanBlock).ToList(),
        Right = presentation.Right.Select(CleanBlock).ToList()
    };

    private static PresentationBlockDto CleanBlock(PresentationBlockDto block) => block.Kind switch
    {
        "divider" => new() { Kind = "divider" },
        "list" => new()
        {
            Kind = "list",
            Style = block.Style ?? "bullets",
            Items = block.Items!.Where(item => !string.IsNullOrWhiteSpace(item)).Select(item => item.Trim()).ToList()
        },
        _ => new() { Kind = block.Kind, Text = block.Text!.Trim() }
    };
}
