
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Windows;

namespace KerfixDesktop
{
    public partial class App : Application
    {
        private Process? _procesoApi;
        private bool _apiIniciadaPorKerFix = false;

        private const int PuertoApi = 7184;

        protected override void OnStartup(StartupEventArgs e)
        {
            // Carpeta donde se encuentra KerfixDesktop.exe
            string carpetaAplicacion = AppContext.BaseDirectory;

            // La API estará dentro de una subcarpeta llamada API
            string carpetaApi = Path.Combine(
                carpetaAplicacion,
                "API"
            );

            string ejecutableApi = Path.Combine(
                carpetaApi,
                "KerFix.exe"
            );

            try
            {
                // Comprobar si la API ya está funcionando
                if (!ApiDisponible())
                {
                    if (File.Exists(ejecutableApi))
                    {
                        // Iniciar API sin mostrar consola
                        var configuracion = new ProcessStartInfo
                        {
                            FileName = ejecutableApi,
                            WorkingDirectory = carpetaApi,
                            UseShellExecute = false,
                            CreateNoWindow = true,
                            WindowStyle = ProcessWindowStyle.Hidden
                        };

                        // Mantener el puerto HTTPS utilizado
                        // por KerfixDesktop
                        configuracion.Environment[
                            "ASPNETCORE_URLS"
                        ] = "https://localhost:7184";

                        // Entorno local de desarrollo
                        configuracion.Environment[
                            "ASPNETCORE_ENVIRONMENT"
                        ] = "Development";

                        _procesoApi = Process.Start(configuracion);

                        if (_procesoApi == null)
                        {
                            throw new Exception(
                                "No se pudo iniciar la API."
                            );
                        }

                        _apiIniciadaPorKerFix = true;

                        // Esperar como máximo 20 segundos
                        // a que la API esté disponible
                        bool conectada = false;

                        for (int intento = 0; intento < 100; intento++)
                        {
                            if (ApiDisponible())
                            {
                                conectada = true;
                                break;
                            }

                            if (_procesoApi.HasExited)
                            {
                                break;
                            }

                            Thread.Sleep(200);
                        }

                        if (!conectada)
                        {
                            throw new Exception(
                                "La API no respondió en el puerto 7184."
                            );
                        }
                    }
                    else
                    {
                        // En Visual Studio puede no existir
                        // todavía la carpeta API publicada.
                        // En la versión publicada es obligatoria.
                        if (!Debugger.IsAttached)
                        {
                            throw new FileNotFoundException(
                                "No se encontró KerFix.exe en la carpeta API.",
                                ejecutableApi
                            );
                        }
                    }
                }

                // Iniciar normalmente la interfaz WPF
                base.OnStartup(e);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "No fue posible iniciar KerFix.\n\n" +
                    ex.Message +
                    "\n\nComprueba que PostgreSQL y la API estén configurados.",
                    "KerFix - Error de inicio",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );

                CerrarApi();
                Shutdown();
            }
        }

        private static bool ApiDisponible()
        {
            try
            {
                using var cliente = new TcpClient();

                var conexion = cliente.ConnectAsync(
                    "127.0.0.1",
                    PuertoApi
                );

                if (!conexion.Wait(500))
                {
                    return false;
                }

                return cliente.Connected;
            }
            catch
            {
                return false;
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            CerrarApi();
            base.OnExit(e);
        }

        private void CerrarApi()
        {
            if (!_apiIniciadaPorKerFix || _procesoApi == null)
            {
                return;
            }

            try
            {
                if (!_procesoApi.HasExited)
                {
                    _procesoApi.Kill(entireProcessTree: true);
                    _procesoApi.WaitForExit(3000);
                }
            }
            catch
            {
                // Evitar errores al cerrar la interfaz
            }
            finally
            {
                _procesoApi.Dispose();
                _procesoApi = null;
                _apiIniciadaPorKerFix = false;
            }
        }
    }
}
