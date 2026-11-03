namespace stayv.Models
{
    public class User
    {
        public long UserId { get; set; }
        public string FullName { get; set; } = "";
        public string Username { get; set; } = "";
        public string Email { get; set; } = "";
        public string? GoogleId { get; set; }
        public string Password { get; set; } = "";
        public string Role { get; set; } = "Guest";
        public string ContactNumber { get; set; } = "";
        public string Address { get; set; } = "";
    }
}
