namespace db1.Entities.Dto
{
    public record UserListItem(
        long UserId,
        string FirstName,
        string LastName,
        string FullName,
        string Username,
        string Email,
        string Role,
        string ContactNumber,
        Address? Address,
        bool HasPassword = true,
        bool IsGoogleLinked = false);

    public record SaveUserRequest(
        string FirstName,
        string LastName,
        string Username,
        string Email,
        string Role,
        string ContactNumber,
        AddressInput? Address,
        string? Password = null);
}
