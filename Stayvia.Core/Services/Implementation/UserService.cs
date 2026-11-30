using System.Text.RegularExpressions;
using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Helpers;
using Stayvia.Core.Security;

namespace db1.Services.Implementation
{
    public class UserService : IUserService
    {
        private static readonly Regex UsernameRegex = new("^[A-Za-z0-9_.-]+$", RegexOptions.Compiled);
        private static readonly string[] AllRoles = [UserRoles.Guest, UserRoles.FrontDesk, UserRoles.Admin];

        private readonly IUserRepository _userRepo;
        private readonly IPasswordHasher _hasher;
        private readonly ICurrentUser _currentUser;

        public UserService(
            IUserRepository userRepo,
            IPasswordHasher hasher,
            ICurrentUser currentUser)
        {
            _userRepo = userRepo;
            _hasher = hasher;
            _currentUser = currentUser;
        }

        public async Task<ServiceResult<IReadOnlyList<UserListItem>>> GetAllAsync()
        {
            string? role = _currentUser.User?.Role;
            if (role is not (UserRoles.Admin or UserRoles.FrontDesk))
                return ServiceResult<IReadOnlyList<UserListItem>>.Fail("Only staff members can view users.");

            bool excludeAdmin = role != UserRoles.Admin;

            try
            {
                var list = await _userRepo.GetAllAsync(excludeAdmin);
                return ServiceResult<IReadOnlyList<UserListItem>>.Ok(list);
            }
            catch
            {
                return ServiceResult<IReadOnlyList<UserListItem>>.Fail("Unable to load users right now. Please try again.");
            }
        }

        public async Task<ServiceResult<UserListItem>> GetByIdAsync(long id)
        {
            string? role = _currentUser.User?.Role;
            if (role is not (UserRoles.Admin or UserRoles.FrontDesk))
                return ServiceResult<UserListItem>.Fail("Only staff members can view user details.");

            if (id <= 0)
                return ServiceResult<UserListItem>.Fail("User not found.");

            try
            {
                var user = await _userRepo.GetByIdAsync(id);
                if (user is null)
                    return ServiceResult<UserListItem>.Fail("User not found.");

                // FrontDesk must never see Admin accounts
                if (role != UserRoles.Admin && user.Role == UserRoles.Admin)
                    return ServiceResult<UserListItem>.Fail("User not found.");

                return ServiceResult<UserListItem>.Ok(new UserListItem(
                    user.UserId,
                    user.FirstName,
                    user.LastName,
                    user.FullName,
                    user.Username,
                    user.Email,
                    user.Role,
                    user.ContactNumber,
                    user.Address));
            }
            catch
            {
                return ServiceResult<UserListItem>.Fail("Unable to load user details right now. Please try again.");
            }
        }

        public async Task<ServiceResult<long>> CreateStaffAsync(SaveUserRequest request)
        {
            if (_currentUser.User?.Role != UserRoles.Admin)
                return ServiceResult<long>.Fail("Only administrators can manage users.");

            string firstName = request.FirstName?.Trim() ?? string.Empty;
            string lastName = request.LastName?.Trim() ?? string.Empty;
            string username = request.Username?.Trim() ?? string.Empty;
            string email = request.Email?.Trim() ?? string.Empty;
            string contactRaw = request.ContactNumber?.Trim() ?? string.Empty;
            string contact = string.IsNullOrWhiteSpace(contactRaw) ? string.Empty : PhoneNumbers.Normalize("+63", contactRaw);
            Address? address = request.Address is not null && !AddressHelper.IsEmpty(request.Address)
                ? AddressHelper.Normalize(request.Address)
                : null;
            string role = request.Role?.Trim() ?? string.Empty;
            string password = request.Password ?? string.Empty;

            string? validationError = ValidateCommon(firstName, lastName, username, email, role, contact, address);
            if (validationError is not null)
                return ServiceResult<long>.Fail(validationError);

            if (role is not (UserRoles.FrontDesk or UserRoles.Admin))
                return ServiceResult<long>.Fail("Staff accounts must have the Front desk or Admin role.");

            if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
                return ServiceResult<long>.Fail("Temporary password must be at least 8 characters.");

            try
            {
                if (await _userRepo.UsernameExistsAsync(username, null))
                    return ServiceResult<long>.Fail($"Username '{username}' is already taken.");

                if (await _userRepo.EmailExistsAsync(email, null))
                    return ServiceResult<long>.Fail($"Email '{email}' is already registered.");

                var user = new User
                {
                    FirstName = firstName,
                    LastName = lastName,
                    Username = username,
                    Email = email,
                    Password = _hasher.Hash(password),
                    Role = role,
                    ContactNumber = contact,
                    Address = address
                };

                long id = await _userRepo.CreateAsync(user);
                return ServiceResult<long>.Ok(id);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<long>.Fail("Username or email is already in use.");
            }
            catch
            {
                return ServiceResult<long>.Fail("Unable to create the user account right now. Please try again.");
            }
        }

