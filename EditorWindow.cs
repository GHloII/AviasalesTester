using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using AviasalesTester.Models;
using AviasalesTester.Services;
namespace AviasalesTester;
// Позволяет редактировать и проверять тест в формате JSON.
public sealed class EditorWindow : Window
{
    public TestCase? Value { get; private set; }
    // Создаёт окно редактирования и проверки JSON теста.
    public EditorWindow(TestCase test)
    {
        Title = "Редактор тест-кейса"; Width = 850; Height = 740; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var grid = new Grid { Margin = new Thickness(16) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); grid.RowDefinitions.Add(new RowDefinition()); grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var help = new TextBlock { Text = "Type: " + string.Join(", ", CheckEngine.Types) + ".\nPath: data.*.price. Expected — JSON-значение в строке (true, 200, \"MOW\").\nAuthentication: Key / None / Invalid. Даты: {nextMonth}, {nextDate}.\nПустые массивы допустимы: цены поступают из кеша.", TextWrapping = TextWrapping.Wrap }; grid.Children.Add(help);
        var text = new TextBox { Text = JsonSerializer.Serialize(test, TestStorage.JsonOptions), AcceptsReturn = true, AcceptsTab = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new System.Windows.Media.FontFamily("Consolas") }; Grid.SetRow(text, 1); grid.Children.Add(text);
        var save = new Button { Content = "Проверить и сохранить", HorizontalAlignment = HorizontalAlignment.Right };
        save.Click += (_, _) => { try { var value = JsonSerializer.Deserialize<TestCase>(text.Text, TestStorage.JsonOptions) ?? throw new Exception("Пустой тест"); TestStorage.Validate(value); Value = value; DialogResult = true; } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Ошибка JSON"); } };
        Grid.SetRow(save, 2); grid.Children.Add(save); Content = grid;
    }
}
