# Eskipazar SYDV WPF Resmî Yazışma – v9

v9, v8 temelini korur; gelen/giden evrak için havale, paraf, inceleme, iade, onay, gönderim ve arşiv işlem geçmişini aynı yerel SQLite veritabanında saklar. Kurum rehberi, personel ve yazışma şablonlarıyla bağlantılı çalışır.

## Gereksinimler
- Windows 10/11 (desteklenen Windows sürümü)
- Güncel .NET 10 SDK ve Windows Desktop targeting pack
- WPF iş yükü / Windows Desktop targeting pack
- İnternet bağlantısı ilk NuGet paket geri yüklemesinde gerekebilir

> .NET 8 ve .NET 9, 10 Kasım 2026 itibarıyla destek dışı kaldığından proje .NET 10 LTS'e taşındı. 8 Aralık 2026 güncel .NET 10 sürüm bilgisi için Microsoft indirme sayfasına bakın.

## Açma ve çalıştırma
1. ZIP içeriğini bir klasöre çıkarın.
2. `EskipazarWpfStarter.csproj` dosyasını Visual Studio 2026 ile açın veya proje klasöründe terminal açın.
3. `dotnet restore`
4. `dotnet build -c Release`
5. `dotnet run`

Kendini içeren Windows x64 klasör çıktısı için Windows makinede:

```powershell
./publish-windows-x64.ps1
```

Script, `publish\win-x64` klasörüne self-contained yayın üretir. Bu klasörü başka bilgisayara kopyalayıp uygulamayı çalıştırmak için .NET Desktop Runtime kurulu olması gerekmez. Yayın çıktısı test edilmeden gerçek kurum verisiyle kullanıma alınmamalıdır.

## v7 ile gelen modüller
- **Kurum Rehberi:** kurum adı, türü, il/ilçe, telefon, e-posta, adres ve yetkili bilgileri.
- **Personel Yönetimi:** ad soyad, unvan, birim, telefon, e-posta, imza makamı açıklaması ve paraf/onay yetkisi tanım alanları.
- **Yazışma Şablonları:** isim, kategori, açıklama, varsayılan konu, gövde metni ve ek/dağıtım notu.
- Her üç modülde arama, ekleme, düzenleme, pasifleştirme ve pasif kaydı yeniden etkinleştirme.
- Kayıtlar fiziksel olarak silinmez; pasifleştirme yöntemiyle tarihsel kayıtlar korunur.
- İlk açılışta dört genel şablon örneği eklenir. Kurum ve personel için gerçek kişi/kurum örnek verisi oluşturulmaz.
- Kurum/personel/şablon kayıtları, v6 evrak verileriyle aynı `documents.db` dosyasında tutulur.
- Mevcut evrak, ek dosya, işlem geçmişi, CSV ve tam ZIP yedek işlevleri korunmuştur.


## v8 ile gelen modüller
- **Gelen Evrak:** kayıt tarihi, gönderen kurum, gönderen evrak sayı/tarih bilgisi, konu, özet, havale edilen personel, işlem durumu, notlar ve dosya ekleri.
- **Giden Evrak:** belge tarihi, muhatap kurum, konu, hazırlayan personel, yazı metni, ilişkili gelen evrak, gönderim durumu/yöntemi/tarihi ve gönderi referansı.
- **Ayrı otomatik numaralandırma:** gelen `G-YYYY-000001`, giden `C-YYYY-000001` biçiminde; yıllık sayaç `DocumentNumberSequences` tablosunda, evrak kaydıyla aynı SQLite transaction içinde artar.
- **Cevap yazısı oluşturma:** seçili gelen evrakın gönderen kurumu, konu ve dış evrak tarih/sayı bilgileri kullanılarak Cevap Yazısı şablonundan giden taslak oluşturulur. `DocumentRelations` tablosuyla bağlantı saklanır. Bir gelen evrakın birden fazla cevap yazısı olabilir.
- **Dosya ekleri:** gelen ve giden ekleri `CorrespondenceAttachments` tablosunda izlenir ve `CorrespondenceAttachments` klasöründe saklanır. Tam ZIP yedek mekanizması bu klasörü de içerir; geri yüklemede mutlak dosya yolları yeni Windows profilinin veri klasörüne göre yeniden yazılır.
- **Arşivleme:** gelen evrak silinmez; durum `Arşivlendi` olarak değiştirilir. Giden evrak için gönderildi işaretleme eylemi gönderim tarihini de kaydeder.
- v8 şeması mevcut `documents.db` dosyasına ek tablolar oluşturur; v6/v7 tablolarını silmez veya yeniden oluşturmaz.

## Gelen / Giden Evrak ekranını açma
Ana penceredeki **Gelen / Giden Evrak** menüsünü kullanın. Gelen ve giden evrak sekmeleri ayrı listeler ve düzenleme formları sunar. Yeni kayıt numarası kaydetme sırasında otomatik üretilir. Cevap taslağı oluşturmak için gelen listeden kayıt seçip **Cevap Yazısı Oluştur** düğmesine basın; taslağı kontrol ettikten sonra giden evrak sekmesinden kaydedin.


