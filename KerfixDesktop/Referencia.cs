using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KerfixDesktop.Models;
using KerfixDesktop.Services;

namespace KerfixDesktop;

public sealed class Referencia : Border
{
    public bool Foto { get; set; }
    public static readonly DependencyProperty EtiquetaProperty = DependencyProperty.Register(
        nameof(Etiqueta), typeof(string), typeof(Referencia), new PropertyMetadata("", (d, _) => ((Referencia)d).Actualizar()));
    public string Etiqueta { get => (string)GetValue(EtiquetaProperty); set => SetValue(EtiquetaProperty, value); }
    private int version;

    public Referencia()
    {
        Width = Height = 32;
        CornerRadius = new CornerRadius(8);
        Background = new SolidColorBrush(Color.FromRgb(231,240,255));
        Margin = new Thickness(0,0,7,0);
        IsVisibleChanged += (_, _) => Actualizar();
        DataContextChanged += (_, _) => Actualizar();
    }

    private async void Actualizar()
    {
        int actual = ++version;
        if (!IsVisible) return;
        string texto = Etiqueta ?? "";
        string simbolo = texto.ToLowerInvariant() switch
        {
            var t when t.Contains("notebook") || t.Contains("laptop") => "\uE7F8",
            var t when t.Contains("impres") => "\uE749",
            var t when t.Contains("monitor") || t.Contains("pc ") || t.Contains("all-in") => "\uE7F4",
            var t when t.Contains("celular") || t.Contains("teléfono") => "\uE8EA",
            var t when t.Contains("ram") || t.Contains("placa") => "\uE950",
            var t when t.Contains("ssd") || t.Contains("disco") => "\uEDA2",
            var t when t.Contains("instala") || t.Contains("software") => "\uE896",
            var t when t.Contains("diagn") => "\uE721",
            var t when t.Contains("limpieza") => "\uE894",
            _ => Foto ? "\uE7B8" : "\uE90F"
        };
        Child = new TextBlock { Text = simbolo, FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 17, Foreground = (Brush)FindResource("Azul"),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        ToolTip = texto;
        if (!Foto) return;
        var consulta = DataContext switch
        {
            Repuesto r => ImagenesProducto.Modelo($"{r.TipoRepuesto} {r.Especificacion}"),
            ProductoVenta p => ImagenesProducto.Modelo(p.Nombre),
            _ => null
        };
        if (consulta == null) return;
        var resultado = await ImagenesProducto.Buscar(consulta);
        if (version != actual || resultado == null) return;
        Child = new Image { Source = resultado.Miniatura, Stretch = Stretch.Uniform };
        ToolTip = new StackPanel
        {
            Children =
            {
                new Image { Source = resultado.Miniatura, Width = 200, Height = 150 },
                new TextBlock { Text = resultado.Credito, TextWrapping = TextWrapping.Wrap, MaxWidth = 350 }
            }
        };
    }
}
