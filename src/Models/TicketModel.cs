namespace TicketAPI.Model;

public class Ticket
{
    public int Id { get; set; }              
    public string Title { get; set; } = "";
    public string Status { get; set; } = "Open";
    public string Subject {get; set;} = "";
    public int UserId{get; set;}
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; } 
    public DateTime? FinishedAt {get; set; }
    public int TenantId {get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTime? ProcessedAt { get; set; }
}
