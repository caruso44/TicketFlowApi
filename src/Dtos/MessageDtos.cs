namespace TicketAPI.Dtos;

public record CreateMessageRequest(int AuthorId, string Content);

public record UpdateMessageRequest(string Content);
