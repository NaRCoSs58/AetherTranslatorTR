using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using BethesdaTrTranslator.Core.Games;

namespace BethesdaTrTranslator.App;

/// <summary>Mod kategorisi, arama, süzme ve Türkçe oranı.</summary>
public sealed partial class ModLibraryWindow
{
    private const string AllCategories = "Tüm kategoriler";

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ModClass> AutoClasses = new(StringComparer.OrdinalIgnoreCase);
    private readonly TextBox _search = new() { MinWidth = 160, Margin = new Thickness(8, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Mod ara" };
    private readonly ComboBox _categoryBox = new() { MinWidth = 150, Margin = new Thickness(8, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
    private Dictionary<string, ModTurkishShare.Count>? _share;
    private bool _fillingCategories;

    private void AddCategoryControls(Panel buttons)
    {
        _search.TextChanged += (_, _) => ApplyFilter();
        _categoryBox.Items.Add(AllCategories);
        _categoryBox.SelectedIndex = 0;
        _categoryBox.SelectionChanged += (_, _) => { if (!_fillingCategories) ApplyFilter(); };
        buttons.Children.Add(_search);
        buttons.Children.Add(_categoryBox);
        buttons.Children.Add(MakeButton("Türkçe yüzdesini ölç", async (s, _) =>
        {
            var button = (Button)s;
            if (_gameType is not { } game) return;
            button.IsEnabled = false;
            button.Content = "Ölçülüyor...";
            try
            {
                if (await Task.Run(() => ModTurkishShare.Measure(game))) { _share = null; Redraw(); }
                else MessageBox.Show(this, "Oyun bulunamadı.", Title);
            }
            catch (Exception ex) { MessageBox.Show(this, "Ölçülemedi: " + ex.Message, Title); }
            finally { button.IsEnabled = true; button.Content = "Türkçe yüzdesini ölç"; }
        }));
    }

    private static ModClass ClassOf(Card c)
    {
        var auto = AutoClasses.GetOrAdd(c.Mod.SelectionKey, _ => Detect(c));
        return ModCategoryStore.Apply(c.Mod.SelectionKey, auto);
    }

    private static ModClass Detect(Card c)
    {
        string root = c.Meta.ModDirectory.Length > 0 ? c.Meta.ModDirectory : c.Mod.Directory;
        var files = c.Meta.PluginFiles.Select(p => Path.IsPathRooted(p) || root.Length == 0 ? p : Path.Combine(root, p)).ToList();
        if (c.Mod.PluginPath.Length > 0 && !files.Any(f => File.Exists(f))) files.Add(c.Mod.PluginPath);
        var summaries = files.Where(File.Exists).Select(ModClassifier.ReadRecords).Where(s => s != null).Select(s => s!).ToList();
        return ModClassifier.Classify(c.Meta.CategoryLabel, c.Meta.CategoryIsGuess, summaries, files.Select(f => Path.GetFileName(f)).ToList());
    }

    private string ShareText(Card c)
    {
        _share ??= _gameType is { } game ? ModTurkishShare.Load(game) : new();
        var names = c.Meta.PluginFiles.Append(c.Mod.PluginPath).Select(p => Path.GetFileName(p))
            .Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase);
        int turkish = 0, other = 0;
        foreach (string name in names)
            if (_share.TryGetValue(name, out var count)) { turkish += count.Turkish; other += count.Other; }
        return ModTurkishShare.Percent(turkish, other) is int percent
            ? $"Türkçe (tahmini): %{percent}" + (other > 0 ? $" • {other} satır Türkçe görünmüyor" : string.Empty)
            : "Türkçe oranı: ölçülmedi";
    }

    private void AddCategoryLines(Panel text, Card card)
    {
        var cls = ClassOf(card);
        string name = cls.SubCategory.Length > 0 && cls.SubCategory != ModClassifier.Unknown ? $"{cls.Category} > {cls.SubCategory}" : cls.Category;
        text.Children.Add(Line($"Kategori: {name}" + (cls.Parent.Length > 0 ? $" • Ana mod: {cls.Parent}" : string.Empty), "#C7D2FE"));
        if (cls.Purpose.Length > 0) text.Children.Add(new TextBlock { Text = cls.Purpose, FontSize = 12, Foreground = Brush("#94A3B8"), TextWrapping = TextWrapping.Wrap });
        text.Children.Add(Line(ShareText(card), "#FCD34D"));
        var edit = MakeButton("Kategoriyi değiştir", (_, _) => EditCategory(card));
        edit.HorizontalAlignment = HorizontalAlignment.Left;
        edit.Margin = new Thickness(0, 2, 0, 2);
        text.Children.Add(edit);
    }

    private void EditCategory(Card card)
    {
        var cls = ClassOf(card);
        var category = new ComboBox { IsEditable = true, Text = cls.Category, Margin = new Thickness(0, 2, 0, 8) };
        foreach (string c in _shown.Select(x => ClassOf(x).Category).Distinct().OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)) category.Items.Add(c);
        var sub = new TextBox { Text = cls.SubCategory, Margin = new Thickness(0, 2, 0, 8) };
        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = "Kategori" });
        panel.Children.Add(category);
        panel.Children.Add(new TextBlock { Text = "Alt dal" });
        panel.Children.Add(sub);
        var dialog = new Window { Title = card.Title, Owner = this, Width = 360, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = panel };
        void Save(ModCategoryStore.Choice? choice) { ModCategoryStore.Set(card.Mod.SelectionKey, choice); dialog.Close(); Redraw(); }
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        row.Children.Add(MakeButton("Otomatiğe dön", (_, _) => Save(null)));
        row.Children.Add(MakeButton("Kaydet", (_, _) => { if (category.Text.Trim().Length > 0) Save(new ModCategoryStore.Choice(category.Text.Trim(), sub.Text.Trim())); }));
        panel.Children.Add(row);
        dialog.ShowDialog();
    }

    private void Redraw()
    {
        var cards = _shown;
        _shown = new();
        _cards.Children.Clear();
        _ = ShowAsync(cards, _generation);
    }

    private void FillCategories()
    {
        var names = _shown.Select(c => ClassOf(c).Category).Distinct().OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToList();
        string selected = _categoryBox.SelectedItem as string ?? AllCategories;
        _fillingCategories = true;
        _categoryBox.Items.Clear();
        _categoryBox.Items.Add(AllCategories);
        foreach (string n in names) _categoryBox.Items.Add(n);
        _categoryBox.SelectedItem = names.Contains(selected) ? selected : AllCategories;
        _fillingCategories = false;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        string query = _search.Text.Trim();
        string category = _categoryBox.SelectedItem as string ?? AllCategories;
        for (int i = 0; i < _cards.Children.Count && i < _shown.Count; i++)
        {
            var c = _shown[i];
            bool show = (query.Length == 0 || (c.Title + " " + c.Original).Contains(query, StringComparison.CurrentCultureIgnoreCase))
                        && (category == AllCategories || ClassOf(c).Category == category);
            _cards.Children[i].Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
