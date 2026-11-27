namespace TicketAPI.Dtos;

public record CreateUserRequest(string Name, string Email, string? Password = null, bool IsAdmin = false);

public record UpdateUserRequest(string Name, string Email);

public record AssignOrganizationRequest(int? OrganizationId);
