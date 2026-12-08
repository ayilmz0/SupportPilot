namespace SupportPilot.Core.Entities;

public sealed class RevokedAccessToken
{
    public Guid Id { get; private set; }

    public string TokenId { get; private set; } = string.Empty;

    public DateTime ExpiresAtUtc { get; private set; }

    public DateTime RevokedAtUtc { get; private set; }

    private RevokedAccessToken()
    {
    }

    public RevokedAccessToken(
        string tokenId,
        DateTime expiresAtUtc)
    {
        Id = Guid.NewGuid();
        TokenId = tokenId;
        ExpiresAtUtc = expiresAtUtc;
        RevokedAtUtc = DateTime.UtcNow;
    }
}
