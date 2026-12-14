using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace KerfixDesktop;

public partial class MainWindow
{
    private readonly CultureInfo cultura = CultureInfo.GetCultureInfo("es-CL");
    private Dictionary<DateTime, int> recepciones = new();
    private int dias = 7;
    private bool porEstado;
    private (DateTime Fecha, string Estado)[] equipos = [];

    private void PrepararPanel()
    {
        SeleccionarMenu("Inicio");
        foreach (FrameworkElement vista in Vistas.Children)
            vista.IsVisibleChanged += (_, e) =>
            {
                if (e.NewValue is not true) return;
                Contenedor.ScrollToTop();
                if (!SystemParameters.ClientAreaAnimation) return;
                vista.BeginAnimation(OpacityProperty, new DoubleAnimation(.55, 1, TimeSpan.FromMilliseconds(180)));
                var movimiento = new TranslateTransform();
                vista.RenderTransform = movimiento;
                movimiento.BeginAnimation(TranslateTransform.YProperty,
                    new DoubleAnimation(9, 0, TimeSpan.FromMilliseconds(210)) { DecelerationRatio = .8 });
            };
    }

    private void Ajustar(object sender, SizeChangedEventArgs e)
    {
        bool compacto = ActualWidth < 1050;
        bool movil = ActualWidth < 780;
        DockPanel.SetDock(Barra, movil ? Dock.Top : Dock.Left);
        Barra.Width = movil ? double.NaN : compacto ? 68 : 208;
        Marca.Visibility = compacto ? Visibility.Collapsed : Visibility.Visible;
        MenuPrincipal.Columns = movil ? ActualWidth < 620 ? 4 : 8 : 1;
        foreach (Button boton in MenuPrincipal.Children)
        {
            var grupo = (StackPanel)boton.Content;
            var etiqueta = (TextBlock)grupo.Children[1];
            grupo.Orientation = movil ? Orientation.Vertical : Orientation.Horizontal;
            ((TextBlock)grupo.Children[0]).HorizontalAlignment = HorizontalAlignment.Center;
            etiqueta.Visibility = compacto && !movil ? Visibility.Collapsed : Visibility.Visible;
            etiqueta.FontSize = movil ? 10 : 14;
            etiqueta.Margin = movil ? new Thickness(0,3,0,0) : new Thickness(12,0,0,0);
            boton.HorizontalContentAlignment = compacto ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            boton.Padding = new Thickness(compacto ? 0 : 12, 0, 0, 0);
            boton.Height = movil ? 46 : 44;
        }
        Indicadores.Columns = movil ? 2 : 4;
        Contenedor.VerticalScrollBarVisibility = ActualWidth < 1000 || ActualHeight < 740
            ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        if (e.WidthChanged && (e.PreviousSize.Width < 640) != (ActualWidth < 640)) Dibujar();
    }

    private void Filtrar(object? sender = null, TextChangedEventArgs? e = null)
    {
        if (TablaRegistros?.ItemsSource == null) return;
        var texto = Buscar.Text.Trim();
        TablaRegistros.Items.Filter = item => item is RegistroInicio r &&
            $"{r.Id} {r.Cliente} {r.Equipo} {r.Servicio} {r.Estado} {r.Fecha}"
                .Contains(texto, StringComparison.CurrentCultureIgnoreCase);
    }

