# Değişiklik Günlüğü

## v7 – 2026-12-09
- Desteklenen .NET 10 LTS hedef çerçevesine geçildi.
- Kurum Rehberi, Personel Yönetimi ve Yazışma Şablonları için SQLite tabanlı kayıt deposu eklendi.
- Üç referans modülü için ayrı yönetim pencereleri, arama, ekleme, düzenleme, pasifleştirme ve yeniden etkinleştirme eklendi.
- Pasifleştirme yaklaşımıyla kayıtların fiziksel silinmesi engellendi.
- Dört genel yazışma şablonu ilk kurulumda eklenir.
- Windows x64 self-contained yayın betiği eklendi.
- v6 evrak, ek, işlem geçmişi ve yedekleme altyapısı korundu.

## Önceki sürümler
- v6: Ana ekran istatistikleri ve tarih aralığı filtreleri.
- v5: Evrak numarası tekrar kontrolü ve CSV dışa aktarma.
- v4: İşlem geçmişi ve tam ZIP yedek/geri yükleme.

## v8 geliştirme paketi (9 Aralık 2026)
- Gelen Evrak ve Giden Evrak için ayrı WPF sekmeli yönetim penceresi eklendi.
- Gelen evrak kaydı: geliş tarihi, gönderen kurum, dış evrak sayı/tarih bilgisi, konu, özet, havale edilen personel, durum ve notlar.
- Giden evrak kaydı: muhatap kurum, belge tarihi, konu, hazırlayan personel, yazı metni, gönderim durumu/yöntemi/tarihi ve gönderi referansı.
- Gelen ve giden evrak numaraları farklı seri ve yıllık sayacıyla, SQLite transaction içinde üretilir (G-YYYY-000001 / C-YYYY-000001).
- Gelen evraktan Cevap Yazısı Şablonu kullanılarak giden taslak oluşturma ve DocumentRelations tablosuyla ilişkilendirme eklendi.
- Gelen/giden evrak ekleri ortak uygulama veri klasöründeki CorrespondenceAttachments altında saklanır; tam ZIP yedek ve geri yükleme işlemi bu ekleri de taşır ve yeni bilgisayardaki kayıt yollarını yeniler.
- Ana menüye Gelen / Giden Evrak modülü bağlantısı eklendi.
- Yeni tablolar açılışta CREATE TABLE IF NOT EXISTS ile hazırlanır; v6/v7 tabloları değiştirilmez.
- Windows/.NET derleme ve çalışma testi bu ortamda yapılamadı; kaynak ve XAML statik kontrolleri uygulanmalıdır.


## v9 geliştirme paketi (9 Aralık 2026)
- Ana menüye Havale / Paraf / Onay Yönetimi ekranı eklendi.
- Gelen evrak iş akışı: havale, işleme alma, cevap hazırlandı, tamamlama, iade, arşiv ve not işlemleri.
- Giden evrak iş akışı: parafa gönderme, paraf, müdür incelemesi, onay kaydı, gönderim, iade, arşiv ve not işlemleri.
- `WorkflowActions` tablosuna önceki/yeni durum, hedef personel, Windows kullanıcı adı, açıklama, son tarih ve işlem zaman damgası kaydedilir.
- Evrak durum güncellemesi ve işlem geçmişi aynı SQLite transaction içinde yürütülür.
- Uygun olmayan durum geçişleri engellenir; iade işlemlerinde gerekçe zorunludur.
- Gelen/giden evrak ekranına iş akışı penceresine doğrudan erişim eklendi.
- XAML XML, olay-metot eşleşmesi ve SQLite iş akışı ekleme/güncelleme smoke testleri yapıldı. .NET SDK bu ortamda bulunmadığından C# derleme ve Windows çalışma testi yapılmadı.
