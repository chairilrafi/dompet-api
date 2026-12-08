namespace Dompet.Api.Models;

public enum CategoryType { Income, Expense }

public class Category
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public CategoryType Type { get; set; }

    /// <summary>
    /// Kalau true, transaksi berkategori ini tidak dihitung di ringkasan, breakdown,
    /// tren, maupun rekap dompet. Dipakai untuk perpindahan dana internal (Topup antar
    /// dompet) dan transaksi uji coba developer, supaya tidak menggelembungkan
    /// pemasukan/pengeluaran. Saldo dompet tetap dihitung penuh.
    /// </summary>
    public bool ExcludeFromReports { get; set; }
}
