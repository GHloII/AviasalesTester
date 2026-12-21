using System.IO;
using System.Text.Json;
using AviasalesTester.Models;
namespace AviasalesTester.Services;
// Загружает, проверяет и сохраняет тесты в формате JSON.
public static class TestStorage
{
    public static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.BasicLatin, System.Text.Unicode.UnicodeRanges.Cyrillic) };
    // Читает и проверяет список тестов из JSON.
    public static List<TestCase> Parse(string json)
    {
        var tests = JsonSerializer.Deserialize<List<TestCase>>(json, JsonOptions) ?? throw new InvalidDataException("Ожидается массив тестов.");
        foreach (var test in tests) Validate(test);
        return tests;
    }
    // Проверяет корректность настроек теста и его проверок.
    public static void Validate(TestCase test)
    {
        if (test == null || string.IsNullOrWhiteSpace(test.Name) || test.Parameters == null || test.Checks == null || test.Checks.Count == 0)
            throw new InvalidDataException("Укажите название, параметры и хотя бы одну проверку.");
        if (!ApiClient.Endpoints.Contains(test.Endpoint)) throw new InvalidDataException("Неизвестный метод API.");
        if (test.Authentication is not ("Key" or "None" or "Invalid")) throw new InvalidDataException("Authentication: Key, None или Invalid.");
        if (test.Parameters.Keys.Any(k => k.Equals("token", StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException("Токен вводится только в настройках.");
        if (test.Parameters.Any(p => string.IsNullOrWhiteSpace(p.Key) || p.Value == null)) throw new InvalidDataException("У параметра должны быть имя и строковое значение.");
        foreach (var c in test.Checks)
        {
            if (c == null || !CheckEngine.Types.Contains(c.Type)) throw new InvalidDataException("Неизвестный тип проверки.");
            if (c.Path == null || c.Expected == null) throw new InvalidDataException("Path и Expected должны быть строками.");
            if (c.Min > c.Max) throw new InvalidDataException("Минимум больше максимума.");
            if (c.Type.EndsWith("Equals")) { using var doc = JsonDocument.Parse(c.Expected); }
        }
    }
    // Загружает тесты из JSON-файла.
    public static async Task<List<TestCase>> LoadAsync(string path) => Parse(await File.ReadAllTextAsync(path));
    // Проверяет и сохраняет тесты в JSON-файл.
    public static async Task SaveAsync(string path, IEnumerable<TestCase> tests)
    {
        var list = tests.ToList();
        foreach (var t in list) Validate(t);
        string temporary = path + ".tmp";
        await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(list, JsonOptions));
        File.Move(temporary, path, true);
    }
}
