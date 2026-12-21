using System.Net;
using System.Net.Http;
using AviasalesTester.Models;
namespace AviasalesTester.Services;
// Формирует и отправляет HTTP-запросы к API Aviasales.
public sealed class ApiClient : IDisposable
{
    public static readonly string[] Endpoints = ["prices_for_dates", "grouped_prices", "get_latest_prices"];
    private readonly HttpClient client = new(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(30) };
    // Подставляет в строку дату следующего месяца.
    public static string Expand(string value) => value.Replace("{nextMonth}", DateTime.UtcNow.AddMonths(1).ToString("yyyy-MM")).Replace("{nextDate}", DateTime.UtcNow.AddMonths(1).ToString("yyyy-MM-dd"));
    // Формирует адрес API с параметрами теста.
    public static string BuildUrl(TestCase test) => "https://api.travelpayouts.com/aviasales/v3/" + test.Endpoint + "?" + string.Join("&", test.Parameters.Select(p => Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(Expand(p.Value))));
    // Отправляет запрос к API и возвращает статус и тело ответа.
    public async Task<(int Status, string Body)> SendAsync(TestCase test, string key, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, BuildUrl(test));
        request.Headers.Accept.ParseAdd("application/json");
        if (test.Authentication != "None") request.Headers.Add("X-Access-Token", test.Authentication == "Invalid" ? "invalid-training-token" : key);
        using var response = await client.SendAsync(request, cancellation);
        return ((int)response.StatusCode, await response.Content.ReadAsStringAsync(cancellation));
    }
    // Освобождает HTTP-клиент.
    public void Dispose() => client.Dispose();
}
