using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.App;

/// <summary>
/// Program dilini çizilen yazılarda değiştirir: kod ve XAML Türkçe kalır, ekrandaki TextBlock'un yazısı arayuz.tsv'den gelir.
/// Türkçe seçiliyken hiçbir yazıya dokunulmaz. Çeviri tablosundaki oyun metinleri (DataGrid) hariçtir.
/// </summary>
internal static class UiLanguage
{
    private sealed class Seen { public string Source = "", Shown = ""; }

    private static readonly ConditionalWeakTable<DependencyObject, Seen> Known = new();
    private static readonly List<WeakReference<TextBlock>> Blocks = new();
    private static DispatcherTimer? _sweep;

    /// <summary>Denemede Windows dili yerine geçer.</summary>
    internal static CultureInfo? Windows { get; set; }
    public static string Current { get; private set; } = UiTexts.Turkish;
    /// <summary>Karşılığı bulunamayan program yazıları (yalnız önizlemede yazılır).</summary>
    public static HashSet<string> Missing { get; } = new(StringComparer.Ordinal);

    public static void Start(string preference)
    {
        EventManager.RegisterClassHandler(typeof(TextBlock), FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler((s, _) => Track((TextBlock)s)));
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler((s, _) => Apply((Window)s, Window.TitleProperty)));
        Use(preference);
    }

    public static void Use(string preference)
    {
        Current = UiTexts.Default.Resolve(preference, Windows ?? CultureInfo.CurrentUICulture);
        Sweep();
        if (Application.Current == null) return;
        foreach (Window w in Application.Current.Windows) Apply(w, Window.TitleProperty);
        _sweep ??= new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => Sweep(), Application.Current.Dispatcher);
        _sweep.IsEnabled = Current != UiTexts.Turkish;
    }

    public static string T(string text) => UiTexts.Default.Find(text, Current) ?? text;

    /// <summary>Menü ve ayar listesi: kod, ad. Yarım dil yüzdesiyle yazılır.</summary>
    public static IReadOnlyList<(string Code, string Name)> Choices()
    {
        var list = new List<(string, string)> { (UiTexts.Auto, "Otomatik (Windows dili) / Automatic") };
        foreach (string code in UiTexts.Default.Languages)
        {
            string name = CultureInfo.GetCultureInfo(code).NativeName;
            name = char.ToUpper(name[0], CultureInfo.GetCultureInfo(code)) + name[1..];
            double share = UiTexts.Default.Share(code);
            list.Add((code, share >= UiTexts.ReadyShare ? $"{name} ({code})" : $"{name} ({code}, %{share * 100:0})"));
        }
        return list;
    }

    private static void Track(TextBlock block)
    {
        if (!Known.TryGetValue(block, out _))
        {
            Known.Add(block, new Seen());
            Blocks.Add(new WeakReference<TextBlock>(block));
        }
        if (Current != UiTexts.Turkish) Apply(block);
    }

    private static void Sweep()
    {
        for (int i = Blocks.Count - 1; i >= 0; i--)
            if (Blocks[i].TryGetTarget(out TextBlock? b)) Apply(b); else Blocks.RemoveAt(i);
    }

    private static void Apply(TextBlock block)
    {
        // Parçalı yazıda (Run) tek tek; düz yazıda doğrudan Text.
        var runs = LogicalTreeHelper.GetChildren(block).OfType<Inline>().ToList();
        if (runs.Count == 0) { Apply(block, TextBlock.TextProperty); return; }
        foreach (Inline i in runs) Apply(i);
    }

    private static void Apply(Inline inline)
    {
        if (inline is Run run) Apply(run, Run.TextProperty);
        else if (inline is Span span) foreach (Inline child in span.Inlines.ToList()) Apply(child);
    }

    private static void Apply(DependencyObject target, DependencyProperty property)
    {
        string now = target.GetValue(property) as string ?? "";
        if (now.Length == 0) return;
        Seen seen = Known.GetOrCreateValue(target);
        if (now != seen.Shown) seen.Source = now;
        string next = seen.Source;
        if (Current != UiTexts.Turkish && UiTexts.Default.Find(seen.Source, Current) is { } other)
        {
            if (!InTable(target))
            {
                next = other;
                if (App.IsPreview && other.Any(c => "ğşıİĞŞ".Contains(c))) Missing.Add("yarım: " + seen.Source);
            }
        }
        else if (App.IsPreview && Current != UiTexts.Turkish && seen.Source.Any(char.IsLetter) && !InTable(target)) Missing.Add((seen.Source.Any(c => "ğşıİĞŞçÇöÖüÜ".Contains(c)) ? "" : "bak: ") + seen.Source);
        seen.Shown = next;
        if (next != now) target.SetCurrentValue(property, next);
    }

    private static bool InTable(DependencyObject? d)
    {
        for (; d != null; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is DataGridCell) return true;
        return false;
    }
}