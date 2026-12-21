using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using AviasalesTester.Models;
namespace AviasalesTester.Services;
// Выполняет тест API и собирает результаты проверок.
public sealed class TestRunner(ApiClient api)
{
    // Запускает тест API и собирает результаты проверок.
    public async Task<TestResult> RunAsync(TestCase test, string key, CancellationToken cancellation)
    {
        var result = new TestResult { Request = "GET " + ApiClient.BuildUrl(test) + "\nAccept: application/json\nAccept-Encoding: gzip, deflate\nX-Access-Token: " + (test.Authentication == "None" ? "(не отправлен)" : "[скрыт]") };
        var watch = Stopwatch.StartNew();
        try
        {
            var (status, body) = await api.SendAsync(test, key, cancellation);
            result.Status = status;
            // Защита от случайного отражения ключа сервером в теле ответа.
            if (!string.IsNullOrEmpty(key)) body = body.Replace(key, "[скрыт]");
            result.Response = body;
            JsonDocument? document = null;
            try { document = JsonDocument.Parse(body); result.Response = JsonSerializer.Serialize(document.RootElement, TestStorage.JsonOptions); } catch (JsonException) { }
            using (document)
            {
                result.Passed = true;
                foreach (var check in test.Checks)
                {
                    var (passed, actual) = CheckEngine.Evaluate(check, status, document?.RootElement);
                    result.Passed &= passed;
                    result.Details.Add($"{(passed ? "✓" : "✗")} {check.Type} {check.Path}: ожидается {check.Expected} / [{check.Min}; {check.Max}]; фактически: {actual}");
                }
                if (test.Authentication == "Key" && status is 401 or 403 or 429)
                {
                    result.Passed = false;
                    result.Details.Add("Ошибка доступа или лимит запросов: контракт параметров не проверен.");
                }
            }
        }
        catch (OperationCanceledException) { result.Details.Add(cancellation.IsCancellationRequested ? "Выполнение отменено." : "Тайм-аут запроса (30 секунд)."); }
        catch (HttpRequestException) { result.Details.Add("Сетевая ошибка: проверьте подключение и доступ к API."); }
        watch.Stop(); result.Milliseconds = watch.ElapsedMilliseconds;
        return result;
    }
}
