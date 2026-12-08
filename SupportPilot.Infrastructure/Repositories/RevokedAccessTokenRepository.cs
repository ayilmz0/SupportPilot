using Microsoft.EntityFrameworkCore;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Core.Entities;
using SupportPilot.Infrastructure.Data;

namespace SupportPilot.Infrastructure.Data.Repositories;

public sealed class RevokedAccessTokenRepository
    : IRevokedAccessTokenRepository
{
    private readonly AppDbContext _context;

    public RevokedAccessTokenRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(
        string tokenId,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        var alreadyRevoked = await _context.RevokedAccessTokens
            .AnyAsync(
                x => x.TokenId == tokenId,
                cancellationToken);

        if (alreadyRevoked)
            return;

        var revokedToken = new RevokedAccessToken(
            tokenId,
            expiresAtUtc);

        await _context.RevokedAccessTokens.AddAsync(
            revokedToken,
            cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync(
        string tokenId,
        CancellationToken cancellationToken = default)
    {
        return await _context.RevokedAccessTokens
            .AsNoTracking()
            .AnyAsync(
                x => x.TokenId == tokenId,
                cancellationToken);
    }

    public async Task<int> DeleteExpiredAsync(
    DateTime utcNow,
    CancellationToken cancellationToken = default)
    {
        return await _context.RevokedAccessTokens
            .Where(x => x.ExpiresAtUtc <= utcNow)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
