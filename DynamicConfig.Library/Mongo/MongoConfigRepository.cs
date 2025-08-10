
using DynamicConfig.Library.Contracts;
using DynamicConfig.Library.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace DynamicConfig.Library.Mongo;

public class MongoConfigRepository : IConfigRepository
{
    private readonly IMongoCollection<ConfigItem> _collection;

    public MongoConfigRepository(string connectionString, string databaseName = "DynamicConfigDb", string collectionName = "Configs")
    {
        var client = new MongoClient(connectionString);
        var db = client.GetDatabase(databaseName);
        _collection = db.GetCollection<ConfigItem>(collectionName);
    }

    /// <summary>
    /// Belirtilen uygulama adýna (applicationName) ait tüm konfigürasyon kayýtlarýný
    /// MongoDB koleksiyonundan asenkron olarak çeker.
    /// </summary>
    /// <param name="applicationName">Konfigürasyonlarý alýnacak uygulamanýn adý.</param>
    /// <param name="ct">Ýsteðe baðlý olarak iptal için kullanýlabilecek <see cref="CancellationToken"/>.</param>
    /// <returns>ConfigItem nesnelerinden oluþan bir liste (IEnumerable)</returns>
    public async Task<IEnumerable<ConfigItem>> GetActiveConfigsAsync(string applicationName, CancellationToken ct)
    {
        var filter = Builders<ConfigItem>.Filter.And(
            Builders<ConfigItem>.Filter.Eq(x => x.ApplicationName, applicationName)
        );

        return await _collection.Find(filter).ToListAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Verilen <see cref="ConfigItem"/> nesnesini MongoDB koleksiyonuna asenkron olarak ekler.
    /// </summary>
    /// <param name="item">Eklenecek yapýlandýrma öðesi.</param>
    /// <param name="ct">Ýsteðe baðlý olarak iptal için kullanýlabilecek <see cref="CancellationToken"/>.</param>
    public async Task InsertAsync(ConfigItem item, CancellationToken ct )
    {
        await _collection.InsertOneAsync(item, null, ct).ConfigureAwait(false);
    }
    /// <summary>
    /// Var olan bir konfigürasyon öðesini MongoDB üzerinde günceller.
    /// </summary>
    /// <param name="item">Güncellenecek yapýlandýrma öðesi.</param>
    /// <param name="ct">Ýsteðe baðlý olarak iptal için kullanýlabilecek <see cref="CancellationToken"/>.</param>
    public async Task UpdateAsync(ConfigItem item, CancellationToken ct)
    {
        var filter = Builders<ConfigItem>.Filter.Eq(x => x.Id, item.Id);
        await _collection.ReplaceOneAsync(filter, item, new ReplaceOptions { IsUpsert = false }, ct).ConfigureAwait(false);
    }
}
