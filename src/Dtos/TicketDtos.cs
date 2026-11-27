namespace TicketAPI.Dtos;

public record CreateTicketRequest(string Title, string Subject);

public record UpdateTicketRequest(string Title, string Subject, string Status);
