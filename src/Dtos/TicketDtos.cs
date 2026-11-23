namespace TicketAPI.Dtos;

public record CreateTicketRequest(string Title, string Subject, int UserId);

public record UpdateTicketRequest(string Title, string Subject, string Status);
