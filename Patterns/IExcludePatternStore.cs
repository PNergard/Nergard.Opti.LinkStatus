namespace Nergard.Opti.LinkStatus.Patterns;

/// <summary>
/// Storage for exclude patterns (spec §7.3). The default is DDS; hosts can replace it by registering
/// their own implementation before <c>AddLinkStatus()</c>.
/// </summary>
public interface IExcludePatternStore
{
    IReadOnlyList<ExcludePattern> GetAll();

    ExcludePattern? Get(Guid id);

    /// <summary>Creates or updates (matched on <see cref="ExcludePattern.Id"/>).</summary>
    void Save(ExcludePattern pattern);

    void Delete(Guid id);

    /// <summary>
    /// Inserts <paramref name="seeds"/> once, the first time the store is used (spec §11.20). Later
    /// calls do nothing, even if all patterns were deleted.
    /// </summary>
    void EnsureSeeded(IEnumerable<SeedPattern> seeds);
}
