using System.Globalization;
using System.Text;
using NamazVaktiConsole;

Console.OutputEncoding = Encoding.UTF8;

// Hesaplama için sabit (const) Miladi tarih ve konum bilgileri
const int Year = 2026;
const int Month = 12;
const int Day = 27;

const string DeveloperName = "Sena Yazılım - info@senayazilim.com";
const string LocationName = "Ankara / Merkez";
const double Latitude = 39.9390;
const double Longitude = 32.8430;
const double AltitudeMeters = 890.0;
const int UtcOffsetMinutes = 180; // UTC+3 (Türkiye)

var targetDate = new DateOnly(Year, Month, Day);
var trCulture = new CultureInfo("tr-TR");

DailyPrayerTimes diyanet = DiyanetPrayerCalculator.Calculate(
    date: targetDate,
    latitude: Latitude,
    longitude: Longitude,
    altitudeMeters: AltitudeMeters,
    utcOffsetMinutes: UtcOffsetMinutes,
    mode: AccuracyMode.DiyanetCompatible);

DailyPrayerTimes precision = DiyanetPrayerCalculator.Calculate(
    date: targetDate,
    latitude: Latitude,
    longitude: Longitude,
    altitudeMeters: AltitudeMeters,
    utcOffsetMinutes: UtcOffsetMinutes,
    mode: AccuracyMode.AstronomicalPrecision);

string eyyamiBiyzNote = diyanet.HijriDate.IsEyyamiBiyd ? " (Eyyam-ı Biyd)" : string.Empty;

Console.WriteLine("======================================================");
Console.WriteLine($"Geliştirici  : {DeveloperName}");
Console.WriteLine($"Konum        : {LocationName} ({Latitude:F4}°K, {Longitude:F4}°D)");
Console.WriteLine($"Miladi Tarih : {targetDate.ToString("dd MMMM yyyy dddd", trCulture)}");
Console.WriteLine($"Hicri Tarih  : {diyanet.HijriDate.Formatted}{eyyamiBiyzNote}");
Console.WriteLine("======================================================");
Console.WriteLine();

Console.WriteLine("--- Diyanet Uyumlu Mod (00:00 UT / SS:DD) ---");
Console.WriteLine($"İmsak  : {diyanet.Fajr:HH:mm}");
Console.WriteLine($"Sabah  : {diyanet.Sunrise.AddMinutes(-60):HH:mm}");
Console.WriteLine($"Güneş  : {diyanet.Sunrise:HH:mm}");
Console.WriteLine($"Kıble  : {(diyanet.QiblaTime.HasValue ? diyanet.QiblaTime.Value.ToString("HH:mm") : "--:--")}");
Console.WriteLine($"Öğle   : {diyanet.Dhuhr:HH:mm}");
Console.WriteLine($"İkindi : {diyanet.Asr:HH:mm}");
Console.WriteLine($"Akşam  : {diyanet.Maghrib:HH:mm}");
Console.WriteLine($"Yatsı  : {diyanet.Isha:HH:mm}");
Console.WriteLine();

Console.WriteLine("--- Hassas Astronomik Mod (İteratif + ΔT / SS:DD:sn) ---");
Console.WriteLine($"İmsak  : {precision.Fajr:HH:mm:ss}");
Console.WriteLine($"Sabah  : {precision.Sunrise.AddMinutes(-60):HH:mm:ss}");
Console.WriteLine($"Güneş  : {precision.Sunrise:HH:mm:ss}");
Console.WriteLine($"Kıble  : {(precision.QiblaTime.HasValue ? precision.QiblaTime.Value.ToString("HH:mm:ss") : "--:--:--")}");
Console.WriteLine($"Öğle   : {precision.Dhuhr:HH:mm:ss}");
Console.WriteLine($"İkindi : {precision.Asr:HH:mm:ss}");
Console.WriteLine($"Akşam  : {precision.Maghrib:HH:mm:ss}");
Console.WriteLine($"Yatsı  : {precision.Isha:HH:mm:ss}");
Console.WriteLine();
Console.WriteLine("Burada Sena Yazılım'ın yazılımcı kardeşlerimize hediyesi olan Diyanet uyumlu namaz vakitleri hesaplaması ile ilgili detaylı kaynak kodları bulabilirsiniz.");
Console.ReadLine();
