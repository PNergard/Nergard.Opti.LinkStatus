using EPiServer.Data;
using EPiServer.Data.Dynamic;

namespace Nergard.Opti.LinkStatus.Acknowledgements;

/// <summary>DDS-backed acknowledgement store (spec §11.7).</summary>
internal sealed class DdsAcknowledgementStore(DynamicDataStoreFactory storeFactory) : IAcknowledgementStore
{
    public IReadOnlyDictionary<AcknowledgementKey, Acknowledgement> GetAll()
    {
        var result = new Dictionary<AcknowledgementKey, Acknowledgement>();
        foreach (var record in Store().LoadAll<AcknowledgementRecord>())
        {
            var model = record.ToModel();
            result[model.Key] = model; // last write wins if a duplicate ever slipped in
        }

        return result;
    }

    public void Save(Acknowledgement acknowledgement)
    {
        var store = Store();
        var existing = Find(store, acknowledgement.Key);
        var record = existing.FirstOrDefault() ?? new AcknowledgementRecord { Id = Identity.NewIdentity() };
        record.Url = acknowledgement.Key.Url;
        record.Owner = acknowledgement.Key.Owner;
        record.Language = acknowledgement.Key.Language;
        record.HttpStatus = acknowledgement.HttpStatus;
        record.FirstDateBroken = acknowledgement.FirstDateBroken;
        record.User = acknowledgement.User;
        record.AcknowledgedUtc = acknowledgement.AcknowledgedUtc;
        store.Save(record);

        foreach (var duplicate in existing.Skip(1))
        {
            store.Delete(duplicate.Id);
        }
    }

    public void Remove(AcknowledgementKey key)
    {
        var store = Store();
        foreach (var record in Find(store, key))
        {
            store.Delete(record.Id);
        }
    }

    private static List<AcknowledgementRecord> Find(DynamicDataStore store, AcknowledgementKey key) =>
        store.Find<AcknowledgementRecord>(nameof(AcknowledgementRecord.Owner), key.Owner)
            .Where(r => string.Equals(r.Url, key.Url, StringComparison.Ordinal)
                && string.Equals((r.Language ?? string.Empty).ToLowerInvariant(), key.Language, StringComparison.Ordinal))
            .ToList();

    private DynamicDataStore Store() =>
        storeFactory.GetStore(typeof(AcknowledgementRecord)) ?? storeFactory.CreateStore(typeof(AcknowledgementRecord));
}

/// <summary>DDS record for an acknowledgement. Public because DDS maps it by reflection.</summary>
[EPiServerDataStore(StoreName = "NergardLinkStatusAcknowledgements", AutomaticallyCreateStore = true, AutomaticallyRemapStore = true)]
public sealed class AcknowledgementRecord : IDynamicData
{
    public Identity Id { get; set; } = Identity.NewIdentity();

    public string Url { get; set; } = string.Empty;

    [EPiServerDataIndex]
    public string Owner { get; set; } = string.Empty;

    public string? Language { get; set; }
    public int HttpStatus { get; set; }
    public DateTime? FirstDateBroken { get; set; }
    public string? User { get; set; }
    public DateTime AcknowledgedUtc { get; set; }

    internal Acknowledgement ToModel() =>
        new(new AcknowledgementKey(Url, Owner, (Language ?? string.Empty).ToLowerInvariant()), HttpStatus, FirstDateBroken, User, AcknowledgedUtc);
}
