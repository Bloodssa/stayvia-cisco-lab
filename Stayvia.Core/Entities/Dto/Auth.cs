using System.ComponentModel.DataAnnotations;

namespace db1.Entities.Dto
{
    /*
     * REQUEST
     */
    public record RegisterRequest(
        string FullName, 
        string Username, 
        string Email,
        string ContactNumber, 
        string Address, 
        string Password
    );

    public record LoginRequest(
        string Username,
        string Password
    );

    public record UserDto(
        long UserId,
        string FullName,
        string UserName,
        string Email,
        string ContactNumber,
        string Address,
        string Password
    );

    public record GoogleLoginRequest(
        string GoogleId, 
        string Email, 
        string FullName
    );



    /*
     * INPUT
     */
    public class LoginInput
    {
        [Required(ErrorMessage = "Enter your email or username.")]
        public string? Login { get; set; }

        [Required(ErrorMessage = "Enter your password.")]
        public string? Password { get; set; }
    }

    public class RegisterInput
    {
        [Required(ErrorMessage = "Full name is required.")]
        [StringLength(100)]
        public string? FullName { get; set; }

        [Required(ErrorMessage = "Username is required.")]
        [StringLength(50, MinimumLength = 3, ErrorMessage = "Username must be 3-50 characters.")]
        public string? Username { get; set; }

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string? Email { get; set; }

        [Required(ErrorMessage = "Contact number is required.")]
        [Phone(ErrorMessage = "Enter a valid contact number.")]
        public string? ContactNumber { get; set; }

        [Required(ErrorMessage = "Address is required.")]
        public string? Address { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
        public string? Password { get; set; }

        [Required(ErrorMessage = "Confirm your password.")]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
        public string? ConfirmPassword { get; set; }
    }
}