    private static void Contar(TextBlock campo, int total)
    {
        if (campo.Tag is DispatcherTimer anterior) anterior.Stop();
        if (!SystemParameters.ClientAreaAnimation || total <= 0)
        {
            campo.Text = total.ToString();
            return;
        }
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(24) };
        campo.Tag = timer;
        timer.Tick += (_, _) =>
        {
            double t = Math.Min(1, reloj.Elapsed.TotalMilliseconds / 480);
            campo.Text = Math.Round(total * (1 - Math.Pow(1 - t, 3))).ToString();
            if (t >= 1) timer.Stop();
        };
        timer.Start();
    }

    private void MostrarActividad(IEnumerable<Models.Registro> registros)
    {
        FechaPanel.Text = DateTime.Today.ToString("dddd d 'de' MMMM · yyyy", cultura);
        equipos = registros.Select(r => (r.FechaRecepcion.ToLocalTime().Date,
            r.Estado == "En revision" ? "En revisión" : r.Estado)).ToArray();
        recepciones = equipos.GroupBy(r => r.Fecha).ToDictionary(g => g.Key, g => g.Count());
        Dibujar();
    }

    private void CambiarPeriodo(object sender, RoutedEventArgs e)
    {
        dias = dias == 7 ? 14 : 7;
        Periodo.Content = $"{dias} días  ⇄";
        Dibujar();
    }

    private void CambiarGrafico(object sender, RoutedEventArgs e)
    {
        porEstado = !porEstado;
        TituloGrafico.Text = porEstado ? "Estado actual de los equipos recibidos" : "Equipos recibidos";
        Agrupar.Content = porEstado ? "Por día" : "Por estado";
        Dibujar();
    }

    private void Dibujar()
    {
        Grafico.Children.Clear();
        var fechas = Enumerable.Range(1 - dias, dias).Select(i => DateTime.Today.AddDays(i)).ToList();
        if (porEstado)
        {
            Grafico.Rows = 3;
            var periodo = equipos.Where(r => r.Fecha >= fechas[0] && r.Fecha <= fechas[^1]).ToArray();
            foreach (var (estado, color) in new[] { ("Pendiente", Brushes.Orange), ("En revisión", Brushes.DeepSkyBlue),
                                                    ("Completado", Brushes.Turquoise) })
            {
                int cantidad = periodo.Count(r => r.Estado == estado);
                var fila = new DockPanel { Margin = new Thickness(0,6,0,6), Background = Brushes.Transparent,
                    ToolTip = $"{estado} · {cantidad} de {periodo.Length} equipos recibidos en {dias} días" };
                fila.Children.Add(new TextBlock { Text = estado, Width = 94, Foreground = Brushes.White, FontSize = 13 });
                var numero = new TextBlock { Text = cantidad.ToString(), Foreground = Brushes.White,
                    Width = 45, TextAlignment = TextAlignment.Right };
                DockPanel.SetDock(numero, Dock.Right);
                fila.Children.Add(numero);
                var barra = new ProgressBar { Value = cantidad, Maximum = Math.Max(1, periodo.Length),
                    Height = 10, Background = new SolidColorBrush(Color.FromRgb(43,65,103)), Foreground = color, BorderThickness = new Thickness(0) };
                if (SystemParameters.ClientAreaAnimation)
                    barra.BeginAnimation(ProgressBar.ValueProperty, new DoubleAnimation(0,cantidad,TimeSpan.FromMilliseconds(320)));
                fila.Children.Add(barra);
                Grafico.Children.Add(fila);
            }
            return;
        }
        Grafico.Rows = 1;
        int maximo = Math.Max(1, fechas.Max(f => recepciones.GetValueOrDefault(f)));
        foreach (var fecha in fechas)
        {
            int valor = recepciones.GetValueOrDefault(fecha);
            var grupo = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            var barra = new Border
            {
                Height = valor > 0 ? 5 + 56.0 * valor / maximo : 2,
                MaxWidth = 52, CornerRadius = new CornerRadius(4,4,1,1),
                Background = new SolidColorBrush(valor == 0 ? Color.FromRgb(67,90,127) :
                    fecha == DateTime.Today ? Color.FromRgb(112,211,255) : Color.FromRgb(65,130,255))
            };
            grupo.Children.Add(new TextBlock { Text = valor.ToString(), Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center, FontSize = 12, Margin = new Thickness(0,0,0,3) });
            grupo.Children.Add(barra);
            grupo.Children.Add(new TextBlock { Text = fecha.ToString(ActualWidth < 640 || dias == 14 ? "dd" : "ddd dd", cultura),
                FontSize = 11, Foreground = Brushes.LightSteelBlue, HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0,5,0,0) });
            var zona = new Border { Child = grupo, Background = Brushes.Transparent, Padding = new Thickness(1),
                ToolTip = $"{fecha.ToString("D", cultura)} · {valor} ingresos al taller" };
            ToolTipService.SetInitialShowDelay(zona, 80);
            zona.MouseEnter += (_, _) => zona.Background = new SolidColorBrush(Color.FromArgb(35,170,208,255));
            zona.MouseLeave += (_, _) => zona.Background = Brushes.Transparent;
            Grafico.Children.Add(zona);
        }
    }
}
