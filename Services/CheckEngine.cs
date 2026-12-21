using System.Text.Json;
using AviasalesTester.Models;
namespace AviasalesTester.Services;
// Проверяет HTTP-статус и содержимое JSON-ответа по заданным правилам.
public static class CheckEngine
{
    public static readonly string[] Types = ["Status", "StatusRange", "Exists", "Equals", "Range", "ArrayCount", "EachExists", "EachEquals", "EachRange", "Object", "NonEmptyString", "EachNonEmptyString", "EachUnique", "EachAscending"];
    // Находит элементы JSON по пути, поддерживая символ *.
    public static List<JsonElement> Select(JsonElement node, string path)
    {
        var nodes = new List<JsonElement> { node };
        if (string.IsNullOrEmpty(path) || path == "$") return nodes;
        foreach (string part in path.Split('.'))
        {
            var next = new List<JsonElement>();
            foreach (var n in nodes)
            {
                if (part == "*")
                {
                    if (n.ValueKind == JsonValueKind.Array) next.AddRange(n.EnumerateArray());
                    else if (n.ValueKind == JsonValueKind.Object) next.AddRange(n.EnumerateObject().Select(p => p.Value));
                }
                else if (n.ValueKind == JsonValueKind.Object && n.TryGetProperty(part, out var value)) next.Add(value);
            }
            nodes = next;
        }
        return nodes;
    }
    // Сравнивает JSON-значение с ожидаемым.
    private static bool Equal(JsonElement value, string expected)
    {
        using var doc = JsonDocument.Parse(expected);
        return JsonElement.DeepEquals(value, doc.RootElement);
    }
    // Проверяет, входит ли число в заданный диапазон.
    private static bool InRange(JsonElement value, Check c) => value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double n) && n >= c.Min && n <= c.Max;
    // Проверяет, что значение является непустой строкой.
    private static bool NonEmptyString(JsonElement value) => value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString());
    // Выполняет проверку статуса или содержимого ответа.
    public static (bool Passed, string Actual) Evaluate(Check c, int status, JsonElement? root)
    {
        if (c.Type == "Status") return (status.ToString() == c.Expected, status.ToString());
        if (c.Type == "StatusRange") return (status >= c.Min && status <= c.Max, status.ToString());
        if (root == null) return (false, "Ответ не является JSON");
        // Each проверяет каждый элемент коллекции, включая отсутствие поля у одного из элементов.
        if (c.Type.StartsWith("Each"))
        {
            int split = c.Path.IndexOf(".*.", StringComparison.Ordinal);
            if (split < 0) return (false, "Ожидается путь collection.*.field");
            var containers = Select(root.Value, c.Path[..split]);
            if (containers.Count != 1 || containers[0].ValueKind is not (JsonValueKind.Array or JsonValueKind.Object)) return (false, "Нет коллекции");
            var items = Select(containers[0], "*");
            var seen = new HashSet<string>();
            double previous = double.NegativeInfinity;
            foreach (var item in items)
            {
                var values = Select(item, c.Path[(split + 3)..]);
                if (values.Count != 1) return (false, "В элементе отсутствует поле");
                if (c.Type == "EachEquals" && !Equal(values[0], c.Expected)) return (false, values[0].GetRawText());
                if (c.Type == "EachRange" && !InRange(values[0], c)) return (false, values[0].GetRawText());
                if (c.Type == "EachNonEmptyString" && !NonEmptyString(values[0])) return (false, "Ожидается непустая строка");
                if (c.Type == "EachUnique" && (!NonEmptyString(values[0]) || !seen.Add(values[0].GetString()!))) return (false, "Повторяющееся или пустое значение: " + values[0].GetRawText());
                if (c.Type == "EachAscending")
                {
                    if (values[0].ValueKind != JsonValueKind.Number || !values[0].TryGetDouble(out double number) || number < previous) return (false, "Нарушена сортировка по возрастанию");
                    previous = number;
                }
            }
            return (true, $"Проверено элементов: {items.Count}" + (items.Count == 0 ? " (пустой кеш; свойства элементов не проверялись)" : ""));
        }
        var found = Select(root.Value, c.Path);
        string actual = string.Join(", ", found.Select(x => x.GetRawText()));
        bool ok = c.Type switch
        {
            "Exists" => found.Count > 0,
            "NonEmptyString" => found.Count == 1 && NonEmptyString(found[0]),
            "Equals" => found.Count == 1 && Equal(found[0], c.Expected),
            "Range" => found.Count == 1 && InRange(found[0], c),
            "Object" => found.Count == 1 && found[0].ValueKind == JsonValueKind.Object,
            "ArrayCount" => found.Count == 1 && found[0].ValueKind == JsonValueKind.Array && found[0].GetArrayLength() >= c.Min && found[0].GetArrayLength() <= c.Max,
            _ => false
        };
        return (ok, c.Type == "ArrayCount" && found.Count == 1 && found[0].ValueKind == JsonValueKind.Array ? $"Элементов: {found[0].GetArrayLength()}" : actual.Length > 300 ? actual[..300] + "…" : actual);
    }
}
