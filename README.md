# dompet-api

Backend untuk aplikasi manajemen dompet. .NET 8 Web API + EF Core + ASP.NET Core Identity + JWT Bearer, terkoneksi ke PostgreSQL.

## Prasyarat

- .NET 8 SDK
- PostgreSQL 16+ (native via `brew services start postgresql@17`, port 5432, database `Dompet`)
- `dotnet-ef` tool (untuk migrasi):
  ```bash
  dotnet tool install --global dotnet-ef --version 8.0.11
  ```
  > Catatan: pastikan `DOTNET_ROOT="$HOME/.dotnet"` dan `$HOME/.dotnet/tools` ada di `PATH` (lihat bagian Troubleshooting).

## Konfigurasi

Connection string ada di `appsettings.Development.json`:

```json
"ConnectionStrings": {
  "Default": "Host=localhost;Port=5432;Database=Dompet;Username=postgres;Password=postgres;"
}
```

Konfigurasi JWT juga di file yang sama (section `Jwt` — `Key`, `Issuer`, `Audience`, `ExpiryDays`).

Di produksi (Azure), semua ini di-override lewat **app settings** (environment variable), bukan file.

## Menjalankan

```bash
dotnet run          # http://localhost:8020
```

## Seed data demo

```bash
dotnet run -- seed
```

Isi: akun `demo@dompet.app` / `Demo123!`, 3 wallet, 8 kategori, 102 transaksi (6 bulan). Idempotent — skip kalau user demo sudah ada.

## Database

Membuat & menerapkan migrasi:

```bash
dotnet ef migrations add <NamaMigrasi>
dotnet ef database update
```

Migration existing: `InitialCreate` (PostgreSQL; migrasi lama SQL Server sudah dihapus).

## Test

```bash
dotnet test Dompet.sln
```

Test pakai `WebApplicationFactory` + SQLite in-memory (tanpa perlu SQL Server berjalan). Catatan: SQLite tidak mendukung beberapa translasi (agregat `decimal`, `DateTimeOffset`) — itu sebabnya sebagian agregasi/filter dijalankan di C#.

## Struktur

```
Controllers/         # Auth, Wallets, Categories, Transactions, Analytics
Data/                # AppDbContext, DbSeeder
Models/              # ApplicationUser, Wallet, Category, Transaction
DTOs/                # request/response (PagedResult<T>, dll)
Services/            # business logic + JWT
Middleware/          # ExceptionHandlingMiddleware (ProblemDetails global)
Migrations/          # EF Core migrations
Program.cs           # DI, Identity, JWT, CORS, middleware, seed command
Dompet.Api.Tests/    # xUnit integration + unit tests
```

## Endpoint

| Method | Path | Deskripsi |
|---|---|---|
| POST | `/api/auth/register` | Daftar akun, return JWT |
| POST | `/api/auth/login` | Login, return JWT |
| GET/POST/PUT/DELETE | `/api/wallets` | CRUD dompet |
| GET/POST/PUT/DELETE | `/api/categories` | CRUD kategori |
| GET/POST/PUT/DELETE | `/api/transactions` | CRUD transaksi |
| GET | `/api/analytics/summary` | Income/expense/net bulan berjalan |
| GET | `/api/analytics/by-category` | Breakdown pengeluaran per kategori |
| GET | `/api/analytics/monthly-trend` | Tren income/expense per bulan |

Semua endpoint kecuali auth butuh header `Authorization: Bearer <token>`.

### GET `/api/transactions`

Filter (query param, semua opsional): `dateFrom`, `dateTo`, `categoryId`, `walletId`, `type`.
Paging: `page` (default 1), `pageSize` (default 20).

Response (camelCase):

```json
{
  "items": [ { "id": 1, "walletId": 2, "amount": 50000, "date": "2026-08-20T00:00:00Z", ... } ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 102,
  "totalPages": 6
}
```

Create/update: field `date` opsional (`DateTime?`). Kalau tidak dikirim saat create → `UtcNow`; saat update → tanggal lama dipertahankan.

## Deployment (homelab)

Arsitektur:

```
dompet-web  → GHCR image → compose :3102 → Caddy dompet.chairil.net (+ LAN)
dompet-api  → GHCR image → compose :3101 → Caddy api-dompet.chairil.net (+ LAN)
Dompet DB   → Postgres shared homelab (bukan container sendiri)
```

Tiap push ke `main` → GitHub Actions build + push `:latest` → Watchtower auto-update (≤3 menit).

### 1. File terkait

- `Dockerfile`, `docker-compose.yml`, `.github/workflows/docker.yml` — di-commit
- `.env.example` — template secret, di-commit. `.env` asli (ada secret) hanya di server `/srv/compose/dompet-api/.env`, JANGAN commit

### 2. Setup sekali di server

```bash
# di homelab, siapkan DB + user di Postgres shared, lalu:
git clone git@github.com:chairilrafi11/dompet-api.git /srv/compose/dompet-api
cd /srv/compose/dompet-api
cp .env.example .env && nano .env   # isi ConnectionStrings__Default + Jwt__Key
docker compose up -d
```

### 3. Pindah data Azure → Postgres homelab (sekali saja)

```bash
# di Mac ini (DB lokal sudah berisi data Azure):
pg_dump -U chairil Dompet > dompet-20260913.sql
# copy file ke homelab, lalu restore:
psql -h <pg-homelab> -U <user> -d Dompet -f dompet-20260913.sql
```

Alternatif bila DB homelab masih kosong: `dotnet ef database update` (dengan `ConnectionStrings__Default` ke PG homelab) lalu `dotnet run -- seed` untuk data demo.

### 4. Azure lama (tetap jalan, dibekukan)

App Azure (API + SWA + SQL) tetap live apa adanya. Workflow Azure di repo ini sudah
dihapus, jadi push ke `main` TIDAK akan men-trigger deploy ke Azure — hanya
GitHub Actions `docker.yml` (GHCR → homelab via Watchtower) yang jalan.
Data Azure dan homelab berjalan terpisah dan akan divergen.

## Troubleshooting

- `dotnet ef` "You must install .NET" → tool versi salah / runtime tak ditemukan. Set di `~/.zshrc`:
  ```bash
  export PATH="$HOME/.dotnet:$PATH"
  export DOTNET_ROOT="$HOME/.dotnet"
  export PATH="$PATH:$HOME/.dotnet/tools"
  ```
- `dotnet test` error `MSB1011` (banyak project) → selalu `dotnet test Dompet.sln` atau sebut project-nya.
- Login 500 `ArgumentNullException int.Parse` → `Jwt__ExpiryDays` belum diset di app settings.
- Login 500 `Login failed for user` → password di connection string app settings salah.
- Request browser 404 di `/auth/login` → `VITE_API_URL` harus berakhir `/api`.
- 500 sesaat setelah deploy → app masih restart; tunggu lalu retry.
