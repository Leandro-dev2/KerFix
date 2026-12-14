using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace KerfixDesktop;

internal static class Avisos
{
    public static MessageBoxResult Show(string mensaje, string titulo = "KerFix Manager",
        MessageBoxButton botones = MessageBoxButton.OK, MessageBoxImage tipo = MessageBoxImage.None,
        MessageBoxResult predeterminado = MessageBoxResult.None)
    {
        var propietario = Application.Current.Windows.OfType<Window>().FirstOrDefault(v => v.IsActive);
        var ventana = new Window
        {
            Title = titulo, Owner = propietario, Width = Math.Min(440, SystemParameters.WorkArea.Width),
            MaxHeight = SystemParameters.WorkArea.Height * .85, SizeToContent = SizeToContent.Height,
            ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, Background = Brushes.White,
            WindowStartupLocation = propietario == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner
        };
        var cuerpo = new DockPanel { Margin = new Thickness(22) };
        ventana.Content = cuerpo;
        bool pregunta = botones == MessageBoxButton.YesNo;
        var resultado = pregunta ? MessageBoxResult.No : MessageBoxResult.OK;
        var cabecera = new TextBlock
        {
            Text = pregunta ? titulo : tipo switch
            {
                MessageBoxImage.Error => "No se pudo completar la operación",
                MessageBoxImage.Warning => "Revisa los datos",
                MessageBoxImage.Information => "Información",
                _ => titulo
            },
            TextWrapping = TextWrapping.Wrap, FontSize = 19, FontWeight = FontWeights.SemiBold,
            Foreground = pregunta || tipo == MessageBoxImage.Error ? Brushes.Firebrick : (Brush)ventana.FindResource("Azul")
        };
        DockPanel.SetDock(cabecera, Dock.Top);
        cuerpo.Children.Add(cabecera);
        var acciones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        DockPanel.SetDock(acciones, Dock.Bottom);
        cuerpo.Children.Add(acciones);
        void Boton(string texto, MessageBoxResult valor, Brush fondo)
        {
            var boton = new Button { Content = texto, Width = 110, Height = 38, Margin = new Thickness(8,0,0,0),
                Background = fondo, IsCancel = valor != MessageBoxResult.Yes,
                IsDefault = predeterminado == valor || predeterminado == MessageBoxResult.None && valor != MessageBoxResult.No };
            boton.Click += (_, _) => { resultado = valor; ventana.Close(); };
            acciones.Children.Add(boton);
        }
        if (pregunta)
        {
            Boton("No", MessageBoxResult.No, Brushes.SlateGray);
            Boton("Sí", MessageBoxResult.Yes, Brushes.Firebrick);
        }
        else Boton("Aceptar", MessageBoxResult.OK, (Brush)ventana.FindResource("Azul"));
        cuerpo.Children.Add(new TextBox { Text = mensaje, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, BorderThickness = new Thickness(0),
            Margin = new Thickness(0,16,0,22), FontSize = 14, Foreground = (Brush)ventana.FindResource("Tinta") });
        if (SystemParameters.ClientAreaAnimation)
            cuerpo.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(.55, 1, TimeSpan.FromMilliseconds(150)));
        ventana.ShowDialog();
        return resultado;
    }
}
