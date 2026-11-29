namespace db1.Entities.Dto
{
    public record ServiceAdminListItem(
        long ServiceId,
        string Name,
        decimal Price,
        int TimesUsed,
        decimal TotalRevenue);

    public record CreateServiceRequest(string Name, decimal Price);
    public record UpdateServiceRequest(long ServiceId, string Name, decimal Price);

    public record ServiceListItem(
        long ServiceId,
        string Name,
        decimal Price,
        int UsageCount);

    public record SaveServiceRequest(
        string Name,
        decimal Price);
}

