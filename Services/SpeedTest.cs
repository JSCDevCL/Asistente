using System.Diagnostics;
using System.Net.Http.Headers;

namespace AsistenteWindows.Services;

/// <summary>Prueba de velocidad contra los servidores públicos de Cloudflare (speed.cloudflare.com).</summary>
public static class SpeedTest
{
    private const string Base = "https://speed.cloudflare.com/";
    private const int Streams = 4;
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(8);

    private static HttpClient Client()
    {
        var client = new HttpClient { BaseAddress = new Uri(Base), Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("JSCDevAsistente", "1.0"));
        return client;
    }

    /// <summary>Milisegundos que tarda una petición mínima: la mejor de cinco.</summary>
    public static async Task<double> LatencyAsync(CancellationToken token)
    {
        using var client = Client();
        var best = double.MaxValue;
        // La primera abre la conexión y no cuenta.
        for (var i = 0; i < 6; i++)
        {
            var watch = Stopwatch.StartNew();
            using var response = await client.GetAsync("__down?bytes=0", token);
            response.EnsureSuccessStatusCode();
            if (i > 0)
            {
                best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
            }
        }
        return best;
    }

    /// <summary>Megabits por segundo de bajada.</summary>
    public static Task<double> DownloadAsync(Action<double> progress, CancellationToken token)
        => MeasureAsync(async (client, count, stop) =>
        {
            using var response = await client.GetAsync("__down?bytes=50000000", HttpCompletionOption.ResponseHeadersRead, stop);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(stop);
            var buffer = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(buffer, stop)) > 0)
            {
                count(read);
            }
        }, progress, token);

    /// <summary>Megabits por segundo de subida.</summary>
    public static Task<double> UploadAsync(Action<double> progress, CancellationToken token)
        => MeasureAsync(async (client, count, stop) =>
        {
            using var content = new ProgressContent(new byte[2_000_000], count);
            using var response = await client.PostAsync("__up", content, stop);
            response.EnsureSuccessStatusCode();
        }, progress, token);

    // Varias conexiones a la vez durante unos segundos, para llenar el ancho de banda.
    private static async Task<double> MeasureAsync(
        Func<HttpClient, Action<int>, CancellationToken, Task> transfer, Action<double> progress, CancellationToken token)
    {
        using var client = Client();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        stop.CancelAfter(Duration);
        long total = 0;
        var watch = Stopwatch.StartNew();
        double Speed() => Interlocked.Read(ref total) * 8 / 1_000_000.0 / Math.Max(0.001, watch.Elapsed.TotalSeconds);

        var limited = false;
        var workers = Enumerable.Range(0, Streams).Select(_ => Task.Run(async () =>
        {
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    await transfer(client, n => Interlocked.Add(ref total, n), stop.Token);
                }
            }
            catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                // Cloudflare limita las pruebas seguidas: se mide con lo que ya pasó.
                limited = true;
            }
            catch (Exception ex) when (stop.IsCancellationRequested && ex is OperationCanceledException or IOException or HttpRequestException)
            {
                // Se acabó el tiempo de la prueba.
            }
        }, CancellationToken.None)).ToArray();

        var all = Task.WhenAll(workers);
        while (await Task.WhenAny(all, Task.Delay(250, CancellationToken.None)) != all)
        {
            progress(Speed());
        }
        await all;
        token.ThrowIfCancellationRequested();
        if (limited && Interlocked.Read(ref total) < 1_000_000)
        {
            throw new HttpRequestException("Cloudflare limita las pruebas seguidas. Espera unos minutos y vuelve a intentarlo.");
        }
        return Speed();
    }

    /// <summary>Envía los datos por partes para ir contando lo que ya salió.</summary>
    private sealed class ProgressContent(byte[] data, Action<int> count) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
            => SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context, CancellationToken cancellationToken)
        {
            const int part = 65536;
            for (var offset = 0; offset < data.Length; offset += part)
            {
                var size = Math.Min(part, data.Length - offset);
                await stream.WriteAsync(data.AsMemory(offset, size), cancellationToken);
                count(size);
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = data.Length;
            return true;
        }
    }
}
