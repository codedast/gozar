namespace ServiceLib.Gozar;

/// <summary>
/// Direct-connection helper for HttpClient: resolves the host and races its addresses with a
/// short stagger, so one filtered IP (common with partial blocking in Iran) does not stall the
/// whole request until the OS TCP timeout. The first address that connects wins.
/// </summary>
public static class FastConnect
{
    public static readonly TimeSpan PerAddressTimeout = TimeSpan.FromSeconds(6);
    public static readonly TimeSpan Stagger = TimeSpan.FromMilliseconds(400);

    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var endpoint = context.DnsEndPoint;
        var addresses = await Dns.GetHostAddressesAsync(endpoint.Host, ct);
        if (addresses.Length == 0)
        {
            throw new SocketException((int)SocketError.HostNotFound);
        }
        var socket = await RaceAsync(addresses, endpoint.Port, ct);
        return new NetworkStream(socket, ownsSocket: true);
    }

    public static async Task<Socket> RaceAsync(IReadOnlyList<IPAddress> addresses, int port, CancellationToken ct)
    {
        using var winnerCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var attempts = new List<Task<Socket>>();
        for (var i = 0; i < addresses.Count; i++)
        {
            attempts.Add(TryOneAsync(addresses[i], port, i * Stagger, winnerCts.Token));
        }

        Exception? last = null;
        while (attempts.Count > 0)
        {
            var done = await Task.WhenAny(attempts);
            attempts.Remove(done);
            try
            {
                var socket = await done;
                winnerCts.Cancel();
                // Close sockets of attempts that also completed.
                foreach (var other in attempts)
                {
                    _ = other.ContinueWith(t => { if (t.IsCompletedSuccessfully) t.Result.Dispose(); }, TaskScheduler.Default);
                }
                return socket;
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException or TimeoutException)
            {
                last = ex;
            }
        }
        ct.ThrowIfCancellationRequested();
        throw last ?? new SocketException((int)SocketError.TimedOut);
    }

    private static async Task<Socket> TryOneAsync(IPAddress address, int port, TimeSpan delay, CancellationToken ct)
    {
        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, ct);
        }
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(PerAddressTimeout);
        try
        {
            await socket.ConnectAsync(address, port, timeout.Token);
            return socket;
        }
        catch
        {
            socket.Dispose();
            if (!ct.IsCancellationRequested && timeout.IsCancellationRequested)
            {
                throw new TimeoutException($"connect timeout ({address.AddressFamily})");
            }
            throw;
        }
    }
}
