using System.Text.Json.Serialization;

namespace TicketAPI.Model;
public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int? OrganizationId { get; set; }
    public bool IsAdmin { get; set; }

    [JsonIgnore]
    public string? PasswordHash { get; set; }
}
