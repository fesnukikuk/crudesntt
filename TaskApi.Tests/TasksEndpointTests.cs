using System.Net;                 // HttpStatusCode (200, 201, 204, 400, 401, 403, 404)
using System.Net.Http.Json;       // PostAsJsonAsync, PutAsJsonAsync, GetFromJsonAsync, ReadFromJsonAsync
using Microsoft.Extensions.Options;
using crudesnt .Auth;
using crudesnt .DTOs;
using crudesnt .Middleware;
using Xunit;                      // Tech stack xUnit ([Fact], [Theory], [InlineData], Assert)

namespace crudesnt .Tests;

public class TasksEndpointTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public TasksEndpointTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    // Helper: membuat HttpClient yang mensimulasikan akun Microsoft tertentu + header Anti-CSRF
    private HttpClient CreateMicrosoftClient(string userId, string email, string fullName, bool includeCsrfHeader = true)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestMicrosoftAuthHandler.UserIdHeader, userId);
        client.DefaultRequestHeaders.Add(TestMicrosoftAuthHandler.UserEmailHeader, email);
        client.DefaultRequestHeaders.Add(TestMicrosoftAuthHandler.UserNameHeader, fullName);

        if (includeCsrfHeader)
        {
            client.DefaultRequestHeaders.Add(CsrfProtectionMiddleware.HeaderName, CsrfProtectionMiddleware.ExpectedValue);
        }

        return client;
    }

    [Fact] // Skenario 1: Monitoring Health Check
    public async Task HealthEndpoint_Returns200Healthy()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", body);
    }

    [Fact] // Skenario 2: Tanpa login Microsoft -> wajib ditolak 401 Unauthorized
    public async Task GetTasks_WithoutMicrosoftLogin_Returns401Unauthorized()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/v1/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory] // Skenario 3: Ketiga akun Microsoft terdaftar (User 1, 2, 3) SEMUANYA boleh mengakses API!
    [InlineData("ms-oid-1", CustomWebApplicationFactory.AllowedUser1Email, "User Satu")]
    [InlineData("ms-oid-2", CustomWebApplicationFactory.AllowedUser2Email, "User Dua")]
    [InlineData("ms-oid-3", CustomWebApplicationFactory.AllowedUser3Email, "User Tiga")]
    public async Task Allowed3MicrosoftUsers_CanAccessProfileAndTasks(string oid, string email, string name)
    {
        var client = CreateMicrosoftClient(oid, email, name);

        var meRes = await client.GetAsync("/api/v1/auth/me");
        var tasksRes = await client.GetAsync("/api/v1/tasks");

        Assert.Equal(HttpStatusCode.OK, meRes.StatusCode);
        Assert.Equal(HttpStatusCode.OK, tasksRes.StatusCode);

        var profile = await meRes.Content.ReadFromJsonAsync<AuthUserDto>();
        Assert.NotNull(profile);
        Assert.Equal(email, profile.Email);
        Assert.Equal("Microsoft", profile.Provider);
    }

    [Fact] // Skenario 4: User ke-4 (login akun Microsoft asli tapi TIDAK di daftar 3 user) -> WAJIB ditolak 403 Forbidden!
    public async Task FourthMicrosoftUser_NotInAllowlist_Returns403Forbidden()
    {
        var outsiderClient = CreateMicrosoftClient(
            "ms-oid-outsider",
            CustomWebApplicationFactory.NonAllowedUser4Email,
            "Orang Luar");

        var meRes = await outsiderClient.GetAsync("/api/v1/auth/me");
        var tasksRes = await outsiderClient.GetAsync("/api/v1/tasks");

        Assert.Equal(HttpStatusCode.Forbidden, meRes.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, tasksRes.StatusCode);
    }

    [Fact] // Skenario 5: Unit Test batas keras — konfigurasi lebih dari 3 user wajib error sejak startup!
    public void AllowedUserService_WithMoreThan3Users_ThrowsInvalidOperationException()
    {
        var options = Options.Create(new MicrosoftAuthOptions
        {
            AllowedUsers = new List<string>
            {
                "u1@outlook.com",
                "u2@outlook.com",
                "u3@outlook.com",
                "u4@outlook.com" // Melebihi batas maksimal 3 user!
            }
        });

        Assert.Throws<InvalidOperationException>(() => new AllowedUserService(options));
    }

    [Fact] // Skenario 6: Keamanan Cookie BFF — request POST tanpa header "X-CSRF: 1" wajib ditolak 403 Forbidden!
    public async Task CreateTask_WithoutCsrfHeader_Returns403Forbidden()
    {
        var clientWithoutCsrf = CreateMicrosoftClient(
            "ms-oid-1",
            CustomWebApplicationFactory.AllowedUser1Email,
            "User Satu",
            includeCsrfHeader: false);

        var response = await clientWithoutCsrf.PostAsJsonAsync("/api/v1/tasks", new CreateTaskDto { Title = "Tes CSRF" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact] // Skenario 7: Validasi otomatis DTO [ApiController] -> 400 Bad Request
    public async Task CreateTask_WithEmptyTitle_Returns400BadRequest()
    {
        var client = CreateMicrosoftClient("ms-oid-1", CustomWebApplicationFactory.AllowedUser1Email, "User Satu");

        var response = await client.PostAsJsonAsync("/api/v1/tasks", new CreateTaskDto { Title = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact] // Skenario 8: End-to-End CRUD (Create -> Read -> Update -> Delete) untuk akun Microsoft terdaftar
    public async Task FullCrudFlow_ForAllowedMicrosoftUser_WorksEndToEnd()
    {
        var client = CreateMicrosoftClient("ms-oid-1", CustomWebApplicationFactory.AllowedUser1Email, "User Satu");

        // 1. CREATE
        var createRes = await client.PostAsJsonAsync("/api/v1/tasks", new CreateTaskDto
        {
            Title = "Integrasi Login Microsoft",
            Description = "Hanya untuk 3 user terpilih"
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        Assert.NotNull(createRes.Headers.Location);

        var created = await createRes.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(created);
        Assert.False(created.IsCompleted);

        // 2. READ
        var paged = await client.GetFromJsonAsync<PagedResponse<TaskResponseDto>>("/api/v1/tasks?page=1&pageSize=10");
        Assert.NotNull(paged);
        Assert.Contains(paged.Items, t => t.Id == created.Id);

        // 3. UPDATE
        var updateRes = await client.PutAsJsonAsync($"/api/v1/tasks/{created.Id}", new UpdateTaskDto
        {
            Title = "Integrasi Login Microsoft Selesai",
            Description = "Terverifikasi",
            IsCompleted = true
        });
        Assert.Equal(HttpStatusCode.NoContent, updateRes.StatusCode);

        var updated = await client.GetFromJsonAsync<TaskResponseDto>($"/api/v1/tasks/{created.Id}");
        Assert.NotNull(updated);
        Assert.True(updated.IsCompleted);

        // 4. DELETE
        var deleteRes = await client.DeleteAsync($"/api/v1/tasks/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteRes.StatusCode);

        var afterDelete = await client.GetAsync($"/api/v1/tasks/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact] // Skenario 9: Anti-BOLA antar 3 user terdaftar — User 2 TIDAK BOLEH baca/hapus tugas milik User 1!
    public async Task AntiBola_AllowedUser2CannotAccessOrDeleteAllowedUser1Task_Returns404()
    {
        var clientUser1 = CreateMicrosoftClient("ms-oid-1", CustomWebApplicationFactory.AllowedUser1Email, "User Satu");
        var clientUser2 = CreateMicrosoftClient("ms-oid-2", CustomWebApplicationFactory.AllowedUser2Email, "User Dua");

        var createRes = await clientUser1.PostAsJsonAsync("/api/v1/tasks", new CreateTaskDto
        {
            Title = "Tugas Privat User 1"
        });
        var taskOfUser1 = await createRes.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(taskOfUser1);

        // User 2 (meskipun juga masuk daftar 3 user) mencoba mengintip & menghapus tugas milik User 1
        var user2GetRes = await clientUser2.GetAsync($"/api/v1/tasks/{taskOfUser1.Id}");
        var user2DeleteRes = await clientUser2.DeleteAsync($"/api/v1/tasks/{taskOfUser1.Id}");

        Assert.Equal(HttpStatusCode.NotFound, user2GetRes.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, user2DeleteRes.StatusCode);

        // Pastikan data User 1 masih utuh
        var user1CheckRes = await clientUser1.GetAsync($"/api/v1/tasks/{taskOfUser1.Id}");
        Assert.Equal(HttpStatusCode.OK, user1CheckRes.StatusCode);
    }

    [Fact] // Skenario 10: Endpoint publik /auth/status mengembalikan konfigurasi Bahasa Indonesia & TIDAK membocorkan 3 email!
    public async Task AuthStatus_ReturnsIndonesianMicrosoftOnlyConfig_WithoutLeakingAllowedEmails()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/v1/auth/status");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var rawBody = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(CustomWebApplicationFactory.AllowedUser1Email, rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(CustomWebApplicationFactory.AllowedUser2Email, rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(CustomWebApplicationFactory.AllowedUser3Email, rawBody, StringComparison.OrdinalIgnoreCase);

        var status = await response.Content.ReadFromJsonAsync<AuthStatusDto>();
        Assert.NotNull(status);
        Assert.Equal("MicrosoftOnly", status.AuthMode);
        Assert.Equal(3, status.MaxAllowedUsers);
        Assert.Equal("id-ID", status.UiLocales);
        Assert.True(status.IsMicrosoftConfigured);
        Assert.True(status.AutoRedirectToMicrosoft);
        Assert.False(status.IsDevMockLoginActive);
    }
}
