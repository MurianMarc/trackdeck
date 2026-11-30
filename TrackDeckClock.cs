using System.Buffers.Binary;
using System.Net.Sockets;

namespace TrackDeck;

internal sealed class TrackDeckClock
{
    private static readonly DateTimeOffset NtpEpoch = new(1900, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly TimeProvider _system;
    private (DateTimeOffset Utc, long Timestamp)? _sample;

    public TrackDeckClock(TimeProvider system) => _system = system;

    public DateTimeOffset LocalTime(DateTimeOffset utc) => TimeZoneInfo.ConvertTime(utc, _system.LocalTimeZone);

    public (DateTimeOffset Utc, string Source) Read() =>
        _sample is { } sample && _system.GetElapsedTime(sample.Timestamp) < TimeSpan.FromMinutes(20)
            ? (sample.Utc + _system.GetElapsedTime(sample.Timestamp), "Internet UTC")
            : (_system.GetUtcNow(), "Windows");

    public async Task<bool> SynchronizeAsync(CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        bool synchronized = false;
        try
        {
            using var client = new UdpClient();
            var addresses = await System.Net.Dns.GetHostAddressesAsync("time.cloudflare.com", AddressFamily.InterNetwork, timeout.Token);
            if (addresses.Length == 0) return false;
            client.Connect(addresses[0], 123);
            var request = new byte[48];
            request[0] = 0x23;
            System.Security.Cryptography.RandomNumberGenerator.Fill(request.AsSpan(40, 8));
            long started = _system.GetTimestamp();
            await client.SendAsync(request.AsMemory(), timeout.Token);
            var response = (await client.ReceiveAsync(timeout.Token)).Buffer;
            long received = _system.GetTimestamp();
            var elapsed = _system.GetElapsedTime(started, received);
            if (response.Length < 48 || (response[0] >> 6) == 3 || (response[0] & 7) != 4
                || response[1] is 0 or > 15 || !response.AsSpan(24, 8).SequenceEqual(request.AsSpan(40, 8)))
                return false;

            uint seconds = BinaryPrimitives.ReadUInt32BigEndian(response.AsSpan(40, 4));
            uint fraction = BinaryPrimitives.ReadUInt32BigEndian(response.AsSpan(44, 4));
            if (seconds == 0 && fraction == 0) return false;
            const double eraSize = 4294967296;
            double era = Math.Round(((_system.GetUtcNow() - NtpEpoch).TotalSeconds - seconds) / eraSize);
            DateTimeOffset utc = NtpEpoch.AddSeconds(seconds + era * eraSize + fraction / eraSize) + elapsed / 2;
            if (cancellation.IsCancellationRequested) return false;
            _sample = (utc, received);
            synchronized = true;
            return true;
        }
        catch (Exception error) when (error is SocketException or OperationCanceledException)
        {
            return false;
        }
        finally
        {
            if (!synchronized) _sample = null;
        }
    }
}
