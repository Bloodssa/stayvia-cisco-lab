namespace db1.Entities.Dto
{
    public record UserListItem(
        long UserId,
        string FullName,
        string Username,
        string Email,
        string Role,
        string ContactNumber,
        string Address);

    public record SaveUserRequest(
        string FullName,
        string Username,
        string Email,
        string Role,
        string ContactNumber,
        string Address,
        string? Password = null);
}

