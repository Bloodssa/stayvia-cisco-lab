using System.ComponentModel.DataAnnotations;

namespace db1.Entities.Dto
{
    /*
     * REQUEST
     */
    public record RegisterRequest(
        string FirstName,
        string LastName,
        string Username, 
        string Email,
        string ContactNumber, 
        AddressInput Address, 
        string Password
    );

    public record LoginRequest(
        string Username,
        string Password
    );

    public record UserDto(
        long UserId,
        string FirstName,
        string LastName,
        string FullName,
        string UserName,
        string Email,
        string ContactNumber,
        Address? Address,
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
        [Required(ErrorMessage = "First name is required.")]
        [StringLength(50, ErrorMessage = "First name can be up to 50 characters.")]
        public string? FirstName { get; set; }

        [Required(ErrorMessage = "Last name is required.")]
        [StringLength(50, ErrorMessage = "Last name can be up to 50 characters.")]
        public string? LastName { get; set; }

        [Required(ErrorMessage = "Username is required.")]
        [StringLength(50, MinimumLength = 3, ErrorMessage = "Username must be 3-50 characters.")]
        public string? Username { get; set; }

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string? Email { get; set; }

        public string CountryCode { get; set; } = "+63";

        [Required(ErrorMessage = "Contact number is required.")]
        public string? ContactNumber { get; set; }

        public AddressInput Address { get; set; } = new();

        [Required(ErrorMessage = "Password is required.")]
        [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
        public string? Password { get; set; }

        [Required(ErrorMessage = "Confirm your password.")]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
        public string? ConfirmPassword { get; set; }
    }
}
