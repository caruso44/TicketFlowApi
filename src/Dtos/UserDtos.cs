namespace TicketAPI.Dtos;

public record CreateUserRequest(string Name, string Email, int OrganizationId);

public record UpdateUserRequest(string Name, string Email, int OrganizationId);
