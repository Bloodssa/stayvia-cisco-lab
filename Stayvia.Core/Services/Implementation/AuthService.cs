using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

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

        public async Task<ServiceResult<User>> LoginAsync(LoginRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrEmpty(request.Password))
                return ServiceResult<User>.Fail("Please enter your username/email and password.");

            try
            {
                var user = await _userRepository.GetByUsernameOrEmailAsync(request.Username.Trim());

                // Same message for "no such user" and "wrong password" so accounts can't be probed.
                if (user is null || !_hasher.Verify(request.Password, user.Password))
                    return ServiceResult<User>.Fail("Invalid username or password.");

                return ServiceResult<User>.Ok(user);
            }
            catch (SqlException)
            {
                return ServiceResult<User>.Fail("Unable to reach the database. Please try again.");
            }
        }

        public async Task<ServiceResult<User>> RegisterGuestAsync(RegisterRequest req)
        {
            var fullName = req.FullName.Trim();
            var username = req.Username.Trim();
            var email = req.Email.Trim().ToLowerInvariant();
            var contact = req.ContactNumber.Trim();
            var address = req.Address.Trim();

            string? error = Validate(fullName, username, email, contact, address, req.Password);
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
                    FullName = fullName,
                    Username = username,
                    Email = email,
                    ContactNumber = contact,
                    Address = address,
                    Password = _hasher.Hash(req.Password),
                    Role = UserRoles.Guest   // self-registration is always Guest
                };

                user.UserId = await _userRepository.CreateAsync(user);
                return ServiceResult<User>.Ok(user);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                // Lost a race with another registration between the check and the insert.
                return ServiceResult<User>.Fail("That username or email is already registered.");
            }
            catch (SqlException ex)
            {
                return ServiceResult<User>.Fail($"Database error ({ex.Number}): {ex.Message}");
            }
        }

        public async Task<ServiceResult<User>> LoginWithGoogleAsync(GoogleLoginRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.GoogleId) || string.IsNullOrWhiteSpace(request.Email))
                return ServiceResult<User>.Fail("Google did not return your account details.");

            var email = request.Email.Trim().ToLowerInvariant();

            try
            {
                // 1) Already linked to Google
                var user = await _userRepository.GetByGoogleIdAsync(request.GoogleId);
                if (user is not null)
                    return ServiceResult<User>.Ok(user);

                // 2) Same email already registered: link Google to that account
                user = await _userRepository.GetByEmailAsync(email);
                if (user is not null)
                {
                    await _userRepository.LinkGoogleAsync(user.UserId, request.GoogleId);
                    user.GoogleId = request.GoogleId;
                    return ServiceResult<User>.Ok(user);
                }

                // 3) New guest account
                var fullName = string.IsNullOrWhiteSpace(request.FullName) ? email : request.FullName.Trim();
                if (fullName.Length > 100) fullName = fullName[..100];

                var newUser = new User
                {
                    GoogleId = request.GoogleId,
                    FullName = fullName,
                    Username = await GenerateUsernameAsync(email),
                    Email = email,
                    // Column is NOT NULL, so store a random unusable hash: nobody can log in with it
                    Password = _hasher.Hash(Guid.NewGuid().ToString("N")),
                    Role = UserRoles.Guest,
                    ContactNumber = "",
                    Address = ""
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

        private static string? Validate(string fullName, string username, string email,
                                        string contact, string address, string password)
        {
            if (fullName.Length is 0 or > 100) return "Full name is required (max 100 characters).";
            if (!UsernameRegex.IsMatch(username))
                return "Username must be 3–50 characters: letters, numbers, dots, dashes or underscores.";
            if (!IsValidEmail(email) || email.Length > 255) return "Please enter a valid email address.";
            if (contact.Length is 0 or > 25) return "Contact number is required (max 25 characters).";
            if (address.Length is 0 or > 255) return "Address is required (max 255 characters).";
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