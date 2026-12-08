using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Common.Results;

namespace SupportPilot.Application.Features.Authentication.Logout;

public sealed class LogoutUserService
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly IRevokedAccessTokenRepository _revokedAccessTokenRepository;

    public LogoutUserService(
        IRefreshTokenRepository refreshTokenRepository,
        IRefreshTokenGenerator refreshTokenGenerator,
        IRevokedAccessTokenRepository revokedAccessTokenRepository)
    {
        _refreshTokenRepository = refreshTokenRepository;
        _refreshTokenGenerator = refreshTokenGenerator;
        _revokedAccessTokenRepository = revokedAccessTokenRepository;
    }

    public async Task<Result> ExecuteAsync(
        string? refreshToken,
        string? accessTokenId,
        DateTime? accessTokenExpiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var tokenHash = _refreshTokenGenerator.Hash(refreshToken);

            await _refreshTokenRepository.RevokeByTokenHashAsync(
                tokenHash,
                cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(accessTokenId) &&
            accessTokenExpiresAtUtc.HasValue &&
            accessTokenExpiresAtUtc.Value > DateTime.UtcNow)
        {
            await _revokedAccessTokenRepository.AddAsync(
                accessTokenId,
                accessTokenExpiresAtUtc.Value,
                cancellationToken);
        }

        return Result.Success();
    }
}
