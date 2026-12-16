using Microsoft.EntityFrameworkCore; // Tech stack Entity Framework Core (ORM) untuk memetakan objek C# ke tabel SQL
using crudesnt.Models;

namespace crudesnt.Data; // Namespace khusus lapisan akses data (Data Access Layer)

// AppDbContext adalah pusat sesi komunikasi antara aplikasi .NET dan database (SQLite/PostgreSQL/SQL Server)
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { } // Menerima konfigurasi koneksi via Dependency Injection

    public DbSet<User> Users => Set<User>();         // Merepresentasikan tabel "Users" untuk query LINQ
    public DbSet<TaskItem> Tasks => Set<TaskItem>(); // Merepresentasikan tabel "Tasks" untuk query LINQ

    protected override void OnModelCreating(ModelBuilder modelBuilder) // Fluent API: konfigurasi aturan & indeks database
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity => // Aturan skema tabel Users
        {
            entity.HasIndex(u => u.Email).IsUnique(); // Unique Index: database menolak 2 akun dengan email yang sama
            entity.Property(u => u.FullName).HasMaxLength(100).IsRequired(); // Batas panjang kolom di level database
            entity.Property(u => u.Email).HasMaxLength(200).IsRequired();
        });

        modelBuilder.Entity<TaskItem>(entity => // Aturan skema tabel Tasks
        {
            entity.Property(t => t.Title).HasMaxLength(120).IsRequired(); // Kolom Title wajib & maks 120 karakter
            entity.Property(t => t.Description).HasMaxLength(500);
            entity.HasIndex(t => new { t.UserId, t.CreatedAt }); // Composite Index: mempercepat filter per user & urutan terbaru

            entity.HasOne(t => t.User)                   // Relasi 1 TaskItem dimiliki oleh 1 User
                  .WithMany(u => u.Tasks)                // 1 User bisa memiliki banyak TaskItem
                  .HasForeignKey(t => t.UserId)          // Foreign Key menggunakan kolom UserId
                  .OnDelete(DeleteBehavior.Cascade);     // Jika User dihapus, seluruh tugas miliknya ikut terhapus otomatis
        });
    }
}
