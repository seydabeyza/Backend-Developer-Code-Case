using DynamicConfig.Library;
using DynamicConfig.Library.Contracts;
using DynamicConfig.Library.Models;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace DynamicConfig.Tests
{
    public class ConfigurationReaderTests
    {
        /// <summary>
        /// Bu test, <see cref="ConfigurationReader"/> sýnýfýnýn baþlangýçta
        /// konfigürasyonlarý repository'den alýp cache'e yüklediðini
        /// ve <see cref="ConfigurationReader.GetValue{T}(string)"/> metodu ile
        /// doðru tipte ve doðru içerikte deðer döndüðünü doðrular.
        /// </summary>
        [Fact]
        public void LoadInitialConfigs_PopulatesCache_And_GetValueWorks()
        {
            var appName = "SERVICE-A";
            var items = new List<ConfigItem>
            {
                new ConfigItem { Name = "SiteName", Type = "String", Value = "soty.io", IsActive = true, ApplicationName = appName },
                new ConfigItem { Name = "MaxItemCount", Type = "Int32", Value = "50", IsActive = true, ApplicationName = appName },
                new ConfigItem { Name = "IsEnabled", Type = "Boolean", Value = "true", IsActive = true, ApplicationName = appName }
            };

            var repoMock = new Mock<IConfigRepository>();
            repoMock.Setup(r => r.GetActiveConfigsAsync(appName, default)).ReturnsAsync(items);

            var rabbitMock = new Mock<IRabbitSubscriber>();
            using var reader = new ConfigurationReader(appName, repoMock.Object, rabbitMock.Object, refreshIntervalMs: 10000);

#if DEBUG
            reader.ForceReloadForTests(); // Cache hemen dolsun
#endif

            var site = reader.GetValue<string>("SiteName");
            var max = reader.GetValue<int>("MaxItemCount");
            var isEnabled = reader.GetValue<bool>("IsEnabled");

            Assert.Equal("soty.io", site);
            Assert.Equal(50, max);
            Assert.True(isEnabled);
        }

        /// <summary>
        /// Bu test, <see cref="ConfigurationReader"/> sýnýfýnýn 
        /// RabbitMQ üzerinden bir konfigürasyon güncelleme mesajý aldýðýnda
        /// cache'i yenileyip yeni deðerleri döndüðünü doðrular.
        /// </summary>
        [Fact]
        public async Task RabbitMessage_TriggersReload()
        {
            var appName = "SERVICE-A";
            var first = new List<ConfigItem>
            {
                new ConfigItem { Name = "Greeting", Type = "String", Value = "Hello", IsActive = true, ApplicationName = appName }
            };

            var updated = new List<ConfigItem>
            {
                new ConfigItem { Name = "Greeting", Type = "String", Value = "Hi", IsActive = true, ApplicationName = appName }
            };

            var callCount = 0;
            var repoMock = new Mock<IConfigRepository>();
            repoMock.Setup(r => r.GetActiveConfigsAsync(appName, default))
                .ReturnsAsync(() =>
                {
                    callCount++;
                    if (callCount < 3)
                        return first;
                    return updated;    // Rabbit reload sonrasý Hi
                });

            var rabbitMock = new Mock<IRabbitSubscriber>();
            Func<ConfigUpdateMessage, Task>? handler = null;
            rabbitMock.SetupAdd(r => r.OnConfigUpdatedAsync += It.IsAny<Func<ConfigUpdateMessage, Task>>())
                      .Callback<Func<ConfigUpdateMessage, Task>>(h => handler = h);

            using var reader = new ConfigurationReader(appName, repoMock.Object, rabbitMock.Object, refreshIntervalMs: 10000);

#if DEBUG
            reader.ForceReloadForTests(); // Ýlk veriyi kesin olarak yükle
#endif

            Assert.Equal("Hello", reader.GetValue<string>("Greeting"));

            Assert.NotNull(handler);
            await handler!(new ConfigUpdateMessage { ApplicationName = appName, ChangedKey = "Greeting" });

            Assert.Equal("Hi", reader.GetValue<string>("Greeting"));
        }



    }
}
