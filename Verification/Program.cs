using System.Text.Json;
using AviasalesTester.Models;
using AviasalesTester.Services;

int count = 0;
// Проверяет условие и учитывает успешную проверку.
void Assert(bool condition, string name) { if (!condition) throw new Exception(name); count++; Console.WriteLine("OK " + name); }
using var doc = JsonDocument.Parse("""{"success":true,"data":[{"price":10,"transfers":0},{"price":20,"transfers":0}],"empty":[],"bad":[{"price":5},{}]}""");
// Выполняет проверку на примере JSON-ответа.
bool Eval(Check c) => CheckEngine.Evaluate(c, 200, doc.RootElement).Passed;
Assert(Eval(new() { Type="Status", Expected="200" }), "HTTP 200");
Assert(!Eval(new() { Type="Status", Expected="404" }), "Неверный статус");
Assert(Eval(new() { Type="Equals", Path="success", Expected="true" }), "JSON boolean");
Assert(!Eval(new() { Type="Equals", Path="success", Expected="\"true\"" }), "Различие типов");
Assert(Eval(new() { Type="ArrayCount", Path="data", Min=2, Max=2 }), "Длина массива");
Assert(!Eval(new() { Type="ArrayCount", Path="data", Min=0, Max=1 }), "Превышение лимита");
Assert(Eval(new() { Type="EachRange", Path="data.*.price", Min=10, Max=20 }), "Границы диапазона");
Assert(!Eval(new() { Type="EachRange", Path="data.*.price", Min=11, Max=20 }), "Вне диапазона");
Assert(!Eval(new() { Type="EachExists", Path="bad.*.price" }), "Отсутствующее поле одного элемента");
Assert(Eval(new() { Type="EachExists", Path="empty.*.price" }), "Пустая коллекция");
Assert(!Eval(new() { Type="EachExists", Path="missing.*.price" }), "Отсутствующая коллекция");
Assert(!CheckEngine.Evaluate(new() { Type="Exists", Path="success" }, 200, null).Passed, "Не JSON");
var source = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../TestCases.json"));
var tests = await TestStorage.LoadAsync(source);
Assert(tests.Count >= 12, "Загрузка исходных тестов");
var temporary = Path.GetTempFileName();
try { await TestStorage.SaveAsync(temporary, tests); Assert((await TestStorage.LoadAsync(temporary)).Count == tests.Count, "Сохранение и повторная загрузка"); } finally { File.Delete(temporary); }
bool rejected = false;
try { TestStorage.Validate(new() { Parameters = new() { ["token"]="secret" }, Checks=[new()] }); } catch { rejected=true; }
Assert(rejected, "Запрет токена в JSON");
Assert(!ApiClient.BuildUrl(tests[4]).Contains("{nextMonth}"), "Подстановка даты");
Assert(!JsonSerializer.Serialize(tests).Contains("Milliseconds"), "Результаты не сохраняются");
// Проверяет пример ответа по правилам указанного теста.
bool CasePasses(int id, string body)
{
    using var answer = JsonDocument.Parse(body);
    return tests[id - 1].Checks.All(c => CheckEngine.Evaluate(c, id >= 13 ? 400 : 200, answer.RootElement).Passed);
}
Assert(!CasePasses(1, """{"success":true,"data":[{"origin":"MOW","destination":"DXB","price":20}],"currency":"usd"}"""), "Неверное направление и валюта");
Assert(!CasePasses(4, """{"success":true,"data":{},"currency":"rub"}"""), "Объект вместо массива");
Assert(!CasePasses(8, """{"success":true,"data":[{"origin":"MOW","destination":"LED","price":10},{"origin":"MOW","destination":"LED","price":20}],"currency":"rub"}"""), "Повтор направления");
Assert(!CasePasses(13, """{"success":false,"error":null}"""), "Ошибка null");
Assert(!CasePasses(7, """{"success":true,"data":[{"origin":"MOW","price":20},{"origin":"MOW","price":10}],"currency":"rub"}"""), "Нарушение сортировки");
Assert(CasePasses(1, """{"success":true,"data":[{"origin":"MOW","destination":"LED","price":20}],"currency":"rub"}"""), "Корректный пример маршрута");
Assert(CasePasses(4, """{"success":true,"data":[],"currency":"rub"}"""), "Пустой массив по контракту");
Assert(CasePasses(13, """{"success":false,"error":"validation error"}"""), "Непустое сообщение об ошибке");
Console.WriteLine($"Проверок: {count}. Это локальные проверки, не запросы к API.");

