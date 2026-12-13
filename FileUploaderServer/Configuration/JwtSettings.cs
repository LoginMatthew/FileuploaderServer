namespace FileUploaderServer.Configuration;

public sealed record JwtSettings
{
    public string Issuer { get; init; } = "FileUploaderServer";
    public string Audience { get; init; } = "FileUploaderClient";
    public string SigningKey { get; init; } = "";
}
