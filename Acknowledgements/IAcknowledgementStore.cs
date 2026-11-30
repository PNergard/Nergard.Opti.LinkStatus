using EPiServer;
using EPiServer.Core;

namespace Nergard.Opti.LinkStatus.Acknowledgements;

/// <summary>
/// Identifies one broken link for acknowledgement (spec §6.4): URL + owner content + language.
/// <paramref name="Owner"/> is the provider-aware content reference without version, as a string.
/// </summary>
public readonly record struct AcknowledgementKey(string Url, string Owner, string Language)
{
    public static AcknowledgementKey Create(string url, EPiServer.Core.ContentReference owner, string? language) =>
        new(url, owner.ToReferenceWithoutVersion().ToString(), (language ?? string.Empty).ToLowerInvariant());
}

/// <summary>
/// An acknowledgement (spec §11.35). It applies only while the link has the same status code and the
/// same "broken since" date: Optimizely clears that date when a check returns 200, so a link that was
/// fixed and broke again is never hidden by an old acknowledgement.
/// </summary>
public sealed record Acknowledgement(AcknowledgementKey Key, int HttpStatus, DateTime? FirstDateBroken, string? User, DateTime AcknowledgedUtc)
{
    public bool AppliesTo(int currentStatus, DateTime? currentFirstDateBroken) =>
        HttpStatus == currentStatus && SameMoment(FirstDateBroken, currentFirstDateBroken);

    private static bool SameMoment(DateTime? a, DateTime? b) =>
        a is null || b is null ? a is null && b is null : Math.Abs((a.Value - b.Value).TotalSeconds) < 1;
}

/// <summary>Storage for acknowledgements (spec §7.3). The default is DDS; hosts can replace it.</summary>
public interface IAcknowledgementStore
{
    IReadOnlyDictionary<AcknowledgementKey, Acknowledgement> GetAll();

    void Save(Acknowledgement acknowledgement);

    void Remove(AcknowledgementKey key);
}
