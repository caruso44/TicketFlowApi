namespace TicketAPI.Dtos;

public record CreateLoginRequest(string Name, string Email, string Password);

public record UpdateLoginRequest(string Email, string OldPassword, string NewPassword);

public record LoginRequest(string Email, string Password);
