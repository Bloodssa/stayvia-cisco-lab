using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Security;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace db1.Services.Implementation
{
    public class AccountService : IAccountService
    {
        private readonly IUserRepository _userRepo;
        private readonly IPasswordHasher _hasher;
        private readonly ICurrentUser _currentUser;

        private static readonly Regex ContactRegex = new(@"^[0-9+\-\s()]{7,25}$", RegexOptions.Compiled);

        public AccountService(
            IUserRepository userRepo,
            IPasswordHasher hasher,
            ICurrentUser currentUser)
        {
            _userRepo = userRepo;
            _hasher = hasher;
            _currentUser = currentUser;
        }

        public async Task<ServiceResult<GuestProfileDto>> GetProfileAsync()
        {
            var current = _currentUser.User;
            if (current is null || current.Role != UserRoles.Guest)
                return ServiceResult<GuestProfileDto>.Fail("Please log in as a guest.");

            try
            {
                var user = await _userRepo.GetByIdAsync(current.UserId);
                if (user is null)
                    return ServiceResult<GuestProfileDto>.Fail("Account not found.");

                bool isGoogle = !string.IsNullOrWhiteSpace(user.GoogleId);
                string signInMethod = isGoogle ? "Google" : "Password";

                return ServiceResult<GuestProfileDto>.Ok(new GuestProfileDto(
                    UserId: user.UserId,
                    FullName: user.FullName,
                    Username: user.Username,
                    Email: user.Email,
                    ContactNumber: user.ContactNumber,
                    Address: user.Address,
                    SignInMethod: signInMethod,
                    IsGoogleLinked: isGoogle));
            }
            catch
            {
                return ServiceResult<GuestProfileDto>.Fail("Unable to load your profile right now.");
            }
        }

        public async Task<ServiceResult<User>> UpdateProfileAsync(UpdateProfileRequest request)
        {
            var current = _currentUser.User;
            if (current is null || current.Role != UserRoles.Guest)
                return ServiceResult<User>.Fail("Please log in as a guest.");

            string fullName = request.FullName?.Trim() ?? "";
            string emailInput = request.Email?.Trim().ToLowerInvariant() ?? "";
            string contact = request.ContactNumber?.Trim() ?? "";
            string address = request.Address?.Trim() ?? "";

            if (fullName.Length is < 2 or > 100)
                return ServiceResult<User>.Fail("Full name must be between 2 and 100 characters.");

            if (!ContactRegex.IsMatch(contact))
                return ServiceResult<User>.Fail("Contact number must be 7–25 characters (digits, spaces, +, -, parentheses).");

            if (address.Length is < 5 or > 255)
                return ServiceResult<User>.Fail("Address must be between 5 and 255 characters.");

            try
            {
                var user = await _userRepo.GetByIdAsync(current.UserId);
                if (user is null)
                    return ServiceResult<User>.Fail("Account not found.");

                bool isGoogle = !string.IsNullOrWhiteSpace(user.GoogleId);
                string finalEmail = user.Email;

                if (isGoogle)
                {
                    if (!string.IsNullOrWhiteSpace(emailInput)
                        && !string.Equals(emailInput, user.Email, StringComparison.OrdinalIgnoreCase))
                    {
                        return ServiceResult<User>.Fail("Your email is managed by Google sign-in.");
                    }
                }
                else
                {
                    if (!IsValidEmail(emailInput) || emailInput.Length > 255)
                        return ServiceResult<User>.Fail("Please enter a valid email address.");

                    if (await _userRepo.EmailExistsAsync(emailInput, user.UserId))
                        return ServiceResult<User>.Fail("That email is already used by another account.");

                    finalEmail = emailInput;
                }

                await _userRepo.UpdateProfileAsync(user.UserId, fullName, finalEmail, contact, address);

                user.FullName = fullName;
                user.Email = finalEmail;
                user.ContactNumber = contact;
                user.Address = address;

                return ServiceResult<User>.Ok(user);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<User>.Fail("That email is already used by another account.");
            }
            catch
            {
                return ServiceResult<User>.Fail("Unable to save your profile right now.");
            }
        }

        public async Task<ServiceResult<bool>> ChangePasswordAsync(ChangePasswordRequest request)
        {
            var current = _currentUser.User;
            if (current is null || current.Role != UserRoles.Guest)
                return ServiceResult<bool>.Fail("Please log in as a guest.");

            try
            {
                var user = await _userRepo.GetByIdAsync(current.UserId);
                if (user is null)
                    return ServiceResult<bool>.Fail("Account not found.");

                if (!string.IsNullOrWhiteSpace(user.GoogleId))
                    return ServiceResult<bool>.Fail("You sign in with Google, so there's no password to change.");

                if (string.IsNullOrEmpty(request.CurrentPassword) || !_hasher.Verify(request.CurrentPassword, user.Password))
                    return ServiceResult<bool>.Fail("Current password is incorrect.");

                string newPwd = request.NewPassword ?? "";
                if (newPwd.Length is < 8 or > 72 || !newPwd.Any(char.IsLetter) || !newPwd.Any(char.IsDigit))
                    return ServiceResult<bool>.Fail("New password must be 8–72 characters with at least one letter and one number.");

                if (string.Equals(newPwd, request.CurrentPassword, StringComparison.Ordinal))
                    return ServiceResult<bool>.Fail("New password must be different from your current password.");

                if (!string.Equals(newPwd, request.ConfirmPassword, StringComparison.Ordinal))
                    return ServiceResult<bool>.Fail("Password confirmation does not match.");

                string hashed = _hasher.Hash(newPwd);
                await _userRepo.UpdatePasswordAsync(user.UserId, hashed);
                return ServiceResult<bool>.Ok(true);
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to update your password right now.");
            }
        }

        private static bool IsValidEmail(string email)
        {
            try { return new MailAddress(email).Address == email; }
            catch (FormatException) { return false; }
        }
    }
}

