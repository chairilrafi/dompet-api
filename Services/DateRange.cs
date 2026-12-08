using System.Globalization;

namespace Dompet.Api.Services;

/// <summary>
/// Konversi tanggal dari query string / body jadi instant UTC.
///
/// Transaksi disimpan sebagai timestamptz pada tengah malam waktu lokal user
/// (Asia/Makassar, UTC+8). Klien mengirim tanggal tanpa offset ("2026-09-01"),
/// yang kalau dibaca mentah oleh model binder akan dianggap 00:00 UTC — akibatnya
/// transaksi 00:00 WITA (= 16:00 UTC hari sebelumnya) tidak ikut terambil.
///
/// Semua tanggal tanpa offset karenanya diinterpretasikan sebagai waktu lokal,
/// bukan UTC. Tanggal yang sudah punya offset/Z dipakai apa adanya.
/// </summary>
public static class DateRange
{
    public static readonly TimeSpan LocalOffset = TimeSpan.FromHours(8);

    /// <summary>Konversi waktu lokal (tanpa Kind) ke instant UTC ber-Kind Utc.</summary>
    private static DateTime LocalToUtc(DateTime local) =>
        DateTime.SpecifyKind(
            DateTime.SpecifyKind(local, DateTimeKind.Unspecified) - LocalOffset,
            DateTimeKind.Utc);

    private static readonly string[] DateOnlyFormats =
    {
        "yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm",
        "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm",
    };

    public static bool TryParse(string? value, out DateTime utc)
    {
        utc = default;
        if (string.IsNullOrWhiteSpace(value)) return false;

        var s = value.Trim();

        // Punya zona eksplisit (Z atau +/-HH:mm di belakang jam) -> percaya nilai itu.
        if (s.EndsWith('Z') || s.EndsWith('z') ||
            (s.Length > 10 && (s[^6] == '+' || s[^6] == '-')))
        {
            if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var dto))
            {
                utc = dto.UtcDateTime;
                return true;
            }
        }

        // Tanpa zona: anggap waktu lokal (WITA) lalu ubah ke UTC.
        DateTime parsed;
        foreach (var fmt in DateOnlyFormats)
        {
            if (DateTime.TryParseExact(s, fmt, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out parsed))
            {
                utc = LocalToUtc(parsed);
                return true;
            }
        }

        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
        {
            utc = LocalToUtc(parsed);
            return true;
        }

        return false;
    }

    /// <summary>Awal hari lokal yang mengandung <paramref name="utc"/>.</summary>
    public static DateTime StartOfLocalDay(DateTime utc) =>
        LocalToUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(LocalOffset).Date);

    /// <summary>
    /// Normalisasi DateTime dari body JSON. Nilai tanpa Kind (dikirim sebagai
    /// "2026-09-01" polos) dibaca sebagai tengah malam waktu lokal, bukan UTC.
    /// </summary>
    public static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => LocalToUtc(value),
    };

    /// <summary>Awal hari lokal berikutnya (eksklusif).</summary>
    public static DateTime EndOfLocalDay(DateTime utc) =>
        StartOfLocalDay(utc).AddDays(1);

    /// <summary>Awal bulan lokal untuk (year, month). Hasil dalam UTC.</summary>
    public static DateTime LocalMonthStart(int year, int month) =>
        LocalToUtc(new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Unspecified));

    /// <summary>Awal bulan lokal berikutnya. Hasil dalam UTC.</summary>
    public static DateTime LocalMonthEnd(int year, int month) =>
        LocalMonthStart(year, month).AddMonths(1);
}
