using System.ComponentModel.DataAnnotations;

namespace TicketAPI.Model;
public class Login
{
    [Key]
    public string Email { get; set; } = "";
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string Password {get; set; } = "";
} 