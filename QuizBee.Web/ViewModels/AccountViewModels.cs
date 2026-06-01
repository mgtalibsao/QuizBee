using System.ComponentModel.DataAnnotations;

namespace QuizBee.Web.ViewModels;

public sealed class LoginViewModel
{
    [Required, MaxLength(80)] public string Username { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
}

public sealed class GuestPlayViewModel
{
    public string Pin { get; set; } = "";
    public string Nickname { get; set; } = "";
}

public sealed class ChangePasswordViewModel
{
    [Required, DataType(DataType.Password)] public string CurrentPassword { get; set; } = "";
    [Required, MinLength(12), DataType(DataType.Password)] public string NewPassword { get; set; } = "";
    [Required, DataType(DataType.Password), Compare(nameof(NewPassword))] public string ConfirmPassword { get; set; } = "";
}
