using db1.Entities;
using db1.Entities.Dto;
using db1.Helpers;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Helpers;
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
        private static readonly Regex PwdLetterRegex = new(@"[A-Za-z]", RegexOptions.Compiled);
        private static readonly Regex PwdDigitRegex = new(@"[0-9]", RegexOptions.Compiled);

        public AccountService(
            IUserRepository userRepo,
            IPasswordHasher hasher,
            ICurrentUser currentUser)
        {
            _userRepo = userRepo;
            _hasher = hasher;
            _currentUser = currentUser;
        }

        // ── GetProfile ──────────────────────────────────────────────────────
        public async Task<ServiceResult<GuestProfileDto>> GetProfileAsync()
        {
            var current = _currentUser.User;
            if (current is null)
                return ServiceResult<GuestProfileDto>.Fail("Please log in.");

            try
            {
                var user = await _userRepo.GetByIdAsync(current.UserId);
                if (user is null)
                    return ServiceResult<GuestProfileDto>.Fail("Account not found.");

                return ServiceResult<GuestProfileDto>.Ok(ToDto(user));
            }
            catch
            {
                return ServiceResult<GuestProfileDto>.Fail("Unable to load your profile right now.");
            }
        }

        // ── UpdateProfile ───────────────────────────────────────────────────
        public async Task<ServiceResult<User>> UpdateProfileAsync(UpdateProfileRequest request)
        {
            var current = _currentUser.User;
            if (current is null)
                return ServiceResult<User>.Fail("Please log in.");

            string firstName = request.FirstName?.Trim() ?? "";
            string lastName = request.LastName?.Trim() ?? "";
            string emailInput = request.Email?.Trim().ToLowerInvariant() ?? "";
            string contactRaw = request.ContactNumber?.Trim() ?? "";
            string contact = string.IsNullOrWhiteSpace(contactRaw) ? "" : PhoneNumbers.Normalize("+63", contactRaw);
            var address = AddressHelper.Normalize(request.Address, current.UserId);

            if (firstName.Length is < 1 or > 50)
                return ServiceResult<User>.Fail("First name must be between 1 and 50 characters.");

            if (lastName.Length is < 1 or > 50)
                return ServiceResult<User>.Fail("Last name must be between 1 and 50 characters.");

            if (string.IsNullOrWhiteSpace(contact) || !PhoneNumbers.IsValid(contact))
                return ServiceResult<User>.Fail("Enter a valid phone number, e.g. 0917 123 4567.");

            if (!AddressHelper.IsValid(address))
                return ServiceResult<User>.Fail("Enter your street, city, and country.");

            try
            {
                var user = await _userRepo.GetByIdAsync(current.UserId);
                if (user is null)
                    return ServiceResult<User>.Fail("Account not found.");

                bool isGoogle = !string.IsNullOrWhiteSpace(user.GoogleId);
                string finalEmail = user.Email;

                if (isGoogle)
                {
                    // Email locked when Google is linked
                    if (!string.IsNullOrWhiteSpace(emailInput)
                        && !string.Equals(emailInput, user.Email, StringComparison.OrdinalIgnoreCase))
                        return ServiceResult<User>.Fail("Your email is managed by Google sign-in.");
                }
                else
                {
                    if (!IsValidEmail(emailInput) || emailInput.Length > 255)
                        return ServiceResult<User>.Fail("Please enter a valid email address.");

                    if (await _userRepo.EmailExistsAsync(emailInput, user.UserId))
                        return ServiceResult<User>.Fail("That email is already used by another account.");

                    finalEmail = emailInput;
                }

                // Keep existing contact when form sends empty (read-only fields)
                string finalContact = string.IsNullOrWhiteSpace(contact) ? user.ContactNumber : contact;
                var finalAddress = AddressHelper.IsEmpty(address) ? (user.Address ?? address) : address;

                await _userRepo.UpdateProfileAsync(user.UserId, firstName, lastName, finalEmail, finalContact, finalAddress);

                user.FirstName = firstName;
                user.LastName = lastName;
                user.Email = finalEmail;
                user.ContactNumber = finalContact;
                user.Address = finalAddress;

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

        // ── ChangePassword (only when HasPassword = true) ───────────────────
        public async Task<ServiceResult<bool>> ChangePasswordAsync(ChangePasswordRequest request)
        {
            var current = _currentUser.User;
            if (current is null)
                return ServiceResult<bool>.Fail("Please log in.");

            try
            {
                var user = await _userRepo.GetByIdAsync(current.UserId);
                if (user is null)
                    return ServiceResult<bool>.Fail("Account not found.");

                if (!user.HasPassword)
                    return ServiceResult<bool>.Fail("You have no password yet. Use 'Set a password' instead.");

                if (string.IsNullOrEmpty(request.CurrentPassword) || !_hasher.Verify(request.CurrentPassword, user.Password))
                    return ServiceResult<bool>.Fail("Current password is incorrect.");

                string? pwdError = ValidateNewPassword(request.NewPassword, request.CurrentPassword);
                if (pwdError is not null) return ServiceResult<bool>.Fail(pwdError);

                if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
                    return ServiceResult<bool>.Fail("Password confirmation does not match.");

                await _userRepo.UpdatePasswordAsync(user.UserId, _hasher.Hash(request.NewPassword!));
                return ServiceResult<bool>.Ok(true);
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to update your password right now.");
            }
        }

        // ── SetPassword (only when HasPassword = false) ─────────────────────
        public async Task<ServiceResult<bool>> SetPasswordAsync(SetPasswordRequest request)
        {
            var current = _currentUser.User;
            if (current is null)
                return ServiceResult<bool>.Fail("Please log in.");

            try
            {
                var user = await _userRepo.GetByIdAsync(current.UserId);
                if (user is null)
                    return ServiceResult<bool>.Fail("Account not found.");

                if (user.HasPassword)
                    return ServiceResult<bool>.Fail("You already have a password. Use Change password instead.");

                string? pwdError = ValidateNewPassword(request.NewPassword, null);
                if (pwdError is not null) return ServiceResult<bool>.Fail(pwdError);

                if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
                    return ServiceResult<bool>.Fail("Password confirmation does not match.");

                await _userRepo.SetPasswordAsync(user.UserId, _hasher.Hash(request.NewPassword!));

                // Return updated user
                user.HasPassword = true;
                user.Password = _hasher.Hash(request.NewPassword!);
                return ServiceResult<bool>.Ok(true);
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to set your password right now.");
            }
        }

        // ── CompleteProfile (all roles, any new sign-in with missing data) ──
        public async Task<ServiceResult<User>> CompleteProfileAsync(CompleteProfileRequest request)
        {
            var current = _currentUser.User;
            if (current is null)
                return ServiceResult<User>.Fail("Please log in.");

            string firstName = request.FirstName?.Trim() ?? "";
            string lastName = request.LastName?.Trim() ?? "";
            string contact = PhoneNumbers.Normalize("+63", request.ContactNumber);
            var address = AddressHelper.Normalize(request.Address, current.UserId);

            if (firstName.Length is < 1 or > 50)
                return ServiceResult<User>.Fail("First name must be between 1 and 50 characters.");

            if (lastName.Length is < 1 or > 50)
                return ServiceResult<User>.Fail("Last name must be between 1 and 50 characters.");

            if (!PhoneNumbers.IsValid(contact))
                return ServiceResult<User>.Fail("Enter a valid phone number, e.g. 0917 123 4567.");

            if (!AddressHelper.IsValid(address))
                return ServiceResult<User>.Fail("Enter your street, city, and country.");

            // Optional password when HasPassword = false
            if (!string.IsNullOrEmpty(request.NewPassword))
            {
                string? pwdError = ValidateNewPassword(request.NewPassword, null);
                if (pwdError is not null) return ServiceResult<User>.Fail(pwdError);

                if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
                    return ServiceResult<User>.Fail("Password confirmation does not match.");
            }

            try
            {
                var user = await _userRepo.GetByIdAsync(current.UserId);
                if (user is null)
                    return ServiceResult<User>.Fail("Account not found.");

                await _userRepo.CompleteProfileAsync(user.UserId, firstName, lastName, contact, address);

                if (!string.IsNullOrEmpty(request.NewPassword) && !user.HasPassword)
                {
                    await _userRepo.SetPasswordAsync(user.UserId, _hasher.Hash(request.NewPassword));
                    user.HasPassword = true;
                }

                user.FirstName = firstName;
                user.LastName = lastName;
                user.ContactNumber = contact;
                user.Address = address;
                return ServiceResult<User>.Ok(user);
            }
            catch
            {
                return ServiceResult<User>.Fail("Unable to save your profile right now.");
            }
        }

        // ── LinkGoogle ──────────────────────────────────────────────────────
        public async Task<ServiceResult<bool>> LinkGoogleAsync(LinkGoogleRequest request)
        {
            var current = _currentUser.User;
            if (current is null)
                return ServiceResult<bool>.Fail("Please log in.");

            try
            {
                var user = await _userRepo.GetByIdAsync(current.UserId);
                if (user is null)
                    return ServiceResult<bool>.Fail("Account not found.");

                if (!string.IsNullOrWhiteSpace(user.GoogleId))
                    return ServiceResult<bool>.Fail("Your account is already connected to Google.");

                // Check if googleId is already on another user
                var existing = await _userRepo.GetByGoogleIdAsync(request.GoogleId);
                if (existing is not null && existing.UserId != current.UserId)
                    return ServiceResult<bool>.Fail("This Google account is already connected to another Stayvia account.");

                await _userRepo.SetGoogleIdAsync(user.UserId, request.GoogleId);
                return ServiceResult<bool>.Ok(true);
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to link Google right now.");
            }
        }

        // ── UnlinkGoogle ────────────────────────────────────────────────────
        public async Task<ServiceResult<bool>> UnlinkGoogleAsync()
        {
            var current = _currentUser.User;
            if (current is null)
                return ServiceResult<bool>.Fail("Please log in.");

            try
            {
                var user = await _userRepo.GetByIdAsync(current.UserId);
                if (user is null)
                    return ServiceResult<bool>.Fail("Account not found.");

                if (!user.HasPassword)
                    return ServiceResult<bool>.Fail("Set a password first so you don't get locked out.");

                await _userRepo.ClearGoogleIdAsync(user.UserId);
                return ServiceResult<bool>.Ok(true);
            }
            catch
            {
                return ServiceResult<bool>.Fail("Unable to unlink Google right now.");
            }
        }

        // ── Helpers ─────────────────────────────────────────────────────────
        private static GuestProfileDto ToDto(User user)
        {
            bool isGoogle = !string.IsNullOrWhiteSpace(user.GoogleId);
            string signInMethod = (user.HasPassword, isGoogle) switch
            {
                (true, true) => "Both",
                (false, true) => "Google",
                _ => "Password"
            };
            return new GuestProfileDto(
                UserId: user.UserId,
                FirstName: user.FirstName,
                LastName: user.LastName,
                FullName: user.FullName,
                Username: user.Username,
                Email: user.Email,
                ContactNumber: user.ContactNumber,
                Address: user.Address,
                SignInMethod: signInMethod,
                IsGoogleLinked: isGoogle,
                HasPassword: user.HasPassword,
                Role: user.Role);
        }

        private static string? ValidateNewPassword(string? password, string? currentPassword)
        {
            if (string.IsNullOrEmpty(password) || password.Length < 8 || password.Length > 72)
                return "Password must be 8–72 characters.";
            if (!PwdLetterRegex.IsMatch(password) || !PwdDigitRegex.IsMatch(password))
                return "Password must contain at least one letter and one number.";
            if (currentPassword is not null && string.Equals(password, currentPassword, StringComparison.Ordinal))
                return "New password must be different from your current password.";
            return null;
        }

        private static bool IsValidEmail(string email)
        {
            try { return new MailAddress(email).Address == email; }
            catch (FormatException) { return false; }
        }
    }
}
