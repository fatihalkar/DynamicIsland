# Dynamic Island for Windows

Windows masaüstünün üst kenarından müziği kontrol edin. Kompakt görünüm parça adını, sanatçıyı ve albüm kapağını gösterir. Fareyi üzerine getirince oynatma kontrolleri açılır.

**[Windows x64 için indir (ZIP)](https://github.com/fatihalkar/DynamicIsland/releases/latest/download/DynamicIsland-win-x64.zip)** · [Sürümler ve SHA-256](https://github.com/fatihalkar/DynamicIsland/releases/latest) · [Beğeni ayarları](Muzik-Begenileri.md)

<img src="docs/player.png" width="370" alt="Örnek parça, albüm kapağı, beğeni düğmesi ve oynatma kontrolleri">

## Başlarken

1. Windows 10 (1809 veya üzeri) ya da Windows 11 yüklü x64 bilgisayarınızda yukarıdaki ZIP dosyasını indirin.
2. ZIP'e sağ tıklayıp **Tümünü ayıkla** seçeneğini kullanın. Klasörü saklamak istediğiniz yere taşıyın.
3. **DynamicIsland.exe** dosyasını açın ve Windows medya denetimlerini destekleyen bir oynatıcıda müzik başlatın.

Paket gerekli .NET çalışma zamanını içerir. Ayrı kurulum veya yönetici yetkisi gerekmez. Uygulama dijital olarak imzalanmadığı için Windows bir uyarı gösterebilir. Dosyanın kaynağını ve indirdiğiniz ZIP'in SHA-256 değerini sürüm sayfasından kontrol edebilirsiniz.

| İşlem | Nasıl yapılır? |
| --- | --- |
| Genişletme | Fareyi adanın üzerine getirin. |
| Oynatma | Önceki, oynat/duraklat veya sonraki düğmesini kullanın. |
| Parçada gezinme | İlerleme çubuğuna tıklayın veya sürükleyin. |
| Beğenme | Desteklenen oynatıcıda kalbe tıklayın. Pembe kalp beğeniyi gösterir. |
| Taşıma | Adanın boş bir alanından tutup sürükleyin. |
| Kapatma | Adanın boş bir alanına sağ tıklayın. |

## Oynatıcı desteği

- **Spotify masaüstü** — Spotify kurulumunda `spotify_cli.exe` varsa ada, Spotify küçültülmüşken de parçanın kimliğini ve beğenisini kontrol edebilir. Araç yoksa Windows erişilebilirlik denetimlerini kullanır. Bu durumda küçültülmüş pencerede eşleştirme yapılamayabilir.
- **Spotify Web ve YouTube Music** — Tarayıcıda beğeni özelliği için paketteki isteğe bağlı [MusicBridge bağlantısını](Muzik-Begenileri.md) kurun. Spotify masaüstü için bu adımı atlayabilirsiniz.
- **Diğer oynatıcılar** — Gösterilen bilgiler ve parçada gezinme desteği oynatıcıya bağlıdır. Birden fazla oynatıcı açıksa geçerli medya oturumunu Windows seçer.

Ada, görev çubuğunda görünmez. Tam ekran uyumluluğu için bazı pencerelerin çerçeve stillerini geçici olarak değiştirebilir. Odak değiştiğinde veya ada normal şekilde kapatıldığında eski stilleri geri yüklemeyi dener.

## Güncelleme

Eski adayı sağ tıklayarak kapatın ve yeni paketi ayrı bir klasöre çıkarın. Tarayıcı bağlantısı kullanıyorsanız yeni klasörde bağlantı betiğini yeniden çalıştırın.

## Kaynaktan derleme

Windows, .NET 8 SDK veya uyumlu daha yeni bir SDK ve web testleri için Node.js gerekir. Proje dizininde PowerShell ile çalıştırın.

```powershell
dotnet run --project tests/Checks.csproj -c Release
node tests/player.cjs
dotnet publish DynamicIsland.csproj -c Release -p:PublishProfile=FolderProfile -o bin/SpotifyLocal
```

Yayınlanan EXE `bin/SpotifyLocal` klasöründe oluşur. Tarayıcı bağlantısını sınamak için müzik sekmeleri kapalıyken `node tests/bridge.cjs` çalıştırabilirsiniz.
