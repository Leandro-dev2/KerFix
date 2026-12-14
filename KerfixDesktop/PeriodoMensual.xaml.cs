using System.Globalization;
using System.Windows.Controls;

namespace KerfixDesktop;

public partial class PeriodoMensual : UserControl
{
    private bool listo;
    public event EventHandler? PeriodoCambiado;
    public int Anio => CmbAnio.SelectedItem is int anio ? anio : DateTime.Today.Year;
    public int Mes => CmbMes.SelectedIndex + 1;
    public PeriodoMensual()
    {
        InitializeComponent();
        CmbMes.ItemsSource = CultureInfo.GetCultureInfo("es-CL").DateTimeFormat.MonthNames.Take(12);
        CmbAnio.ItemsSource = Enumerable.Range(1900, DateTime.Today.Year - 1900 + 2);
        CmbAnio.SelectedItem = DateTime.Today.Year;
        CmbMes.SelectedIndex = DateTime.Today.Month - 1;
        listo = true;
    }
    private void Cambio(object sender, SelectionChangedEventArgs e)
    {
        if (listo) PeriodoCambiado?.Invoke(this, EventArgs.Empty);
    }
}
