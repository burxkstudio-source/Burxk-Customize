# Burxk Customizing

Windows 10 / 11 için dock, notch, Başlat menüsü, bildirim arayüzü, temalar ve 3D duvar kağıtları.

**İndir:** [Releases](../../releases/latest) sayfasından `Setup.exe`.

## Özellikler
- **Dock:** büyütme efekti, sabitleme, sürükle-sırala, açık uygulamalar
- **Notch:** Wi-Fi, Bluetooth, ses, mikrofon, koyu tema, zamanlayıcı, dosya rafı, kopan damla, erime, ateş böcekleri, ikiz küre, tam ekranda gizlenme
- **Başlat menüsü:** Windows tuşuyla açılır
- **Bildirimler:** cam kartlar ve yan panel
- **Temalar:** Aurora, İnci, Obsidyen, İpek, Çöl Akşamı, Derin Su
- **Giriş ekranı:** kilit ekranı görseli ve netlik ayarı

## Derleme
Ek araç gerekmez (.NET Framework 4):

    powershell -ExecutionPolicy Bypass -File build.ps1

## Sorun olursa
- Görev çubuğu geri gelmezse `GOREV-CUBUGUNU-GERI-GETIR.bat`
- Hata kaydı: `%APPDATA%\BurxkCustomizing\log.txt`
