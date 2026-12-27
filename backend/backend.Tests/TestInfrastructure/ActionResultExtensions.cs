using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace backend.Tests.TestInfrastructure;

public static class ActionResultExtensions
{
    // te same ustawienia JSON co w Program.cs
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static int Status(this IActionResult result) =>
        Assert.IsAssignableFrom<IStatusCodeActionResult>(result).StatusCode ?? 200;

    // Kontrolery zwracają typy anonimowe, więc treść odpowiedzi oglądamy tak, jak widzi ją frontend – jako JSON.
    public static JsonElement Body(this IActionResult result)
    {
        var value = Assert.IsAssignableFrom<ObjectResult>(result).Value!;
        return JsonSerializer.SerializeToElement(value, value.GetType(), Json);
    }

    public static string Text(this IActionResult result, string property) =>
        result.Body().GetProperty(property).GetString()!;

    // dla listy podzielonej na strony ({ items, totalCount, ... }) bierze wiersze z "items"
    public static string[] Column(this IActionResult result, string property)
    {
        var body = result.Body();
        if (body.ValueKind == JsonValueKind.Object && body.TryGetProperty("items", out var items)) body = items;
        return [.. body.EnumerateArray().Select(e => e.GetProperty(property).GetString()!)];
    }
}
