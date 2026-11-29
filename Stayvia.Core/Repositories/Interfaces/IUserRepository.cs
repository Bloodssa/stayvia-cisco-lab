using db1.Entities;

namespace db1.Repositories.Interfaces
{
    public interface IUserRepository
    {
        Task<User?> GetByIdAsync(long userId);
        Task<User?> GetByUsernameOrEmailAsync(string identifier);
        Task<User?> GetByGoogleIdAsync(string googleId);
        Task<User?> GetByEmailAsync(string email);
        Task<bool> UsernameExistsAsync(string username);
        Task<bool> EmailExistsAsync(string email);
        Task<long> CreateAsync(User user);
        Task LinkGoogleAsync(long userId, string googleId);
    }
}