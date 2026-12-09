namespace PaymentService.API.Options;

public class ApiClientOptions
{
    public const string SectionName = "ApiClients";
    public int AllowedSkewSeconds { get; set; } = 300;
    public List<ApiClientEntry> Clients { get; set; } = new();
}

public class ApiClientEntry
{
    public string ClientId { get; set; } = default!;
    public string PublicKey { get; set; } = default!;
    public bool Enabled { get; set; } = true;
}