using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using AviasalesTester.Models;
using AviasalesTester.Services;
namespace AviasalesTester;
// Управляет главным окном, списком тестов и их запуском.
public partial class MainWindow : Window
{
    private List<TestCase> tests = new();
    private readonly ApiClient api = new();
    private string key = "";
    private string filePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AviasalesTester", "TestCases.json");
    private CancellationTokenSource? cancellation;
    // Создаёт главное окно и загружает тесты при открытии.
    public MainWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
                if (!File.Exists(filePath)) File.Copy(Path.Combine(AppContext.BaseDirectory, "TestCases.json"), filePath);
                tests = await TestStorage.LoadAsync(filePath); Refresh();
            }
            catch (Exception ex) { ShowError(ex); }
        };
        Closed += (_, _) => { cancellation?.Cancel(); api.Dispose(); key = ""; };
    }
    private TestCase? Selected => TestList.SelectedItem as TestCase;
    // Проверяет, можно ли изменять тесты во время выполнения.
    private bool CanEdit() => cancellation == null;
    // Обновляет список тестов и сводку результатов.
    private void Refresh(TestCase? selected = null)
    {
        TestList.ItemsSource = null; TestList.ItemsSource = tests;
        TestList.SelectedItem = selected ?? tests.FirstOrDefault();
        Summary.Text = $"Всего: {tests.Count}   •   Passed: {tests.Count(t => t.Result?.Passed == true)}   •   Failed: {tests.Count(t => t.Result?.Passed == false)}   •   Не запускались: {tests.Count(t => t.Result == null)}\nФайл: {filePath}";
    }
    // Показывает данные и результаты выбранного теста.
    private void Selection_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        var t = Selected;
        TestInfo.Text = t == null ? "" : $"{t.Name}\n{(t.Negative ? "Негативный" : "Позитивный")} тест\n{t.Description}\n\nGET {ApiClient.BuildUrl(t)}\n\n" + JsonSerializer.Serialize(t.Parameters, TestStorage.JsonOptions);
        ExpectedView.Text = t == null ? "" : JsonSerializer.Serialize(t.Checks, TestStorage.JsonOptions);
        Comparison.Text = t?.Result == null ? "Тест ещё не запускался. Ожидаемые проверки доступны на соседней вкладке." : t.Result.Summary + "\n\n" + string.Join("\n\n", t.Result.Details);
        RequestView.Text = t?.Result?.Request ?? ""; ResponseView.Text = t?.Result?.Response ?? "";
    }
    // Открывает редактор и сохраняет новый или изменённый тест.
    private async Task EditAsync(bool create)
    {
        if (!CanEdit() || (!create && Selected == null)) return;
        var original = Selected;
        var editor = new EditorWindow(create ? new TestCase { Checks = [new Check()] } : original!) { Owner = this };
        if (editor.ShowDialog() != true) return;
        var updated = tests.ToList();
        if (create) updated.Add(editor.Value!); else updated[updated.IndexOf(original!)] = editor.Value!;
        await TestStorage.SaveAsync(filePath, updated); tests = updated; Refresh(editor.Value);
    }
    // Открывает создание теста.
    private async void New_Click(object sender, RoutedEventArgs e) { try { await EditAsync(true); } catch (Exception ex) { ShowError(ex); } }
    // Открывает редактирование выбранного теста.
    private async void Edit_Click(object sender, RoutedEventArgs e) { try { await EditAsync(false); } catch (Exception ex) { ShowError(ex); } }
    // После подтверждения удаляет выбранный тест.
    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (!CanEdit() || Selected == null) return;
        if (MessageBox.Show(this, "Удалить выбранный тест?", "Удаление", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        try { var updated = tests.Where(t => t != Selected).ToList(); await TestStorage.SaveAsync(filePath, updated); tests = updated; Refresh(); } catch (Exception ex) { ShowError(ex); }
    }
    // Открывает выбранный JSON-файл с тестами.
    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        if (!CanEdit()) return;
        var dialog = new OpenFileDialog { Filter = "Тест-кейсы JSON|*.json" };
        if (dialog.ShowDialog() != true) return;
        try { var loaded = await TestStorage.LoadAsync(dialog.FileName); tests = loaded; filePath = dialog.FileName; Refresh(); } catch (Exception ex) { ShowError(ex); }
    }
    // Сохраняет тесты в выбранный файл.
    private async void SaveAs_Click(object sender, RoutedEventArgs e)
    {
        if (!CanEdit()) return;
        var dialog = new SaveFileDialog { Filter = "Тест-кейсы JSON|*.json", FileName = "TestCases.json" };
        if (dialog.ShowDialog() != true) return;
        try { await TestStorage.SaveAsync(dialog.FileName, tests); filePath = dialog.FileName; Refresh(Selected); } catch (Exception ex) { ShowError(ex); }
    }
    // Сохраняет сводку и подробные результаты тестов в текстовый файл.
    private async void ExportResults_Click(object sender, RoutedEventArgs e)
    {
        if (!CanEdit()) { MessageBox.Show(this, "Дождитесь окончания тестов или остановите выполнение."); return; }
        if (!tests.Any(t => t.Result != null)) { MessageBox.Show(this, "Сначала запустите хотя бы один тест."); return; }
        var dialog = new SaveFileDialog { Filter = "Текстовый отчёт|*.txt", DefaultExt = ".txt", AddExtension = true, FileName = $"AviasalesResults_{DateTime.Now:yyyyMMdd_HHmmss}.txt" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var report = new System.Text.StringBuilder();
            report.AppendLine("Результаты тестирования Aviasales API");
            report.AppendLine($"Дата сохранения: {DateTime.Now:dd.MM.yyyy HH:mm:ss}");
            report.AppendLine($"Всего: {tests.Count}; Passed: {tests.Count(t => t.Result?.Passed == true)}; Failed: {tests.Count(t => t.Result?.Passed == false)}; без результата: {tests.Count(t => t.Result == null)}");
            foreach (var test in tests)
            {
                report.AppendLine(new string('=', 70));
                report.AppendLine(test.Name);
                report.AppendLine(test.Description);
                report.AppendLine($"Тип: {(test.Negative ? "Негативный" : "Позитивный")}; метод: {test.Endpoint}");
                var result = test.Result;
                if (result == null) { report.AppendLine("Результат отсутствует."); continue; }
                report.AppendLine(result.Summary);
                report.AppendLine("Проверки:");
                foreach (var detail in result.Details) report.AppendLine(detail);
                report.AppendLine("HTTP-запрос:");
                report.AppendLine(result.Request);
                report.AppendLine("Ответ:");
                report.AppendLine(result.Response);
            }
            string content = report.ToString();
            if (!string.IsNullOrEmpty(key)) content = content.Replace(key, "[скрыт]");
            await File.WriteAllTextAsync(dialog.FileName, content, new System.Text.UTF8Encoding(true));
            MessageBox.Show(this, "Результаты сохранены в файл.", "Экспорт результатов");
        }
        catch (Exception ex) { ShowError(ex); }
    }
    // Открывает настройки API-ключа.
    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (!CanEdit()) return;
        var window = new Window { Owner = this, Title = "Настройки доступа", Width = 480, Height = 230, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
        var panel = new System.Windows.Controls.StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new System.Windows.Controls.TextBlock { Text = "API-ключ Travelpayouts (только в памяти до закрытия)", TextWrapping = TextWrapping.Wrap });
        var password = new System.Windows.Controls.PasswordBox { Password = key, Margin = new Thickness(0, 15, 0, 15), Padding = new Thickness(8) }; panel.Children.Add(password);
        var button = new System.Windows.Controls.Button { Content = "Применить" }; button.Click += (_, _) => { key = password.Password.Trim(); window.Close(); }; panel.Children.Add(button); window.Content = panel; window.ShowDialog();
    }
    // Запускает выбранный тест или серию тестов.
    private async Task RunAsync(bool all)
    {
        if (cancellation != null) return;
        var queue = all ? tests.ToList() : Selected == null ? new List<TestCase>() : new List<TestCase> { Selected };
        if (queue.Any(t => t.Authentication == "Key") && string.IsNullOrWhiteSpace(key)) { MessageBox.Show(this, "Введите API-ключ в настройках."); return; }
        cancellation = new CancellationTokenSource(); CancelButton.IsEnabled = true;
        var selected = Selected;
        try
        {
            foreach (var t in queue) t.Result = null;
            foreach (var t in queue)
            {
                cancellation.Token.ThrowIfCancellationRequested();
                t.Result = await new TestRunner(api).RunAsync(t, key, cancellation.Token);
                Refresh(selected);
                if (t.Result.Status == 429) { Summary.Text += "\nЛимит API (429): серия остановлена."; break; }
                if (t != queue.Last()) await Task.Delay(1500, cancellation.Token);
            }
        }
        catch (OperationCanceledException) { Summary.Text += "\nСерия остановлена пользователем."; }
        catch (Exception ex) { ShowError(ex); }
        finally { cancellation.Dispose(); cancellation = null; CancelButton.IsEnabled = false; }
    }
    // Запускает выбранный тест.
    private async void Run_Click(object sender, RoutedEventArgs e) => await RunAsync(false);
    // Запускает все тесты.
    private async void RunAll_Click(object sender, RoutedEventArgs e) => await RunAsync(true);
    // Отменяет выполнение тестов.
    private void Cancel_Click(object sender, RoutedEventArgs e) => cancellation?.Cancel();
    // Показывает сообщение об ошибке.
    private void ShowError(Exception ex) => MessageBox.Show(this, ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
}
