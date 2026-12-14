
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace KerfixDesktop.Services
{
    public class DespachoPdfDatos
    {
        public int IdDespacho { get; set; }
        public int IdRegistro { get; set; }

        public string Cliente { get; set; } = "";
        public string Telefono { get; set; } = "";

        public string TipoEquipo { get; set; } = "";
        public string Marca { get; set; } = "";
        public string Modelo { get; set; } = "";
        public string Serie { get; set; } = "";

        public DateTime FechaIngreso { get; set; }
        public DateTime FechaDespacho { get; set; }

        public string Observaciones { get; set; } = "";

        public List<DespachoPdfDetalle> Detalles { get; set; } = new();

        public decimal Total { get; set; }
        public string DescuentoTipo { get; set; } = "Ninguno";
        public decimal DescuentoValor { get; set; }
        public decimal DescuentoMonto { get; set; }
        public string? MotivoDescuento { get; set; }
    }

    public class DespachoPdfDetalle
    {
        public string Descripcion { get; set; } = "";
        public string Tipo { get; set; } = "";
        public int Cantidad { get; set; }
        public decimal ValorUnitario { get; set; }
        public decimal Subtotal { get; set; }
    }

    public static class DespachoPdfService
    {
        private const string AzulOscuro = "#10264C";
        private const string AzulClaro = "#D8E9FF";
        private const string Borde = "#CFD8E5";
        private const string Gris = "#64748B";
        private const string Blanco = "#FFFFFF";

        private static readonly CultureInfo Chile =
            CultureInfo.GetCultureInfo("es-CL");

        public static void Generar(
            DespachoPdfDatos datos,
            string rutaArchivo)
        {
            if (datos == null)
                throw new ArgumentNullException(nameof(datos));

            if (string.IsNullOrWhiteSpace(rutaArchivo))
                throw new ArgumentException("Ruta inválida.");

            QuestPDF.Settings.License = LicenseType.Community;

            byte[]? logo = ObtenerLogo();

            int cantidadDetalles = datos.Detalles?.Count ?? 0;
            int caracteresObservaciones =
                datos.Observaciones?.Length ?? 0;

            // AJUSTAR ESPACIOS SEGÚN EL CONTENIDO
            bool contenidoLargo =
                cantidadDetalles > 5 ||
                caracteresObservaciones > 500;

            bool contenidoMuyLargo =
                cantidadDetalles > 9 ||
                caracteresObservaciones > 1000;

            float separacion = contenidoMuyLargo
                ? 12
                : contenidoLargo ? 18 : 25;

            float padding = contenidoMuyLargo
                ? 10
                : contenidoLargo ? 13 : 16;

            float espacioFilas = contenidoMuyLargo
                ? 6
                : contenidoLargo ? 8 : 11;

            float fuente = contenidoMuyLargo
                ? 9
                : 10;

            Document.Create(documento =>
            {
                documento.Page(pagina =>
                {
                    // ========================================
                    // CONFIGURACIÓN
                    // ========================================

                    pagina.Size(PageSizes.A4);
                    pagina.MarginHorizontal(30);
                    pagina.MarginVertical(25);
                    pagina.PageColor(Blanco);

                    pagina.DefaultTextStyle(estilo =>
                        estilo.FontFamily("Lato")
                              .FontSize(fuente)
                              .FontColor(AzulOscuro));

                    // ENGRANAJE DECORATIVO
                    pagina.Background()
                        .AlignBottom()
                        .AlignRight()
                        .PaddingBottom(50)
                        .Width(125)
                        .Height(125)
                        .Svg(EngranajeSvg());

                    // ========================================
                    // ENCABEZADO
                    // ========================================

                    pagina.Header().Column(columna =>
                    {
                        columna.Item().Row(fila =>
                        {
                            if (logo != null)
                            {
                                fila.ConstantItem(90)
                                    .Height(62)
                                    .Image(logo)
                                    .FitArea();

                                fila.ConstantItem(12);
                            }

                            fila.RelativeItem()
                                .AlignMiddle()
                                .Column(titulo =>
                                {
                                    titulo.Item()
                                        .Text("KerFix")
                                        .Bold()
                                        .FontSize(25);

                                    titulo.Item()
                                        .Text(
                                            "Servicio Técnico y Mantención de Equipos")
                                        .FontSize(9)
                                        .FontColor(Gris);
                                });

                            fila.ConstantItem(160)
                                .Background(AzulClaro)
                                .Padding(10)
                                .Column(caja =>
                                {
                                    caja.Spacing(3);

                                    caja.Item()
                                        .AlignCenter()
                                        .Text("GUÍA DE DESPACHO")
                                        .Bold()
                                        .FontSize(11);

                                    caja.Item()
                                        .AlignCenter()
                                        .Text(
                                            $"N.º D-{datos.IdDespacho:0000}")
                                        .Bold()
                                        .FontSize(16);
                                });
                        });

                        columna.Item()
                            .PaddingTop(12)
                            .LineHorizontal(1)
                            .LineColor(Borde);
                    });

                    // ========================================
                    // CONTENIDO ADAPTABLE A UNA PÁGINA
                    // ========================================

                    pagina.Content()
                        .PaddingTop(17)
                        .ScaleToFit()
                        .Column(columna =>
                        {
                            columna.Spacing(separacion);

                            // ========================================
                            // DATOS DEL CLIENTE
                            // ========================================

                            columna.Item()
                                .Border(1)
                                .BorderColor(Borde)
                                .CornerRadius(8)
                                .Padding(padding)
                                .Row(fila =>
                                {
                                    fila.RelativeItem()
                                        .Column(izquierda =>
                                        {
                                            izquierda.Spacing(10);

                                            Campo(
                                                izquierda,
                                                "Registro:",
                                                $"R-{datos.IdRegistro:0000}");

                                            Campo(
                                                izquierda,
                                                "Cliente:",
                                                datos.Cliente);

                                            Campo(
                                                izquierda,
                                                "Teléfono:",
                                                datos.Telefono);
                                        });

                                    fila.ConstantItem(12);

                                    fila.RelativeItem()
                                        .Column(derecha =>
                                        {
                                            derecha.Spacing(10);

                                            Campo(
                                                derecha,
                                                "Fecha ingreso:",
                                                Fecha(datos.FechaIngreso));

                                            Campo(
                                                derecha,
                                                "Fecha despacho:",
                                                Fecha(datos.FechaDespacho));

                                            derecha.Item()
                                                .Row(estado =>
                                                {
                                                    estado.ConstantItem(100)
                                                        .Text("Estado:")
                                                        .Bold()
                                                        .FontSize(9);

                                                    estado.RelativeItem()
                                                        .AlignLeft()
                                                        .Background("#B8EFCA")
                                                        .CornerRadius(5)
                                                        .PaddingHorizontal(8)
                                                        .PaddingVertical(4)
                                                        .Text("Completado")
                                                        .Bold()
                                                        .FontSize(9)
                                                        .FontColor("#14532D");
                                                });
                                        });
                                });

                            // ========================================
                            // INFORMACIÓN DEL EQUIPO
                            // ========================================

                            columna.Item().Column(seccion =>
                            {
                                seccion.Spacing(8);

                                TituloSeccion(
                                    seccion,
                                    "Detalle del equipo");

                                seccion.Item()
                                    .Border(1)
                                    .BorderColor(Borde)
                                    .CornerRadius(8)
                                    .Padding(padding)
                                    .Row(fila =>
                                    {
                                        fila.RelativeItem()
                                            .Column(izquierda =>
                                            {
                                                izquierda.Spacing(10);

                                                Campo(
                                                    izquierda,
                                                    "Tipo de equipo:",
                                                    datos.TipoEquipo);

                                                Campo(
                                                    izquierda,
                                                    "Marca:",
                                                    datos.Marca);
                                            });

                                        fila.ConstantItem(12);

                                        fila.RelativeItem()
                                            .Column(derecha =>
                                            {
                                                derecha.Spacing(10);

                                                Campo(
                                                    derecha,
                                                    "Modelo:",
                                                    datos.Modelo);

                                                Campo(
                                                    derecha,
                                                    "Serie:",
                                                    datos.Serie);
                                            });
                                    });
                            });

                            // ========================================
                            // SERVICIOS Y COMPONENTES
                            // ========================================

                            columna.Item().Column(seccion =>
                            {
                                seccion.Spacing(9);

                                TituloSeccion(
                                    seccion,
                                    "Servicios y componentes");

                                seccion.Item().Table(tabla =>
                                {
                                    tabla.ColumnsDefinition(columnas =>
                                    {
                                        columnas.ConstantColumn(28);
                                        columnas.RelativeColumn(3);
                                        columnas.RelativeColumn(1);
                                        columnas.ConstantColumn(38);
                                        columnas.RelativeColumn(1.4f);
                                        columnas.RelativeColumn(1.4f);
                                    });

                                    tabla.Header(encabezado =>
                                    {
                                        Encabezado(
                                            encabezado.Cell(), "N.º");

                                        Encabezado(
                                            encabezado.Cell(), "Descripción");

                                        Encabezado(
                                            encabezado.Cell(), "Tipo");

                                        Encabezado(
                                            encabezado.Cell(), "Cant.");

                                        Encabezado(
                                            encabezado.Cell(), "Valor unit.");

                                        Encabezado(
                                            encabezado.Cell(), "Subtotal");
                                    });

                                    int numero = 1;

                                    foreach (var detalle in datos.Detalles ?? new List<DespachoPdfDetalle>())
                                    {
                                        bool alternar = numero % 2 == 0;

                                        Celda(
                                            tabla.Cell(),
                                            numero.ToString(),
                                            alternar,
                                            espacioFilas);

                                        Celda(
                                            tabla.Cell(),
                                            detalle.Descripcion,
                                            alternar,
                                            espacioFilas);

                                        Celda(
                                            tabla.Cell(),
                                            detalle.Tipo,
                                            alternar,
                                            espacioFilas);

                                        Celda(
                                            tabla.Cell(),
                                            detalle.Cantidad.ToString(),
                                            alternar,
                                            espacioFilas);

                                        Celda(
                                            tabla.Cell(),
                                            Dinero(detalle.ValorUnitario),
                                            alternar,
                                            espacioFilas);

                                        Celda(
                                            tabla.Cell(),
                                            Dinero(detalle.Subtotal),
                                            alternar,
                                            espacioFilas);

                                        numero++;
                                    }
                                });

                                if (datos.DescuentoMonto > 0)
                                {
                                    seccion.Item().PaddingTop(8).AlignRight().Width(225).Column(resumen =>
                                    {
                                        resumen.Spacing(5);
                                        resumen.Item().Row(fila =>
                                        {
                                            fila.RelativeItem().Text("Subtotal:").Bold();
                                            fila.RelativeItem().AlignRight().Text(Dinero(datos.Total + datos.DescuentoMonto));
                                        });
                                        resumen.Item().Row(fila =>
                                        {
                                            string etiqueta = datos.DescuentoTipo == "Porcentaje"
                                                ? $"Descuento ({datos.DescuentoValor.ToString("0.##", Chile)}%):"
                                                : "Descuento:";
                                            fila.RelativeItem().Text(etiqueta).Bold();
                                            fila.RelativeItem().AlignRight().Text("-" + Dinero(datos.DescuentoMonto));
                                        });
                                        if (!string.IsNullOrWhiteSpace(datos.MotivoDescuento))
                                            resumen.Item().Text(datos.MotivoDescuento).FontSize(9).FontColor(Gris);
                                    });
                                }

                                // TOTAL
                                seccion.Item()
                                    .PaddingTop(12)
                                    .AlignRight()
                                    .Row(fila =>
                                    {
                                        fila.ConstantItem(95)
                                            .Background(AzulClaro)
                                            .Padding(11)
                                            .AlignRight()
                                            .Text("Total:")
                                            .Bold()
                                            .FontSize(13);

                                        fila.ConstantItem(130)
                                            .Background(AzulOscuro)
                                            .Padding(11)
                                            .AlignCenter()
                                            .Text(Dinero(datos.Total))
                                            .Bold()
                                            .FontSize(15)
                                            .FontColor(Blanco);
                                    });
                            });

                            // ========================================
                            // OBSERVACIONES Y RECOMENDACIONES
                            // ========================================

                            columna.Item().Column(seccion =>
                            {
                                seccion.Spacing(9);

                                TituloSeccion(
                                    seccion,
                                    "Observaciones y recomendaciones");

                                seccion.Item()
                                    .Border(1)
                                    .BorderColor(Borde)
                                    .CornerRadius(8)
                                    .MinHeight(75)
                                    .Padding(padding)
                                    .Text(
                                        string.IsNullOrWhiteSpace(
                                            datos.Observaciones)
                                            ? "Sin observaciones."
                                            : datos.Observaciones)
                                    .FontSize(10)
                                    .LineHeight(1.4f);
                            });
                        });

                    // ========================================
                    // PIE DE PÁGINA FIJO
                    // ========================================

                    pagina.Footer()
                        .Background(AzulOscuro)
                        .PaddingVertical(13)
                        .PaddingHorizontal(12)
                        .Row(fila =>
                        {
                            Contacto(
                                fila.RelativeItem(),
                                IconoUbicacion(),
                                "Los guindales 2927");

                            Contacto(
                                fila.RelativeItem(),
                                IconoTelefono(),
                                "+56 9 8885 4280");

                            Contacto(
                                fila.RelativeItem(),
                                IconoInstagram(),
                                "@Kerfix");
                        });
                });
            }).GeneratePdf(rutaArchivo);
        }

        // ========================================
        // TÍTULOS
        // ========================================

        private static void TituloSeccion(
            ColumnDescriptor columna,
            string titulo)
        {
            columna.Item()
                .Background(AzulClaro)
                .PaddingVertical(9)
                .PaddingHorizontal(12)
                .Text(titulo)
                .Bold()
                .FontSize(14)
                .FontColor(AzulOscuro);
        }

        // ========================================
        // CAMPOS
        // ========================================

        private static void Campo(
            ColumnDescriptor columna,
            string etiqueta,
            string? valor)
        {
            columna.Item().Row(fila =>
            {
                fila.ConstantItem(100)
                    .Text(etiqueta)
                    .Bold()
                    .FontSize(9);

                fila.RelativeItem()
                    .Text(
                        string.IsNullOrWhiteSpace(valor)
                            ? "—"
                            : valor)
                    .FontSize(9);
            });
        }

        // ========================================
        // ENCABEZADOS DE LA TABLA
        // ========================================

        private static void Encabezado(
            IContainer contenedor,
            string texto)
        {
            contenedor
                .Background(AzulOscuro)
                .PaddingVertical(10)
                .PaddingHorizontal(5)
                .Text(texto)
                .Bold()
                .FontSize(8)
                .FontColor(Blanco);
        }

        // ========================================
        // CELDAS
        // ========================================

        private static void Celda(
            IContainer contenedor,
            string texto,
            bool alternar,
            float espacio)
        {
            contenedor
                .Background(alternar ? "#F3F7FC" : Blanco)
                .BorderBottom(1)
                .BorderColor(Borde)
                .PaddingVertical(espacio)
                .PaddingHorizontal(5)
                .Text(texto)
                .FontSize(8);
        }

        // ========================================
        // CONTACTO
        // ========================================

        private static void Contacto(
            IContainer contenedor,
            string iconoSvg,
            string texto)
        {
            contenedor
                .AlignCenter()
                .Row(fila =>
                {
                    fila.ConstantItem(15)
                        .Height(15)
                        .Svg(iconoSvg);

                    fila.ConstantItem(7);

                    fila.RelativeItem()
                        .AlignMiddle()
                        .Text(texto)
                        .FontSize(9)
                        .FontColor(Blanco);
                });
        }

        // ========================================
        // FORMATO
        // ========================================

        private static string Fecha(DateTime fecha)
        {
            return fecha.ToString("dd-MM-yyyy", Chile);
        }

        private static string Dinero(decimal valor)
        {
            return "$" + valor.ToString(valor == decimal.Truncate(valor) ? "N0" : "N2", Chile);
        }

        // ========================================
        // ICONOS SVG
        // ========================================

        private static string IconoUbicacion()
        {
            return """
            <svg xmlns="http://www.w3.org/2000/svg"
                 viewBox="0 0 24 24">
              <path d="M12 22s7-7 7-13a7 7 0 0 0-14 0c0 6 7 13 7 13z"
                    fill="none"
                    stroke="white"
                    stroke-width="2"/>
              <circle cx="12" cy="9" r="2.5"
                      fill="white"/>
            </svg>
            """;
        }

        private static string IconoTelefono()
        {
            return """
            <svg xmlns="http://www.w3.org/2000/svg"
                 viewBox="0 0 24 24">
              <path d="M5 3l4 3-2 4c2 4 4 6 8 8l4-2 3 4c-1 2-3 3-5 3C9 23 1 15 1 7c0-2 2-4 4-4z"
                    fill="white"/>
            </svg>
            """;
        }

        private static string IconoInstagram()
        {
            return """
            <svg xmlns="http://www.w3.org/2000/svg"
                 viewBox="0 0 24 24">
              <rect x="3" y="3" width="18" height="18"
                    rx="5" fill="none"
                    stroke="white"
                    stroke-width="2"/>
              <circle cx="12" cy="12" r="4"
                      fill="none"
                      stroke="white"
                      stroke-width="2"/>
              <circle cx="17.5" cy="6.5" r="1.2"
                      fill="white"/>
            </svg>
            """;
        }

        // ========================================
        // ENGRANAJE DECORATIVO
        // ========================================

        private static string EngranajeSvg()
        {
            var puntos = new StringBuilder();

            for (int i = 0; i < 32; i++)
            {
                double angulo =
                    (Math.PI * 2 * i / 32) - Math.PI / 2;

                double radio =
                    i % 4 == 0 || i % 4 == 3
                        ? 96 : 80;

                double x =
                    110 + Math.Cos(angulo) * radio;

                double y =
                    110 + Math.Sin(angulo) * radio;

                puntos.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{0:F2},{1:F2} ", x, y);
            }

            return $"""
            <svg xmlns="http://www.w3.org/2000/svg"
                 viewBox="0 0 220 220">
              <polygon points="{puntos}"
                       fill="#E8EEF6"/>
              <circle cx="110" cy="110" r="48"
                      fill="white"/>
              <circle cx="110" cy="110" r="35"
                      fill="none"
                      stroke="#E8EEF6"
                      stroke-width="9"/>
            </svg>
            """;
        }

        // ========================================
        // LOGO INCRUSTADO
        // ========================================

        private static byte[] ObtenerLogo()
        {
            var recurso = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/KerfixDesktop;component/Images/logo.png"))
                ?? throw new InvalidOperationException(
                    "No se encontró el logo original de KerFix en los recursos.");

            using var origen = recurso.Stream;
            using var destino = new MemoryStream();
            origen.CopyTo(destino);
            return destino.ToArray();
        }
    }
}
