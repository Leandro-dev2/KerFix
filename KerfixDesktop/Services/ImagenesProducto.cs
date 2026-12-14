using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

namespace KerfixDesktop.Services;

internal static class ImagenesProducto
{
    internal record ReferenciaFoto(BitmapImage Miniatura, string Credito);
    private record Archivo(byte[] Datos, string Credito);
    private static readonly string carpeta = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KerFix", "Referencias");
    private static readonly HttpClient cliente = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(7), MaxResponseContentBufferSize = 1024 * 1024,
        DefaultRequestHeaders = { { "User-Agent", "KerFixManager/1.0 (https://github.com/Leandro-dev2/KerFix)" } }
    };
    private static readonly SemaphoreSlim turno = new(1);
    private static DateTime siguiente;
    private static readonly Regex patron = new(
        @"\b(acer|adata|amd|apple|asus|brother|canon|corsair|crucial|dell|epson|gigabyte|hp|huawei|intel|kingston|lenovo|lg|logitech|msi|nvidia|samsung|sandisk|seagate|sony|toshiba|wd|western digital|xiaomi)\s+((?:[a-z][a-z-]{0,14}\s+){0,2}(?=[a-z0-9-]*\d)[a-z0-9-]{2,18})\b(?:\s+(?:evo|pro|max|ti|plus|ultra|super|5g|4g)\b){0,2}\+?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Solo se consulta una marca conocida seguida por una referencia de modelo.
    internal static string? Modelo(string texto)
    {
        var m = patron.Match(texto);
        if (!m.Success || Regex.IsMatch(m.Groups[2].Value, @"\b\d+(gb|tb|mb|mhz|gbps)$", RegexOptions.IgnoreCase))
            return null;
        return Regex.Replace(m.Value.ToLowerInvariant(), @"\s+", " ");
    }

    internal static async Task<ReferenciaFoto?> Buscar(string modelo)
    {
        await turno.WaitAsync();
        string clave = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(modelo)));
        string ruta = Path.Combine(carpeta, clave + ".json");
        try
        {
            Directory.CreateDirectory(carpeta);
            Archivo? archivo;
            if (File.Exists(ruta) && DateTime.UtcNow - File.GetLastWriteTimeUtc(ruta) < TimeSpan.FromDays(30))
                archivo = JsonSerializer.Deserialize<Archivo>(await File.ReadAllBytesAsync(ruta));
            else
            {
                var espera = siguiente - DateTime.UtcNow;
                if (espera > TimeSpan.Zero) await Task.Delay(espera);
                siguiente = DateTime.UtcNow.AddSeconds(1);
                archivo = await Descargar(modelo);
                await File.WriteAllBytesAsync(ruta, JsonSerializer.SerializeToUtf8Bytes(archivo));
            }
            if (archivo == null) return null;
            using var memoria = new MemoryStream(archivo.Datos);
            var imagen = new BitmapImage();
            imagen.BeginInit();
            imagen.CacheOption = BitmapCacheOption.OnLoad;
            imagen.DecodePixelWidth = 240;
            imagen.StreamSource = memoria;
            imagen.EndInit();
            imagen.Freeze();
            return new(imagen, archivo.Credito);
        }
        catch (Exception ex)
        {
            // La falta de conexión o una miniatura dañada no bloquean el inventario.
            System.Diagnostics.Debug.WriteLine(ex.Message);
            if (ex is JsonException or FileFormatException)
                try { File.Delete(ruta); } catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            return null;
        }
        finally { turno.Release(); }
    }

    private static async Task<Archivo?> Descargar(string modelo)
    {
        const string api = "https://commons.wikimedia.org/w/api.php?action=query&format=json&formatversion=2" +
            "&generator=search&gsrnamespace=6&gsrlimit=6&prop=imageinfo&iiprop=url%7Cextmetadata%7Cmime" +
            "&iiextmetadatafilter=Artist%7CLicenseShortName%7CLicenseUrl%7CRestrictions&iiurlwidth=250&gsrsearch=";
        using var doc = JsonDocument.Parse(await cliente.GetByteArrayAsync(api + Uri.EscapeDataString(modelo + " filetype:bitmap")));
        if (doc.RootElement.TryGetProperty("error", out _)) throw new InvalidDataException("Consulta no disponible");
        if (!doc.RootElement.TryGetProperty("query", out var query)) return null;
        foreach (var pagina in query.GetProperty("pages").EnumerateArray())
        {
            string titulo = pagina.GetProperty("title").GetString() ?? "";
            string nombre = titulo.Replace('_',' ').Replace("File:", "");
            if (nombre.Contains('&') || !Regex.IsMatch(nombre, @"\b" + string.Join(@"[ -]+", modelo.Split(' ').Select(Regex.Escape)) +
                    @"(?![\w+]|[ -]+(?:pro|max|plus|ultra|super|ti|evo|5g|4g|mark)\b)", RegexOptions.IgnoreCase)
                || !pagina.TryGetProperty("imageinfo", out var info)) continue;
            var item = info[0];
            if (item.GetProperty("mime").GetString() is not ("image/jpeg" or "image/png")
                || !item.TryGetProperty("thumburl", out var thumb)
                || !Uri.TryCreate(thumb.GetString(), UriKind.Absolute, out var url)
                || url.Scheme != "https" || url.Host is not ("upload.wikimedia.org" or "thumb.wikimedia.org")) continue;
            var meta = item.GetProperty("extmetadata");
            string Campo(string nombre) => meta.TryGetProperty(nombre, out var campo)
                ? WebUtility.HtmlDecode(Regex.Replace(campo.GetProperty("value").GetString() ?? "", "<[^>]+>", "")).Trim() : "";
            var licencia = Campo("LicenseShortName");
            var autor = Campo("Artist");
            var enlace = Campo("LicenseUrl");
            if (Campo("Restrictions") != "") continue;
            if (licencia != "CC0" && (autor == "" || !Regex.IsMatch(licencia, @"^CC BY(-SA)? [234]\.0$")
                || !enlace.StartsWith("https://creativecommons.org/licenses/"))) continue;
            string credito = $"Imagen de referencia · Wikimedia Commons\n{titulo}\n{autor} · {licencia}\n{enlace}\n{item.GetProperty("descriptionurl").GetString()}";
            return new(await cliente.GetByteArrayAsync(url), credito);
        }
        return null;
    }
}
