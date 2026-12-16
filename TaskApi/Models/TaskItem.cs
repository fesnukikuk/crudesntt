namespace crudesnt.Models; // Namespace untuk Entity database

// Entity TaskItem: representasi tabel "Tasks" di database yang dipetakan oleh Entity Framework Core
public class TaskItem
{
    public int Id { get; set; } // Primary Key integer auto-increment di database

    public string Title { get; set; } = string.Empty; // Judul tugas

    public string? Description { get; set; } // Deskripsi opsional (tanda '?' artinya boleh bernilai null)

    public bool IsCompleted { get; set; } // Status selesai (true = selesai, false = belum selesai)

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow; // Waktu pembuatan dalam zona waktu standar UTC

    public string UserId { get; set; } = string.Empty; // Foreign Key pemilik tugas (kunci utama pencegahan celah BOLA/IDOR)

    public User? User { get; set; } // Navigation Property EF Core menuju pemilik tugas di tabel Users
}
