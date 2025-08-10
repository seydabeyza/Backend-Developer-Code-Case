# DynamicConfigSolution

.NET 8 ile geliştirilmiş **dinamik konfigürasyon yönetimi** örnek projesi.  
MongoDB ve RabbitMQ kullanarak konfigürasyon verilerini yönetir, değişiklikleri anlık olarak iletir.

---

## 📦 Özellikler
- **MongoDB** ile kalıcı konfigürasyon depolama
- **RabbitMQ** ile konfigürasyon değişikliklerini yayınlama
- **ASP.NET Core Web API** ile API desteği
- Basit **HTML + JS Web UI** ile görsel arayüz
- **ConfigurationReader** ile:
  - Bellek içi önbellek
  - Periyodik yenileme
  - RabbitMQ tabanlı anlık güncelleme
- **xUnit + Moq** ile birim testler
- **Docker Compose** ile kolay kurulum

---

## 🚀 Kurulum ve Çalıştırma

### Gereksinimler
- [Docker](https://www.docker.com/) kurulu olmalı
- .NET 8 SDK (lokalde derlemek isterseniz)

### Adımlar
1. Proje dizinine gidin:
   ```bash
   cd DynamicConfigSolution
   ```
2. Docker Compose ile çalıştırın:
   ```bash
   docker-compose up --build --watch
   ```
3. Web arayüzüne tarayıcıdan erişin:
   ```
   http://localhost:5000
   ```

---

## 📂 Proje Yapısı
```
DynamicConfigSolution/
├── DynamicConfig.Library/       # Konfigürasyon kütüphanesi
├── DynamicConfig.WebAPI/        # API ve Web UI
├── DynamicConfig.Tests/         # Birim testler
├── docker-compose.yml           # MongoDB + RabbitMQ + WebAPI servisleri
└── README.md                    # Proje dokümantasyonu
```

---

## 🛠 Geliştirme Notları
- Prod ortamında **loglama, validasyon ve güvenlik** eklenmeli
- MongoDB bağlantı bilgileri ve RabbitMQ ayarları **ortam değişkenleri** ile yönetilir
- Varsayılan bağlantılar:
  - MongoDB: `mongodb://localhost:27017`
  - RabbitMQ: `amqp://guest:guest@localhost:5672`

---

