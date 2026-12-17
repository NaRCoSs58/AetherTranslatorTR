using System.Windows;
using System.Windows.Media;

namespace BethesdaTrTranslator.App;

/// <summary>Vektör (HD, çözünürlükten bağımsız) buton ikonu — rengi butonun Foreground'undan (oyun temasından) gelir.</summary>
public static class ButtonIcon
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.RegisterAttached(
        "Data", typeof(Geometry), typeof(ButtonIcon), new FrameworkPropertyMetadata(null));

    public static Geometry? GetData(DependencyObject d) => (Geometry?)d.GetValue(DataProperty);
    public static void SetData(DependencyObject d, Geometry? value) => d.SetValue(DataProperty, value);
}
