# Island üzerinden beğeni

Çalışan eski adayı sağ tıklayarak kapatın. ZIP paketini bir klasöre çıkarıp `DynamicIsland.exe` dosyasını açın.

## Spotify masaüstü

Spotify masaüstü açıkken Island, Spotify kurulumuyla birlikte gelen `%APPDATA%\Spotify\spotify_cli.exe` aracını kullanır. Ek program, açık web sekmesi, geliştirici hesabı veya Client ID gerekmez.

- Spotify küçültülmüşken Island’ı genişletin. Beyaz kalp ekler, pembe kalp kaldırır.
- Island, Windows medya bilgisini Spotify’ın bildirdiği şarkı ve sanatçıyla eşleştirir. Tıklama sırasında aynı parçanın Spotify kimliğini yeniden kontrol eder. Kitaplıktaki yeni durum doğrulanırsa kalp güncellenir.
- Duraklatılmış şarkının bilgisi Spotify tarafından sunuluyorsa aynı kontroller çalışır. Parça veya sürüm değişirse Island’ı yeniden açın.
- Araç kurulumda bulunmuyorsa Windows erişilebilirlik denetimleri kullanılır. Bu durumda küçültülmüş Spotify eski parça bildirirse işlem durur. Turuncu kalbin üzerindeki açıklamayı kontrol edin.

## Chrome ve Edge

Bu adımlar yalnızca web oynatıcılarındaki beğeni özelliği içindir. ZIP'i kalıcı bir klasöre çıkarın. Bu klasörde PowerShell açıp `.\ConnectMusic.ps1` komutunu çalıştırın. Betik Chrome ve Edge için geçerli Windows kullanıcısının yerel mesajlaşma kaydını oluşturur.

1. Chrome için `chrome://extensions`, Edge için `edge://extensions` sayfasına gidin.
2. Geliştirici modunu açın ve **Paketlenmemiş öğe yükle** seçeneğinden projenin `MusicBridge` klasörünü seçin.
3. Spotify Web ve YouTube Music sekmelerini yenileyin. Tarayıcıdan kurulan masaüstü uygulamasını aynı profilde kapatıp yeniden açın.
4. Bir parça açıp Island'ı genişletin. Pembe kalp beğenilmiş, beyaz kalp beğenilmemiş, soluk kalp doğrulanamamış anlamına gelir. Açıklama için fareyi kalbin üzerinde bekletin.

Eklenti yalnızca open.spotify.com ve music.youtube.com oynatıcılarını okur. Beğeni bilgisi ve parça adı yerel Windows iletişim kanalından geçer. Kullanıcı adı, parola veya API anahtarı gerektirmez. Aynı tarayıcıda aynı anda yalnızca bir profil bağlayın. Aynı parçayı birden fazla sekmede açmak eşleşmeyi engeller.

Spotify, düğmeyi çalma listesi menüsüne dönüştürürse işlem için Spotify'da seçim gerekebilir. Doğrulanamayan değişiklikler için kalp dolmaz. YouTube Music'in bağımsız üçüncü taraf istemcilerinde destek, uygulamanın Windows'a erişilebilir bir beğeni düğmesi sunmasına bağlıdır. En uyumlu masaüstü seçeneği Chrome veya Edge üzerinden yüklenen YouTube Music uygulamasıdır.

## Bağlantıyı yenileme

Paketi taşırsanız yeni klasörde PowerShell ile `.\ConnectMusic.ps1` çalıştırın ve müzik sekmelerini yenileyin. Eklentiyi kaldırmak için tarayıcının uzantılar sayfasından Dynamic Island • Müzik öğesini kaldırın.

## Doğrulama

- `dotnet run --project tests/Checks.csproj -c Release`
- `node tests/player.cjs`
- `node tests/bridge.cjs` komutunu müzik sekmeleri kapalıyken çalıştırın. Yerel bağlantı testi örnek veri kullanır.
