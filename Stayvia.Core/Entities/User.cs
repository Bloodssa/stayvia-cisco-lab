namespace db1.Entities
{
    /// <summary>
    /// Represents a user (Guest, FrontDesk, or Admin) in the system
    /// Guests are users with Role = "Guest"
    /// </summary>
    public class User
    {
        public long UserId { get; set; }
        public string? GoogleId { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string FullName => $"{FirstName} {LastName}".Trim();
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string Role { get; set; } = "Guest"; // Guest, FrontDesk, Admin
        public string ContactNumber { get; set; } = string.Empty;
        public Address? Address { get; set; }
        // has_password = 0 when account was created by Google sign-in with no real password yet
        public bool HasPassword { get; set; } = true;
    }
}
