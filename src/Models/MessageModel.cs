namespace TicketAPI.Model;
public class Message
{
    public int Id { get; set; }
    public int TicketId { get; set; }     
    public int AuthorId { get; set; }      
    public string Content { get; set; } = "";
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
    public int TenantId {get; set; }
}