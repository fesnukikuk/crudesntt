namespace crudesnt.Models; // Namespace untuk Entity database

// Entity User khusus Microsoft Account (TIDAK ada kolom PasswordHash karena autentikasi 100% ditangani Microsoft Entra ID!)
public class User
{
    public string Id { get; set; } = string.Empty; // Primary Key menggunakan Microsoft Object ID ("oid" / "sub") yang stabil

    public string FullName { get; set; } = string.Empty; // Nama tampilan yang disinkronkan dari profil akun Microsoft

    public string Email { get; set; } = string.Empty; // Email akun Microsoft unik (diindeks Unique di AppDbContext)

    public string Role { get; set; } = "User"; // Peran lokal aplikasi untuk kebutuhan otorisasi tambahan (RBAC)

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow; // Waktu pertama kali masuk ke aplikasi (UTC)

    public DateTime LastLoginAt { get; set; } = DateTime.UtcNow; // Waktu login Microsoft terakhir untuk jejak audit (UTC)

    public ICollection<TaskItem> Tasks { get; set; } = new List<TaskItem>(); // Navigation Property EF Core: 1 User memiliki banyak TaskItem
}
