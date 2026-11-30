using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Stayvia.Core.Helpers;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace db1.Services.Implementation
{
    public class AuthService : IAuthService
    {
        private readonly IUserRepository _userRepository;
        private readonly IPasswordHasher _hasher;

        private static readonly Regex UsernameRegex = new(@"^[A-Za-z0-9._-]{3,50}$", RegexOptions.Compiled);

        public AuthService(IUserRepository userRepository, IPasswordHasher hasher)
        {
            _userRepository = userRepository;
            _hasher = hasher;
        }

        // ── Password login ──────────────────────────────────────────────────
        public async Task<ServiceResult<User>> LoginAsync(LoginRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrEmpty(request.Password))
                return ServiceResult<User>.Fail("Please enter your username/email and password.");

            try
            {
                var user = await _userRepository.GetByUsernameOrEmailAsync(request.Username.Trim());

                if (user is null)
                    return ServiceResult<User>.Fail("Invalid username or password.");

                // Account created via Google only — no real password
                if (!user.HasPassword)
                    return ServiceResult<User>.Fail("Use 'Continue with Google' for this account.");

                if (!_hasher.Verify(request.Password, user.Password))
                    return ServiceResult<User>.Fail("Invalid username or password.");

                return ServiceResult<User>.Ok(user);
            }
            catch (SqlException)
            {
                return ServiceResult<User>.Fail("Unable to reach the database. Please try again.");
            }
        }

        // ── Guest registration ──────────────────────────────────────────────
        public async Task<ServiceResult<User>> RegisterGuestAsync(RegisterRequest req)
        {
            var firstName = req.FirstName?.Trim() ?? string.Empty;
            var lastName = req.LastName?.Trim() ?? string.Empty;
            var username = req.Username.Trim();
            var email = req.Email.Trim().ToLowerInvariant();
            var contact = PhoneNumbers.Normalize("+63", req.ContactNumber);
            var address = AddressHelper.Normalize(req.Address);

            string? error = Validate(firstName, lastName, username, email, contact, address, req.Password);
            if (error is not null)
                return ServiceResult<User>.Fail(error);

            try
            {
                if (await _userRepository.UsernameExistsAsync(username))
                    return ServiceResult<User>.Fail("That username is already taken.");

                if (await _userRepository.EmailExistsAsync(email))
                    return ServiceResult<User>.Fail("An account with that email already exists.");

                var user = new User
                {
                    FirstName = firstName,
                    LastName = lastName,
                    Username = username,
                    Email = email,
                    ContactNumber = contact,
                    Address = address,
                    Password = _hasher.Hash(req.Password),
                    Role = UserRoles.Guest,
                    HasPassword = true
                };

                user.UserId = await _userRepository.CreateAsync(user);
                return ServiceResult<User>.Ok(user);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<User>.Fail("That username or email is already registered.");
            }
            catch (SqlException ex)
            {
                return ServiceResult<User>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
        }

        // ── Google sign-in ──────────────────────────────────────────────────
        /// <summary>
        /// Returns Ok(user) on success, or Fail with one of two coded errors:
        ///   "STAFF_EMAIL" – email belongs to a non-Guest account (don't auto-link)
        ///   Any other message – generic failure shown on /login
        /// </summary>
        public async Task<ServiceResult<User>> LoginWithGoogleAsync(GoogleLoginRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.GoogleId) || string.IsNullOrWhiteSpace(request.Email))
                return ServiceResult<User>.Fail("Google did not return your account details.");

            var email = request.Email.Trim().ToLowerInvariant();

            try
            {
                // 1) Already linked to this Google ID → sign in regardless of role
                var user = await _userRepository.GetByGoogleIdAsync(request.GoogleId);
                if (user is not null)
                    return ServiceResult<User>.Ok(user);

                // 2) Same email already registered
                user = await _userRepository.GetByEmailAsync(email);
                if (user is not null)
                {
                    // 2a) Staff accounts: refuse auto-link (security)
                    if (user.Role != UserRoles.Guest)
                        return ServiceResult<User>.Fail("STAFF_EMAIL");

                    // 2b) Guest: auto-link
                    await _userRepository.LinkGoogleAsync(user.UserId, request.GoogleId);
                    user.GoogleId = request.GoogleId;
                    return ServiceResult<User>.Ok(user);
                }

                // 3) New guest account via Google — has_password = 0
                var rawName = string.IsNullOrWhiteSpace(request.FullName) ? email : request.FullName.Trim();
                var (firstName, lastName) = AddressHelper.SplitFullName(rawName);
                if (firstName.Length > 50) firstName = firstName[..50];
                if (lastName.Length > 50) lastName = lastName[..50];

                // Sentinel password — Verify() will return false for anything not v1 format
                const string sentinel = "!nopwd!";
                var newUser = new User
                {
                    GoogleId = request.GoogleId,
                    FirstName = firstName,
                    LastName = lastName,
                    Username = await GenerateUsernameAsync(email),
                    Email = email,
                    Password = sentinel + Guid.NewGuid().ToString("N"),  // not v1 format → Verify = false
                    Role = UserRoles.Guest,
                    ContactNumber = "",
                    Address = null,
                    HasPassword = false
                };

                newUser.UserId = await _userRepository.CreateAsync(newUser);
                return ServiceResult<User>.Ok(newUser);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return ServiceResult<User>.Fail("Could not create your account. Please try again.");
            }
            catch (SqlException)
            {
                return ServiceResult<User>.Fail("Unable to reach the database. Please try again.");
            }
        }

        // ── Helpers ─────────────────────────────────────────────────────────
        private async Task<string> GenerateUsernameAsync(string email)
        {
            var baseName = new string(email.Split('@')[0].Where(char.IsLetterOrDigit).ToArray());
            if (baseName.Length < 3) baseName = "guest";
            if (baseName.Length > 40) baseName = baseName[..40];

            var candidate = baseName;
            while (await _userRepository.UsernameExistsAsync(candidate))
                candidate = baseName + Random.Shared.Next(1000, 9999);

            return candidate;
        }

        private static string? Validate(string firstName, string lastName, string username, string email,
                                        string contact, Address address, string password)
        {
            if (firstName.Length is 0 or > 50) return "First name is required (max 50 characters).";
            if (lastName.Length is 0 or > 50) return "Last name is required (max 50 characters).";
            if (!UsernameRegex.IsMatch(username))
                return "Username must be 3–50 characters: letters, numbers, dots, dashes or underscores.";
            if (!IsValidEmail(email) || email.Length > 255) return "Please enter a valid email address.";
            if (!PhoneNumbers.IsValid(contact)) return "Enter a valid phone number, e.g. 0917 123 4567.";
            if (!AddressHelper.IsValid(address)) return "Enter your street, city, and country.";
            if (password.Length is < 8 or > 72) return "Password must be 8–72 characters.";
            return null;
        }

        private static bool IsValidEmail(string email)
        {
            try { return new MailAddress(email).Address == email; }
            catch (FormatException) { return false; }
        }
    }
}