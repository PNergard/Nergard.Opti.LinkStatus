using EPiServer.Data;
using EPiServer.Data.Dynamic;

namespace Nergard.Opti.LinkStatus.Patterns;

/// <summary>DDS-backed pattern store (spec §11.7). No host migrations: DDS creates the store on first use.</summary>
internal sealed class DdsExcludePatternStore(DynamicDataStoreFactory storeFactory) : IExcludePatternStore
{
    private const string SeededKey = "patterns-seeded";
    private static readonly Lock SeedLock = new();

    public IReadOnlyList<ExcludePattern> GetAll() =>
        Store<ExcludePatternRecord>().LoadAll<ExcludePatternRecord>()
            .Select(r => r.ToModel())
            .DistinctBy(p => p.Id) // a race between servers seeding at once can leave two records with one id
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    public ExcludePattern? Get(Guid id) => Find(id)?.ToModel();

    public void Save(ExcludePattern pattern)
    {
        var record = Find(pattern.Id) ?? new ExcludePatternRecord { Id = Identity.NewIdentity(), PatternId = pattern.Id };
        record.Name = pattern.Name;
        record.Pattern = pattern.Pattern;
        record.Comment = pattern.Comment;
        record.Enabled = pattern.Enabled;
        Store<ExcludePatternRecord>().Save(record);
    }

    public void Delete(Guid id)
    {
        if (Find(id) is { } record)
        {
            Store<ExcludePatternRecord>().Delete(record.Id);
        }
    }

    public void EnsureSeeded(IEnumerable<SeedPattern> seeds)
    {
        lock (SeedLock)
        {
            var state = Store<LinkStatusStateRecord>();
            if (state.Find<LinkStatusStateRecord>(nameof(LinkStatusStateRecord.Key), SeededKey).Any())
            {
                return;
            }

            // The id is derived from the seed name, so two servers seeding at the same time update the same
            // record instead of inserting duplicates (the lock only covers this process).
            foreach (var seed in seeds)
            {
                var name = seed.Name.Trim();
                Save(new ExcludePattern(SeedId(name), name, seed.Pattern, seed.Comment, Enabled: true));
            }

            state.Save(new LinkStatusStateRecord { Id = Identity.NewIdentity(), Key = SeededKey });
        }
    }

    private static Guid SeedId(string name) =>
        new(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes("nergard-linkstatus-seed:" + name.ToUpperInvariant())));

    private ExcludePatternRecord? Find(Guid id) =>
        Store<ExcludePatternRecord>().Find<ExcludePatternRecord>(nameof(ExcludePatternRecord.PatternId), id).FirstOrDefault();

    private DynamicDataStore Store<T>() =>
        storeFactory.GetStore(typeof(T)) ?? storeFactory.CreateStore(typeof(T));
}

/// <summary>DDS record for a pattern. Public because DDS maps it by reflection.</summary>
[EPiServerDataStore(StoreName = "NergardLinkStatusExcludePatterns", AutomaticallyCreateStore = true, AutomaticallyRemapStore = true)]
public sealed class ExcludePatternRecord : IDynamicData
{
    public Identity Id { get; set; } = Identity.NewIdentity();

    [EPiServerDataIndex]
    public Guid PatternId { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Pattern { get; set; } = string.Empty;
    public string? Comment { get; set; }
    public bool Enabled { get; set; } = true;

    internal ExcludePattern ToModel() => new(PatternId, Name, Pattern, Comment, Enabled);
}

/// <summary>DDS record for one-off package state such as "seeded".</summary>
[EPiServerDataStore(StoreName = "NergardLinkStatusState", AutomaticallyCreateStore = true, AutomaticallyRemapStore = true)]
public sealed class LinkStatusStateRecord : IDynamicData
{
    public Identity Id { get; set; } = Identity.NewIdentity();

    [EPiServerDataIndex]
    public string Key { get; set; } = string.Empty;
}