## v9 ile gelen modüller
- **Havale / Paraf / Onay Yönetimi:** Ana menüye ayrı işlem merkezi eklendi; Gelen / Giden Evrak penceresinden de açılabilir.
- **Gelen evrak adımları:** Havale et, işleme al, cevap hazırlandı, tamamla, iade et, arşivle ve not ekle. Havale edilen personel gelen evrak kaydının sorumlu alanına işlenir.
- **Giden evrak adımları:** Parafa gönder, parafla, müdür incelemesine gönder, onayı kaydet, gönderildi işaretle, iade et, arşivle ve not ekle.
- **İşlem geçmişi:** Her işlem; önceki/yeni durum, işlem türü, hedef personel, Windows kullanıcı adı, açıklama, isteğe bağlı son tarih ve zaman bilgisiyle `WorkflowActions` tablosuna eklenir. Geçmiş kayıtlar normal ekran üzerinden düzenlenmez veya silinmez.
- **Durum kontrolü:** Uygun olmayan aşamada işlem yapılırsa kayıt reddedilir. İade işlemi için gerekçe zorunludur.
- **İşlem bütünlüğü:** Evrak durum güncellemesi ve geçmiş kaydı aynı SQLite transaction içinde yazılır.
- **Önemli sınır:** Bu modül kurum içi iş akışı takibidir. Paraf/onay kayıtları elektronik imza veya EBYS onayı değildir. `Environment.UserName` yalnızca Windows hesabı adını gösterir; uygulama giriş doğrulaması ve rol bazlı yetkilendirme değildir.

## Veri konumu
`%LOCALAPPDATA%\EskipazarSYDV\WpfStarter\documents.db`

Mevcut ana evrak ekleri: `%LOCALAPPDATA%\EskipazarSYDV\WpfStarter\Attachments`
Gelen/giden yazışma ekleri: `%LOCALAPPDATA%\EskipazarSYDV\WpfStarter\CorrespondenceAttachments`

v7 referans tabloları, v8 yazışma tabloları ve v9 iş akışı tablosu veritabanı açılışında `CREATE TABLE IF NOT EXISTS` ile eklenir; mevcut `Documents`, `Attachments` ve `Activities` tabloları silinmez veya yeniden oluşturulmaz.

## Şablon alanları
Şablon metinlerinde şu alan adları kullanılabilir: `{{Subject}}`, `{{Recipient}}`, `{{BodyText}}`, `{{DocumentNumber}}`, `{{DocumentDate}}`, `{{ReferenceText}}`, `{{IncomingDate}}`, `{{IncomingNumber}}`, `{{PreparedBy}}`, `{{PreparedByTitle}}`, `{{SignatoryName}}`, `{{SignatoryTitle}}`, `{{Attachments}}`, `{{Distribution}}`.

Ana evrak formundaki Şablon Uygula eylemi konu ve metni şablondan aktarır. v8 cevap taslağı akışında seçilen Cevap Yazısı şablonunun muhatap, gelen yazı tarihi ve sayısı alanları gelen evrak kaydından doldurulur. Şablon metinleri resmî yazışma öncesinde kullanıcı tarafından kontrol edilmelidir.

## Güvenlik ve kullanım sınırları
- Bu yerel başlangıç sürümünde gerçek kullanıcı oturum açma, uygulama çapında rol tabanlı yetkilendirme, şifreleme, değiştirilemez denetim izi, merkezi sunucu ve çok kullanıcılı eşzamanlı kullanım bulunmaz.
- Personel kartındaki paraf/onay seçenekleri tanım alanıdır; uygulama içi erişim güvenliği sağlamaz.
- Evrak iş akışı takip amaçlıdır; resmî elektronik imza veya EBYS onayı yerine geçmez.
- CSV/JSON/ZIP dışa aktarımlarında kurum içi bilgiler bulunabilir; yetkisiz kişilerle paylaşmayın.
- Gerçek vatandaş kişisel, sağlık veya sosyal yardım verileriyle test yapmayın. Testte sahte veriler kullanın.
- Yerel SQLite dosyasını ağ sürücüsünde eşzamanlı çok kullanıcılı çalışma için paylaşmayın. Çok bilgisayarlı kurum kullanımı için merkezi API/veritabanı gerekir.

## v9 ekranını açma
Ana penceredeki **Havale / Paraf / Onay** menüsünü açın. Gelen veya Giden Evrak türünü seçin, listeden kayıt seçin, işlem türünü belirleyin; gerekiyorsa personel, son tarih ve açıklama girip **İşlemi Kaydet** düğmesine basın. Sonuç ve işlem geçmişi aynı pencerede görüntülenir.

## Test durumu
Bu teslimde tüm XAML ve proje XML dosyaları ayrıştırılarak kontrol edildi; XAML üzerindeki olay metotlarının karşılıkları doğrulandı. SQLite şeması Python SQLite ile çalıştırıldı; gelen/giden sayaçlarının bağımsız arttığı, gelen-giden ilişkisinin kaydedildiği ve v9 iş akışı tablosuna gelen/giden işlem örneklerinin eklenip evrak durumunun aynı test veritabanında güncellendiği denendi. Bunlar veritabanı smoke testleridir; WPF arayüzünden uçtan uca kullanım testi değildir. Bu çalışma ortamında .NET SDK bulunmadığından C# derlemesi ve Windows üzerinde çalışma testi gerçekleştirilemedi. Gerçek kullanım öncesinde Windows 11 + .NET 10 SDK ile `dotnet restore`, `dotnet build`, kurum/personel/şablon CRUD, gelen/giden evrak CRUD, gelen/giden numara tekrarı ve yıl değişimi, gelen evraktan cevap ilişkisi, havale/paraf/onay/iade durum geçişleri ve işlem geçmişi, ek dosya açma, v6 verilerinin korunması, tam yedekten hem `Attachments` hem `CorrespondenceAttachments` geri yüklemesi ve yayın paketinin temiz bilgisayarda açılış testleri yapılmalıdır.
