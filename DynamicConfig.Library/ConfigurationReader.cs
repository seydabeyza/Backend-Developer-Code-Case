using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DynamicConfig.Library.Contracts;
using DynamicConfig.Library.Models;

namespace DynamicConfig.Library
{
    /// <summary>
    /// Uygulamanýn konfigürasyon ayarlarýný bellek içi önbellekte tutan
    /// ve MongoDB ile RabbitMQ üzerinden deðiþiklikleri dinleyerek güncelleyen okuyucu sýnýf.
    /// </summary>
    public class ConfigurationReader : IDisposable
    {
        private readonly string _applicationName;
        private readonly IConfigRepository _repository;
        private readonly IRabbitSubscriber _rabbit;
        private readonly int _refreshIntervalMs;

        // cache is a snapshot list of ConfigItem (Id, Name, Type, Value, IsActive)
        private List<ConfigItem> _cache = new List<ConfigItem>();
        private readonly object _cacheLock = new object();

        private readonly SemaphoreSlim _reloadLock = new SemaphoreSlim(1, 1);
        private Timer? _timer;
        private bool _disposed;

        /// <summary>
        /// Yeni bir <see cref="ConfigurationReader"/> örneði oluþturur.
        /// </summary>
        /// <param name="applicationName">Konfigürasyonlarýn ait olduðu uygulamanýn adý.</param>
        /// <param name="repository">Konfigürasyon verilerini alacak repository.</param>
        /// <param name="rabbit">Konfigürasyon deðiþikliklerini dinleyecek RabbitMQ subscriber.</param>
        /// <param name="refreshIntervalMs">Periyodik yenileme süresi (milisaniye cinsinden). Varsayýlan 5000 ms.</param>
        public ConfigurationReader(string applicationName, IConfigRepository repository, IRabbitSubscriber rabbit, int refreshIntervalMs = 5000)
        {
            _applicationName = applicationName ?? throw new ArgumentNullException(nameof(applicationName));
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _rabbit = rabbit ?? throw new ArgumentNullException(nameof(rabbit));
            _refreshIntervalMs = refreshIntervalMs > 0 ? refreshIntervalMs : 5000;

            // Ýlk yükleme + periyodik yenileme
            _ = SafeReloadAsync();
            _timer = new Timer(async _ => await SafeReloadAsync().ConfigureAwait(false), null, _refreshIntervalMs, _refreshIntervalMs);

            if (_rabbit != null)
            {
                _rabbit.OnConfigUpdatedAsync += async msg =>
                {
                    if (msg != null &&
                        string.Equals(msg.ApplicationName, _applicationName, StringComparison.OrdinalIgnoreCase))
                    {
                        await SafeReloadAsync().ConfigureAwait(false);
                    }
                };
            }

        }

        /// <summary>
        /// Repository’den aktif konfigürasyonlarý çekerek bellek önbelleðini güvenli þekilde yeniler.
        /// </summary>
        private async Task SafeReloadAsync()
        {
            if (_disposed) return;
            if (!await _reloadLock.WaitAsync(0).ConfigureAwait(false)) return;

            try
            {
                var configs = await _repository.GetActiveConfigsAsync(_applicationName, CancellationToken.None).ConfigureAwait(false);
                if (configs == null) return;

                var newList = configs.Select(c => new ConfigItem
                {
                    Id = c.Id,
                    Name = c.Name,
                    Type = c.Type,
                    Value = c.Value,
                    IsActive = c.IsActive,
                    ApplicationName = _applicationName
                }).ToList();

                lock (_cacheLock)
                {
                    _cache = newList;
                }
            }
            catch
            {
                // Hata olursa mevcut cache tutulur
            }
            finally
            {
                _reloadLock.Release();
            }
        }
#if DEBUG
        /// <summary>
        /// Test amaçlý olarak önbelleði zorla yeniler (senkron þekilde).
        /// </summary>
        public void ForceReloadForTests()
        {
            SafeReloadAsync().GetAwaiter().GetResult();
        }
#endif

        /// <summary>
        /// Tüm konfigürasyon öðelerinin anlýk bir kopyasýný (salt okunur) döner.
        /// </summary>
        /// <returns>Salt okunur konfigürasyon listesi.</returns>
        public IReadOnlyList<ConfigItem> GetAllValues()
        {
            lock (_cacheLock)
            {
                // Deðiþimi önlemek içinn sadece okunabilir olarak dönüyor.
                return _cache.ToList().AsReadOnly();
            }
        }

        /// <summary>
        /// Verilen anahtara karþýlýk gelen konfigürasyon deðerini tip dönüþtürmesi yaparak döner.
        /// </summary>
        /// <typeparam name="T">Beklenen dönüþ tipi.</typeparam>
        /// <param name="key">Konfigürasyon anahtarý.</param>
        /// <returns>Belirtilen tipte konfigürasyon deðeri.</returns>
        /// <exception cref="ArgumentNullException">Anahtar boþsa hata olarak döner.</exception>
        /// <exception cref="KeyNotFoundException">Anahtar bulunmazsa hata olarak döner.</exception>
        /// <exception cref="InvalidCastException">Tip dönüþümü baþarýsýz olursa hata olarak döner.</exception>
        public T GetValue<T>(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentNullException(nameof(key));

            ConfigItem? item;
            lock (_cacheLock)
            {
                item = _cache.FirstOrDefault(c => string.Equals(c.Name, key, StringComparison.OrdinalIgnoreCase) && c.IsActive);
            }

            if (item == null)
                throw new KeyNotFoundException($"Config key '{key}' not found for application '{_applicationName}'.");

            var converted = ConvertToType(item.Value, item.Type);

            if (converted is T t) return t;

            try
            {
                return (T)Convert.ChangeType(converted, typeof(T), CultureInfo.InvariantCulture);
            }
            catch (Exception ex)
            {
                throw new InvalidCastException($"Config key '{key}' could not be converted to {typeof(T).Name}.", ex);
            }
        }

        /// <summary>
        /// Verilen deðer ve tip bilgisine göre uygun .NET tipine dönüþtürme yapar.
        /// </summary>
        /// <param name="value">Dönüþtürülecek deðer.</param>
        /// <param name="type">Beklenen tip adý.</param>
        /// <returns>Dönüþtürülmüþ nesne.</returns>
        /// <exception cref="FormatException">Format dönüþümü baþarýsýz olursa hata mesajý olarak döner.</exception>
        private static object ConvertToType(string value, string type)
        {
            if (value == null) return default(string)!;
            if (string.IsNullOrWhiteSpace(type)) return value;
            var t = type.Trim().ToLowerInvariant();
            try
            {
                return t switch
                {
                    "string" => value,
                    "int" or "int32" => int.Parse(value, CultureInfo.InvariantCulture),
                    "long" or "int64" => long.Parse(value, CultureInfo.InvariantCulture),
                    "bool" or "boolean" => bool.Parse(value),
                    "double" => double.Parse(value, CultureInfo.InvariantCulture),
                    _ => value
                };
            }
            catch (Exception ex)
            {
                // Dönüþüm hatalý olursa ona göre hata mesajý döner
                throw new FormatException($"Failed to convert value '{value}' to type '{type}'.", ex);
            }
        }

        /// <summary>
        /// Nesneyi ve iliþkili kaynaklarý serbest býrakýr.
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _timer?.Dispose();
            _reloadLock?.Dispose();
        }

    }
}
