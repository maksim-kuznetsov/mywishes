namespace MyWishes.Api.Domain;

/// <summary>Способы оформления публичной страницы вишлиста.</summary>
public static class ThemePresets
{
    public const string Minimalism = "minimalism";
    public const string Festive = "festive";
    public const string Warm = "warm";

    public static readonly IReadOnlyList<string> All = [Minimalism, Festive, Warm];

    public static bool IsValid(string value) => All.Contains(value);
}
