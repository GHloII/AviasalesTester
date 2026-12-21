using System.Text.Json.Serialization;
namespace AviasalesTester.Models;
// Хранит параметры запроса, проверки и результат одного теста.
public class TestCase
{
    public string Name { get; set; } = "Новый тест";
    public string Description { get; set; } = "";
    public bool Negative { get; set; }
    public string Endpoint { get; set; } = "prices_for_dates";
    public string Authentication { get; set; } = "Key";
    public Dictionary<string, string> Parameters { get; set; } = new();
    public List<Check> Checks { get; set; } = new();
    [JsonIgnore] public TestResult? Result { get; set; }
}
// Описывает правило проверки ответа и ожидаемые значения.
public class Check
{
    public string Type { get; set; } = "Exists";
    public string Path { get; set; } = "success";
    public string Expected { get; set; } = "true";
    public double Min { get; set; }
    public double Max { get; set; } = double.MaxValue;
}
// Хранит ответ API, время выполнения и итоги проверок теста.
public class TestResult
{
    public string Request { get; set; } = "";
    public string Response { get; set; } = "";
    public int? Status { get; set; }
    public long Milliseconds { get; set; }
    public bool Passed { get; set; }
    public List<string> Details { get; set; } = new();
    public string Summary => $"{(Passed ? "Passed" : "Failed")} • HTTP {Status?.ToString() ?? "—"} • {Milliseconds} мс";
}
