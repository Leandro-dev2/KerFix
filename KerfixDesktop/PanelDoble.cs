using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace KerfixDesktop;

// Dos columnas en escritorio. Las pestañas compactas no recrean los formularios.
public sealed class PanelDoble : DockPanel
{
    private readonly UniformGrid pestañas = new() { Columns = 2, Margin = new Thickness(0,0,0,12) };
    private readonly Button lista = new() { Height = 40, Margin = new Thickness(0,0,4,0) };
    private readonly Button ficha = new() { Height = 40, Margin = new Thickness(4,0,0,0) };
    private bool verFicha;
    private ColumnDefinition[]? columnas;
    public string Lista { get; set; } = "Lista";
    public string Ficha { get; set; } = "Ficha";

    public PanelDoble()
    {
        SetDock(pestañas, Dock.Top);
        pestañas.Children.Add(lista);
        pestañas.Children.Add(ficha);
        Children.Add(pestañas);
        lista.Click += (_, _) => Mostrar(false);
        ficha.Click += (_, _) => Mostrar(true);
        SizeChanged += (_, _) => Ajustar();
    }

    public void Mostrar(bool formulario)
    {
        verFicha = formulario;
        Ajustar();
        if (columnas != null) pestañas.BringIntoView();
    }

    private void Ajustar()
    {
        if (Children.Count < 2 || Children[1] is not Grid panel) return;
        bool compacto = ActualWidth < 825;
        if (compacto && columnas == null)
        {
            columnas = panel.ColumnDefinitions.ToArray();
            panel.ColumnDefinitions.Clear();
        }
        if (!compacto && columnas != null)
        {
            foreach (var columna in columnas) panel.ColumnDefinitions.Add(columna);
            columnas = null;
        }
        pestañas.Visibility = compacto ? Visibility.Visible : Visibility.Collapsed;
        lista.Content = Lista;
        ficha.Content = Ficha;
        foreach (var boton in new[] { lista, ficha })
        {
            bool activo = verFicha == (boton == ficha);
            boton.Background = activo ? (Brush)FindResource("Azul") : Brushes.White;
            boton.Foreground = activo ? Brushes.White : (Brush)FindResource("Tinta");
        }
        panel.Children[0].Visibility = compacto && verFicha ? Visibility.Collapsed : Visibility.Visible;
        panel.Children[1].Visibility = compacto && !verFicha ? Visibility.Collapsed : Visibility.Visible;
    }
}
