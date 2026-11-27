namespace TicketAPI.Dtos;

public record CreateLoginRequest(string Name, string Email, string Password, string Token);

public record SendCodeRequest(string Email);

public record UpdateLoginRequest(string Email, string OldPassword, string NewPassword);

public record LoginRequest(string Email, string Password);
