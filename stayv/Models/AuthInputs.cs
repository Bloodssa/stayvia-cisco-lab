using System.ComponentModel.DataAnnotations;

namespace stayv.Models
{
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
        [StringLength(50, MinimumLength = 3, ErrorMessage = "Username must be 3 to 50 characters.")]
        [RegularExpression(@"^[A-Za-z0-9_.]+$", ErrorMessage = "Use letters, numbers, dots or underscores only.")]
        public string? Username { get; set; }

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email.")]
        [StringLength(255)]
        public string? Email { get; set; }

        [Required(ErrorMessage = "Contact number is required.")]
        [StringLength(25)]
        public string? ContactNumber { get; set; }

        [Required(ErrorMessage = "Address is required.")]
        [StringLength(255)]
        public string? Address { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
        [StringLength(72)]
        public string? Password { get; set; }

        [Required(ErrorMessage = "Confirm your password.")]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
        public string? ConfirmPassword { get; set; }
    }
}
