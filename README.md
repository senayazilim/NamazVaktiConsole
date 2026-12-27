# NamazVaktiConsole (C# / .NET 9)

**Sena Yazılım**'ın yazılımcı kardeşlerimize hediyesi olan, **Diyanet İşleri Başkanlığı** hesaplama esaslarına birebir uyumlu, **%100 çevrimdışı** namaz vakitleri, astronomik Hicri takvim (*Rü'yet-i Hilâl*) ve Kıble hesaplama motorunun C# (.NET 9) konsol uygulamasıdır.

> Web sitesi ve Android uygulaması: **[senayazilim.com/products/NamazVaktiApp](https://senayazilim.com/products/NamazVaktiApp/)**

## Özellikler

- **%100 Çevrimdışı Hesaplama:** Hiçbir haricî API veya internet bağlantısı gerektirmez; vakitler İlm-i Mîkât ve Jean Meeus güneş efemeris denklemleriyle doğrudan hesaplanır.
- **İki Hesaplama Modu:**
  - **Diyanet Uyumlu Mod (DiyanetCompatible):** `00:00 UT` efemeris ve dakika yuvarlama ile Diyanet takvimiyle birebir uyum.
  - **Hassas Astronomik Mod (AstronomicalPrecision):** Her vakit için iteratif güneş efemerisi, `ΔT`, değişken güneş yarıçapı ve saniyeli (SS:DD:sn) çıktı.
- **Astronomik Hicri Takvim (HijriCalendarCalculator.cs):** Diyanet'in astronomik Rü'yet-i Hilâl kriteriyle (ictima, güneş batımında >= 8° açısal uzaklık ve >= 5° yükseklik) Hicri tarih ve *Eyyâm-ı Biyd* tespiti.
- **Kıble Hesaplama (QiblaCalculator.cs):** Kıble açısı, Kâbe mesafesi ve Güneş ile Kıble Saati hesabı.

## Çalıştırma

`ash
dotnet run
`

## Dosyalar

- `Program.cs` — Örnek kullanım ve her iki modun karşılaştırmalı çıktısı
- `DiyanetPrayerCalculator.cs` — Namaz vakitleri hesaplama motoru
- `HijriCalendarCalculator.cs` — Astronomik Hicri takvim hesaplayıcı
- `QiblaCalculator.cs` — Kıble açısı, mesafesi ve Kıble saati hesaplayıcı

---

**Geliştirici:** Sena Yazılım — [info@senayazilim.com](mailto:info@senayazilim.com)