        public async Task<ServiceResult<bool>> UpdateAsync(long id, SaveUserRequest request)
        {
            if (_currentUser.User?.Role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only administrators can manage users.");

            if (id <= 0)
                return ServiceResult<bool>.Fail("User not found.");

            string firstName = request.FirstName?.Trim() ?? string.Empty;
            string lastName = request.LastName?.Trim() ?? string.Empty;
            string username = request.Username?.Trim() ?? string.Empty;
            string email = request.Email?.Trim() ?? string.Empty;
            string contactRaw = request.ContactNumber?.Trim() ?? string.Empty;
            string contact = string.IsNullOrWhiteSpace(contactRaw) ? string.Empty : PhoneNumbers.Normalize("+63", contactRaw);
            Address? address = request.Address is not null && !AddressHelper.IsEmpty(request.Address)
                ? AddressHelper.Normalize(request.Address, id)
                : null;
            string role = request.Role?.Trim() ?? string.Empty;

            string? validationError = ValidateCommon(firstName, lastName, username, email, role, contact, address);
            if (validationError is not null)
                return ServiceResult<bool>.Fail(validationError);

            try
            {
                var existing = await _userRepo.GetByIdAsync(id);
                if (existing is null)
                    return ServiceResult<bool>.Fail("User not found.");

                if (await _userRepo.UsernameExistsAsync(username, id))
                    return ServiceResult<bool>.Fail($"Username '{username}' is already taken.");

                if (await _userRepo.EmailExistsAsync(email, id))
                    return ServiceResult<bool>.Fail($"Email '{email}' is already registered.");

                bool updated = await _userRepo.UpdateAsync(new User
                {
                    UserId = id,
                    FirstName = firstName,
                    LastName = lastName,
                    Username = username,
                    Email = email,
                    Role = role,
                    ContactNumber = contact,
                    Address = address
                });

                return updated
                    ? ServiceResult<bool>.Ok(true)
                    : ServiceResult<bool>.Fail("User not found.");
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<bool>.Fail("Username or email is already in use.");
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to save user changes right now. Please try again.");
            }
        }

        public async Task<ServiceResult<bool>> AdminRemoveGoogleLinkAsync(long targetUserId)
        {
            if (_currentUser.User?.Role != UserRoles.Admin)
                return ServiceResult<bool>.Fail("Only administrators can manage users.");

            try
            {
                var user = await _userRepo.GetByIdAsync(targetUserId);
                if (user is null)
                    return ServiceResult<bool>.Fail("User not found.");

                if (!user.HasPassword)
                    return ServiceResult<bool>.Fail("This user has no password yet. They must set a password before you can remove their Google link.");

                await _userRepo.ClearGoogleIdAsync(targetUserId);
                return ServiceResult<bool>.Ok(true);
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to remove Google link right now.");
            }
        }

        private static string? ValidateCommon(string firstName, string lastName, string username, string email, string role, string contact, Address? address)
        {
            if (string.IsNullOrWhiteSpace(firstName) || firstName.Length > 50)
                return "First name is required (max 50 characters).";

            if (string.IsNullOrWhiteSpace(lastName) || lastName.Length > 50)
                return "Last name is required (max 50 characters).";

            if (string.IsNullOrWhiteSpace(username) || username.Length < 3 || username.Length > 50 || !UsernameRegex.IsMatch(username))
                return "Username must be 3–50 characters (letters, digits, _, ., - only).";

            if (string.IsNullOrWhiteSpace(email) || email.Length > 255 || !email.Contains('@'))
                return "Please enter a valid email address.";

            if (!AllRoles.Contains(role))
                return "Please choose a valid user role.";

            if (!string.IsNullOrEmpty(contact) && !PhoneNumbers.IsValid(contact))
                return "Enter a valid phone number, e.g. 0917 123 4567.";

            if (address is not null && !AddressHelper.IsValid(address))
                return "Enter street, city, and country.";

            return null;
        }
    }
}

