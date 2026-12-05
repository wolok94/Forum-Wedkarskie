using System.ComponentModel.DataAnnotations;

namespace backend.DTOs.Auth;

public class LoginRequest
{
    [Required(ErrorMessage = "Podaj e-mail lub nazwę użytkownika.")]
    public string Login { get; set; } = string.Empty;

    [Required(ErrorMessage = "Hasło jest wymagane.")]
    public string Password { get; set; } = string.Empty;
}