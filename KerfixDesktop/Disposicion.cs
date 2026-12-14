using System.Windows;
using System.Windows.Controls;

namespace KerfixDesktop;

public static class Disposicion
{
    public static readonly DependencyProperty ApilarProperty = DependencyProperty.RegisterAttached(
        "Apilar", typeof(double), typeof(Disposicion), new PropertyMetadata(0d, Preparar));

    public static void SetApilar(Grid panel, double valor) => panel.SetValue(ApilarProperty, valor);
    public static double GetApilar(Grid panel) => (double)panel.GetValue(ApilarProperty);

    // Las vistas conservan sus controles, selección y enlaces al cambiar de ancho.
    private static void Preparar(DependencyObject elemento, DependencyPropertyChangedEventArgs e)
    {
        var panel = (Grid)elemento;
        ColumnDefinition[]? columnas = null;
        int[]? posiciones = null;
        panel.SizeChanged += (_, cambio) =>
        {
            bool vertical = cambio.NewSize.Width < GetApilar(panel);
            if (vertical == (columnas != null)) return;
            if (vertical)
            {
                columnas = panel.ColumnDefinitions.ToArray();
                posiciones = panel.Children.Cast<UIElement>().Select(Grid.GetColumn).ToArray();
                panel.ColumnDefinitions.Clear();
                for (int i = 0; i < panel.Children.Count; i++)
                {
                    if (i > 0) panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
                    panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    Grid.SetRow(panel.Children[i], 2 * i);
                    Grid.SetColumn(panel.Children[i], 0);
                }
            }
            else
            {
                panel.RowDefinitions.Clear();
                foreach (var columna in columnas!) panel.ColumnDefinitions.Add(columna);
                for (int i = 0; i < panel.Children.Count; i++)
                {
                    Grid.SetRow(panel.Children[i], 0);
                    Grid.SetColumn(panel.Children[i], posiciones![i]);
                }
                columnas = null;
            }
        };
    }
}
